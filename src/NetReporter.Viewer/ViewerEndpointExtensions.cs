using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Net.Http.Headers;
using NetReporter.Barcodes;
using NetReporter.Core.Definition;
using NetReporter.Core.Export;
using NetReporter.EscPos;
using NetReporter.Core.Layout;
using NetReporter.Html;
using NetReporter.Pdf;
using NetReporter.Svg;
using NetReporter.Xlsx;

namespace NetReporter.Viewer;

/// <summary>
/// Maps the report viewer:
/// <list type="bullet">
/// <item><c>GET {prefix}/{reportId}?…</c> — full-page viewer.</item>
/// <item><c>GET {prefix}/{reportId}/open?…</c> — lays the report out once and returns its metadata (JSON).</item>
/// <item><c>GET {prefix}/_doc/{token}/pages/{n}</c> — page <c>n</c> (1-based) as SVG.</item>
/// <item><c>GET {prefix}/_doc/{token}/export/{pdf|html|xlsx}</c> — download (<c>?inline=1</c> to display).</item>
/// <item><c>GET {prefix}/_viewer/viewer.js</c> — the <c>&lt;netreporter-viewer&gt;</c> web component, to embed the viewer in the app's own pages.</item>
/// </list>
/// The returned group accepts the usual conventions (<c>.RequireAuthorization()</c>, rate limiting…).
/// </summary>
public static class ViewerEndpointExtensions
{
    private const string AssetResource = "NetReporter.Viewer.viewer.js";
    private static readonly Lazy<(byte[] Bytes, string ETag)> ViewerScript = new(LoadScript);

    /// <summary>Maps the viewer using the <see cref="IReportSource"/> registered in DI.</summary>
    public static RouteGroupBuilder MapNetReporterViewer(
        this IEndpointRouteBuilder endpoints, string prefix, Action<ReportViewerOptions>? configure = null)
        => Map(endpoints, prefix, source: null, configure);

    /// <summary>Maps the viewer resolving reports with <paramref name="resolve"/>.</summary>
    public static RouteGroupBuilder MapNetReporterViewer(
        this IEndpointRouteBuilder endpoints,
        string prefix,
        Func<ReportRequest, CancellationToken, ValueTask<ReportDefinition?>> resolve,
        Action<ReportViewerOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(resolve);
        return Map(endpoints, prefix, new DelegateReportSource(resolve), configure);
    }

    private static RouteGroupBuilder Map(
        IEndpointRouteBuilder endpoints, string prefix, IReportSource? source, Action<ReportViewerOptions>? configure)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        ArgumentException.ThrowIfNullOrWhiteSpace(prefix);
        prefix = "/" + prefix.Trim('/');

        var options = new ReportViewerOptions();
        configure?.Invoke(options);
        var viewer = new Viewer(RoutePatternFactory.Parse(prefix), options, source, new ViewerDocumentStore(options));

        var group = endpoints.MapGroup(prefix);
        group.MapGet("/_viewer/viewer.js", ServeScript);
        group.MapGet("/_doc/{token}/pages/{page:int}", viewer.ServePage);
        group.MapGet("/_doc/{token}/images/{index:int}", viewer.ServeImage);
        group.MapGet("/_doc/{token}/export/{format}", viewer.ServeExport);
        group.MapPost("/_doc/{token}/print", viewer.ServePrint);
        group.MapPost("/_doc/{token}/printer-status", viewer.ServePrinterStatus);
        group.MapPost("/_doc/{token}/drawer", viewer.ServeDrawer);
        group.MapGet("/{reportId}/open", viewer.Open);
        group.MapGet("/{reportId}", viewer.ServeViewerPage);
        return group;
    }

    private static Task ServeScript(HttpContext ctx)
    {
        var (bytes, etag) = ViewerScript.Value;
        ctx.Response.Headers.ETag = etag;
        // Apps embed the component with a plain URL, so a long max-age would keep an old script alive after an
        // upgrade: revalidate every time (a 304 is cheap). The full-page viewer links it with ?v=<hash>, which
        // can be cached for good.
        ctx.Response.Headers.CacheControl = ctx.Request.Query.ContainsKey("v")
            ? "public, max-age=31536000, immutable"
            : "no-cache";
        if (ctx.Request.Headers.IfNoneMatch == etag)
        {
            ctx.Response.StatusCode = StatusCodes.Status304NotModified;
            return Task.CompletedTask;
        }
        ctx.Response.ContentType = "text/javascript; charset=utf-8";
        return ctx.Response.Body.WriteAsync(bytes).AsTask();
    }

    private static (byte[], string) LoadScript()
    {
        using var stream = typeof(ViewerEndpointExtensions).Assembly.GetManifestResourceStream(AssetResource)
            ?? throw new InvalidOperationException($"Embedded resource '{AssetResource}' not found.");
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        var bytes = ms.ToArray();
        var hash = Convert.ToHexStringLower(SHA256.HashData(bytes))[..16];
        return (bytes, $"\"{hash}\"");
    }

    internal static string ScriptVersion => ViewerScript.Value.ETag.Trim('"');

    private sealed class Viewer(RoutePattern prefix, ReportViewerOptions options, IReportSource? source, ViewerDocumentStore store)
    {
        /// <summary>
        /// The document key of this request: the owner (<see cref="ReportViewerOptions.DocumentOwner"/>, or the user
        /// name) plus the base URL, so a document opened under one value of a prefix route parameter isn't served
        /// under another.
        /// </summary>
        private string CurrentUser(HttpContext ctx)
        {
            var owner = options.DocumentOwner is { } resolve
                ? resolve(ctx)
                : ctx.User.Identity?.IsAuthenticated == true ? ctx.User.Identity.Name : null;
            return $"{owner}\u001f{BaseUrl(ctx)}";
        }

        private static ILogger Logger(HttpContext ctx)
            => ctx.RequestServices.GetService<ILoggerFactory>()?.CreateLogger("NetReporter.Viewer")
               ?? Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;

        /// <summary>
        /// The host's XLSX options with <see cref="SkiaImages.Converter"/> unless it set its own converter, so an
        /// image ClosedXML can't read (SVG, ICO…) is embedded as PNG instead of being left out.
        /// </summary>
        private static XlsxRenderOptions XlsxOptionsWithConverter(XlsxRenderOptions? options)
        {
            options ??= new XlsxRenderOptions();
            return options.ImageConverter is null ? options with { ImageConverter = SkiaImages.Converter } : options;
        }

        /// <summary>
        /// PathBase + the prefix with its route parameters (<c>/c/{tenant}/viewer</c>) replaced by this request's
        /// values, so every URL the viewer hands out stays under the same tenant, customer…
        /// </summary>
        private string BaseUrl(HttpContext ctx)
        {
            if (prefix.Parameters.Count == 0) return ctx.Request.PathBase.Add(new PathString(prefix.RawText!)).Value!;

            var sb = new StringBuilder();
            foreach (var segment in prefix.PathSegments)
            {
                sb.Append('/');
                foreach (var part in segment.Parts)
                {
                    sb.Append(part switch
                    {
                        RoutePatternLiteralPart literal => literal.Content,
                        RoutePatternSeparatorPart separator => separator.Content,
                        RoutePatternParameterPart parameter =>
                            Uri.EscapeDataString(Convert.ToString(ctx.GetRouteValue(parameter.Name), System.Globalization.CultureInfo.InvariantCulture) ?? ""),
                        _ => "",
                    });
                }
            }
            return ctx.Request.PathBase.Add(new PathString(sb.ToString())).Value!;
        }

        public Task ServeViewerPage(HttpContext ctx)
        {
            var reportId = (string)ctx.GetRouteValue("reportId")!;
            var baseUrl = BaseUrl(ctx);
            var src = $"{baseUrl}/{Uri.EscapeDataString(reportId)}/open{ctx.Request.QueryString}";
            var lang = WebUtility.HtmlEncode(NegotiateLanguage(ctx, options));
            var headHtml = options.HeadHtml + options.HeadHtmlResolver?.Invoke(ctx);
            ctx.Response.Headers.ContentLanguage = lang;
            if (options.Language is null && options.LanguageResolver is null) ctx.Response.Headers.Vary = "Accept-Language";

            var html = $$"""
                <!doctype html>
                <html lang="{{lang}}">
                <head>
                <meta charset="utf-8">
                <meta name="viewport" content="width=device-width, initial-scale=1">
                <title>{{WebUtility.HtmlEncode(reportId)}}</title>
                <style>html,body{margin:0;height:100%;background:#525659}netreporter-viewer{display:block;height:100%}</style>
                {{headHtml}}
                <script type="module" src="{{WebUtility.HtmlEncode($"{baseUrl}/_viewer/viewer.js?v={ScriptVersion}")}}"></script>
                </head>
                <body>
                <netreporter-viewer src="{{WebUtility.HtmlEncode(src)}}" lang="{{lang}}" set-title></netreporter-viewer>
                </body>
                </html>
                """;
            ctx.Response.ContentType = "text/html; charset=utf-8";
            ctx.Response.Headers.CacheControl = "no-store";
            return ctx.Response.WriteAsync(html, Encoding.UTF8);
        }

        public async Task Open(HttpContext ctx)
        {
            var reportId = (string)ctx.GetRouteValue("reportId")!;
            var aborted = ctx.RequestAborted;
            ctx.Response.Headers.CacheControl = "no-store";

            ReportDefinition? report;
            Core.RenderList.RenderList layout;
            var request = new ReportRequest(reportId, ctx);
            try
            {
                var resolver = source ?? ctx.RequestServices.GetRequiredService<IReportSource>();
                report = await resolver.ResolveAsync(request, aborted);
                if (report is null)
                {
                    await WriteError(ctx, StatusCodes.Status404NotFound, "not-found", null);
                    return;
                }

                var engine = new LayoutEngine(
                    options.TextMeasurer ?? SkiaTextMeasurer.Instance,
                    options.BarcodeGenerator ?? ZXingBarcodeGenerator.Instance);
                layout = engine.Layout(report, aborted);
            }
            catch (OperationCanceledException) when (aborted.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                Logger(ctx).LogError(ex, "NetReporter viewer could not open report {ReportId}", reportId);
                await WriteError(ctx, StatusCodes.Status500InternalServerError, "render-failed",
                    options.IncludeErrorDetails ? $"{ex.GetType().Name}: {ex.Message}" : null);
                return;
            }

            var doc = new ViewerDocument(reportId, report, layout, CurrentUser(ctx))
            {
                Formats = options.Formats & (request.Formats ?? ViewerFormats.All)
                          & (CsvRenderer.HasTable(report) ? ViewerFormats.All : ~ViewerFormats.Csv),
                State = request.State,
            };
            var token = store.Add(doc);
            var docUrl = $"{BaseUrl(ctx)}/_doc/{token}";
            doc.SetImagesUrl(docUrl + "/images");

            ctx.Response.ContentType = "application/json; charset=utf-8";
            await using var json = new Utf8JsonWriter(ctx.Response.Body);
            json.WriteStartObject();
            json.WriteString("title", report.Title ?? report.Name);
            json.WriteString("fileName", FileBaseName(report));
            json.WriteNumber("pageCount", doc.PageCount);
            json.WriteNumber("pageWidth", layout.Page.Size.Width);
            json.WriteNumber("pageHeight", layout.Page.Size.Height);
            json.WriteString("pageUrl", docUrl + "/pages/");
            json.WriteStartObject("exports");
            if (doc.Formats.HasFlag(ViewerFormats.Pdf)) json.WriteString("pdf", docUrl + "/export/pdf");
            if (doc.Formats.HasFlag(ViewerFormats.Xlsx)) json.WriteString("xlsx", docUrl + "/export/xlsx");
            if (doc.Formats.HasFlag(ViewerFormats.Html)) json.WriteString("html", docUrl + "/export/html");
            if (doc.Formats.HasFlag(ViewerFormats.Csv)) json.WriteString("csv", docUrl + "/export/csv");
            if (options.EscPos is { AllowDownload: true }) json.WriteString("escpos", docUrl + "/export/escpos");
            json.WriteEndObject();
            // Impresión directa: el componente muestra el botón solo cuando el servidor ofrece la URL; con
            // printerSettings el navegador puede configurar su propia impresora (diálogo ⚙ + printer-status).
            if (options.EscPos is { } escPos && (escPos.Printer is not null || escPos.AllowClientSettings))
            {
                json.WriteString("printer", docUrl + "/print");
                json.WriteString("drawer", docUrl + "/drawer");
                json.WriteBoolean("serverPrinter", escPos.Printer is not null);
                if (escPos.AllowClientSettings)
                {
                    json.WriteBoolean("printerSettings", true);
                    json.WriteString("printerStatus", docUrl + "/printer-status");
                }
            }
            json.WriteEndObject();
        }

        public async Task ServePage(HttpContext ctx)
        {
            var doc = store.Get((string)ctx.GetRouteValue("token")!, CurrentUser(ctx));
            var pageOk = int.TryParse(ctx.GetRouteValue("page")?.ToString(),
                System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var page);
            if (doc is null || !pageOk || page < 1 || page > doc.PageCount)
            {
                ctx.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            var aborted = ctx.RequestAborted;
            string svg;
            try
            {
                svg = doc.RenderSvgPage(page - 1, aborted);
            }
            catch (OperationCanceledException) when (aborted.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                Logger(ctx).LogError(ex, "NetReporter viewer could not render page {Page} of report {ReportId}", page, doc.ReportId);
                ctx.Response.StatusCode = StatusCodes.Status500InternalServerError;
                return;
            }

            ctx.Response.ContentType = "image/svg+xml; charset=utf-8";
            ctx.Response.Headers.CacheControl = "private, max-age=3600";
            ctx.Response.Headers.XContentTypeOptions = "nosniff";
            // The page only references its own images; no scripts or external resources if someone opens it directly.
            ctx.Response.Headers.ContentSecurityPolicy = "default-src 'none'; img-src 'self' data:; style-src 'unsafe-inline'";
            await ctx.Response.WriteAsync(svg, Encoding.UTF8, aborted);
        }

        /// <summary>One of the document's images, referenced from its pages so a repeated logo is downloaded once.</summary>
        public async Task ServeImage(HttpContext ctx)
        {
            var doc = store.Get((string)ctx.GetRouteValue("token")!, CurrentUser(ctx));
            var indexOk = int.TryParse(ctx.GetRouteValue("index")?.ToString(),
                System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var index);
            (byte[] Content, string Mime)? content = null;
            if (doc is not null && indexOk)
            {
                try
                {
                    content = doc.ImageContent(index);
                }
                catch (Exception ex)
                {
                    Logger(ctx).LogError(ex, "NetReporter viewer could not read image {Index} of report {ReportId}", index, doc.ReportId);
                }
            }
            if (content is not { } image)
            {
                ctx.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            // Always a raster: an SVG is only ever served as the PNG its decoder produced, never as a document.
            ctx.Response.ContentType = image.Mime;
            ctx.Response.ContentLength = image.Content.Length;
            ctx.Response.Headers.CacheControl = "private, max-age=3600";
            ctx.Response.Headers.XContentTypeOptions = "nosniff";
            ctx.Response.Headers.ContentSecurityPolicy = "default-src 'none'";
            try
            {
                await ctx.Response.Body.WriteAsync(image.Content, ctx.RequestAborted);
            }
            catch (OperationCanceledException) when (ctx.RequestAborted.IsCancellationRequested)
            {
            }
        }

        /// <summary>
        /// <c>POST …/print</c>: renders the document as ESC/POS and sends it to the printer that
        /// <see cref="ViewerEscPosOptions.Printer"/> resolves for this request. 204 on success; otherwise a
        /// JSON <c>{"error": code}</c>: 404 <c>no-printer</c>, 409 <c>paper-end</c>/<c>cover-open</c>/<c>offline</c>/<c>error</c>
        /// (status check), 502 <c>unreachable</c> (connection/timeout), 500 <c>failed</c>.
        /// </summary>
        /// <summary>Printer and ticket settings a browser may send (JSON body) when <see cref="ViewerEscPosOptions.AllowClientSettings"/> is on.</summary>
        private sealed record ClientPrinterSettings(
            string? Host, int? Port, string? Paper, string? Cut, int? Feed, bool? Drawer, int? DrawerPin, string? Dithering, int? Threshold, int? Copies)
        {
            public bool HasPrinter => !string.IsNullOrWhiteSpace(Host);
        }

        private static async Task<ClientPrinterSettings?> ReadClientSettings(HttpContext ctx, CancellationToken aborted)
        {
            if (ctx.Request.ContentLength is 0 or null && !ctx.Request.HasJsonContentType()) return null;
            if (!ctx.Request.HasJsonContentType()) return null;
            try
            {
                return await JsonSerializer.DeserializeAsync<ClientPrinterSettings>(ctx.Request.Body,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true }, aborted).ConfigureAwait(false);
            }
            catch (JsonException)
            {
                return null;
            }
        }

        /// <summary>Renderer options for this request: the configured defaults plus the browser's paper/cut/drawer/dithering choices.</summary>
        private static EscPosRendererOptions RendererFor(ViewerEscPosOptions escPos, ClientPrinterSettings? client, double pageWidthPt)
        {
            if (client is null) return escPos.Renderer;
            var o = escPos.Renderer.Clone();
            switch ((client.Paper ?? "").ToLowerInvariant())
            {
                case "58": o.DotsPerLine = 384; break;
                case "80": o.DotsPerLine = 576; break;
                case "auto": o.DotsPerLine = pageWidthPt <= NetReporter.Core.Primitives.Units.Mm(60) ? 384 : 576; break;
            }
            switch ((client.Cut ?? "").ToLowerInvariant())
            {
                case "partial": o.Cut = EscPosCut.Partial; break;
                case "full": o.Cut = EscPosCut.Full; break;
                case "none": o.Cut = EscPosCut.None; break;
            }
            if (client.Feed is { } feed) o.FeedLinesBeforeCut = Math.Clamp(feed, 0, 255);
            if (client.Drawer is { } drawer) o.OpenCashDrawer = drawer;
            if (client.DrawerPin is { } pin) o.CashDrawerPin = pin == 1 ? 1 : 0;
            if (string.Equals(client.Dithering, "fs", StringComparison.OrdinalIgnoreCase)) o.Dithering = EscPosDithering.FloydSteinberg;
            else if (string.Equals(client.Dithering, "threshold", StringComparison.OrdinalIgnoreCase)) o.Dithering = EscPosDithering.Threshold;
            if (client.Threshold is { } threshold) o.Threshold = Math.Clamp(threshold, 0, 255);
            if (client.Copies is { } copies) o.Copies = Math.Clamp(copies, 1, 10);
            return o;
        }

        /// <summary>
        /// Printer for this request: the browser's (when allowed and sent) or the server's. Null means the
        /// response was already written (403 not allowed / 404 no printer).
        /// </summary>
        private async Task<IEscPosTransport?> ResolveTransport(HttpContext ctx, ViewerDocument doc, ViewerEscPosOptions escPos, ClientPrinterSettings? client, CancellationToken aborted)
        {
            if (client is { HasPrinter: true })
                return await ClientTransport(ctx, escPos, client).ConfigureAwait(false);
            var transport = escPos.Printer is not null ? await escPos.Printer(ctx, doc.ReportId, aborted).ConfigureAwait(false) : null;
            if (transport is null) await WriteJsonError(ctx, StatusCodes.Status404NotFound, "no-printer").ConfigureAwait(false);
            return transport;
        }

        /// <summary>
        /// <c>POST …/drawer</c>: opens the cash drawer without printing (<see cref="EscPosControl.OpenDrawer"/>) on the
        /// browser's printer or the server's; the pin comes from the browser settings or <see cref="EscPosRendererOptions.CashDrawerPin"/>.
        /// </summary>
        public async Task ServeDrawer(HttpContext ctx)
        {
            var doc = store.Get((string)ctx.GetRouteValue("token")!, CurrentUser(ctx));
            if (doc is null)
            {
                ctx.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }
            var escPos = options.EscPos;
            if (escPos is null || (escPos.Printer is null && !escPos.AllowClientSettings))
            {
                await WriteJsonError(ctx, StatusCodes.Status404NotFound, "no-printer").ConfigureAwait(false);
                return;
            }
            var aborted = ctx.RequestAborted;
            try
            {
                var client = escPos.AllowClientSettings ? await ReadClientSettings(ctx, aborted).ConfigureAwait(false) : null;
                var transport = await ResolveTransport(ctx, doc, escPos, client, aborted).ConfigureAwait(false);
                if (transport is null) return;
                var pin = client?.DrawerPin is { } p ? (p == 1 ? 1 : 0) : escPos.Renderer.CashDrawerPin;
                await transport.OpenDrawerAsync(pin, aborted).ConfigureAwait(false);
                ctx.Response.ContentType = "application/json; charset=utf-8";
                await ctx.Response.WriteAsync("{\"ok\":true}", aborted).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (aborted.IsCancellationRequested) { return; }
            catch (ArgumentException ex) { await WriteJsonError(ctx, StatusCodes.Status400BadRequest, "invalid-printer", ex.Message).ConfigureAwait(false); }
            catch (EscPosPrinterException ex)
            {
                Logger(ctx).LogWarning(ex, "NetReporter viewer could not reach the ESC/POS printer to open the drawer");
                await WriteJsonError(ctx, StatusCodes.Status502BadGateway, "unreachable", ex.Message).ConfigureAwait(false);
            }
        }

        /// <summary>Transport for a browser-configured printer, or null (with the error already written) when it is not allowed.</summary>
        private async Task<IEscPosTransport?> ClientTransport(HttpContext ctx, ViewerEscPosOptions escPos, ClientPrinterSettings client)
        {
            var host = client.Host!.Trim();
            var port = client.Port ?? 9100;
            if (!escPos.IsPrinterAllowed(host, port))
            {
                await WriteJsonError(ctx, StatusCodes.Status403Forbidden, "printer-not-allowed").ConfigureAwait(false);
                return null;
            }
            var defaults = escPos.ClientPrinterDefaults;
            return escPos.TransportFactory(new EscPosTcpPrinterOptions
            {
                Host = host,
                Port = port,
                ConnectTimeout = defaults.ConnectTimeout,
                SendTimeout = defaults.SendTimeout,
                StatusTimeout = defaults.StatusTimeout,
                NoDelay = defaults.NoDelay,
            });
        }

        /// <summary>
        /// <c>POST …/printer-status</c> (only with <see cref="ViewerEscPosOptions.AllowClientSettings"/>): asks the
        /// browser-configured printer its status for the settings dialog's "Test connection" button.
        /// </summary>
        public async Task ServePrinterStatus(HttpContext ctx)
        {
            var doc = store.Get((string)ctx.GetRouteValue("token")!, CurrentUser(ctx));
            var escPos = options.EscPos;
            if (doc is null || escPos is not { AllowClientSettings: true })
            {
                ctx.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }
            var aborted = ctx.RequestAborted;
            try
            {
                var client = await ReadClientSettings(ctx, aborted).ConfigureAwait(false);
                if (client is not { HasPrinter: true })
                {
                    await WriteJsonError(ctx, StatusCodes.Status400BadRequest, "invalid-printer").ConfigureAwait(false);
                    return;
                }
                var transport = await ClientTransport(ctx, escPos, client).ConfigureAwait(false);
                if (transport is null) return;
                if (transport is not IEscPosStatusSource statusSource)
                {
                    await WriteJsonError(ctx, StatusCodes.Status400BadRequest, "status-unsupported").ConfigureAwait(false);
                    return;
                }
                var status = await statusSource.QueryStatusAsync(aborted).ConfigureAwait(false);
                ctx.Response.ContentType = "application/json; charset=utf-8";
                await using var json = new Utf8JsonWriter(ctx.Response.Body);
                json.WriteStartObject();
                json.WriteBoolean("ok", true);
                json.WriteString("code", status.Code);
                json.WriteBoolean("ready", status.ReadyToPrint);
                json.WriteBoolean("online", status.Online);
                json.WriteBoolean("coverOpen", status.CoverOpen);
                json.WriteBoolean("paperEnd", status.PaperEnd);
                json.WriteBoolean("paperNearEnd", status.PaperNearEnd);
                json.WriteBoolean("error", status.Error);
                json.WriteEndObject();
            }
            catch (OperationCanceledException) when (aborted.IsCancellationRequested)
            {
                return;
            }
            catch (ArgumentException ex)
            {
                await WriteJsonError(ctx, StatusCodes.Status400BadRequest, "invalid-printer", ex.Message).ConfigureAwait(false);
            }
            catch (EscPosPrinterException ex)
            {
                await WriteJsonError(ctx, StatusCodes.Status502BadGateway, "unreachable", ex.Message).ConfigureAwait(false);
            }
        }

        /// <summary>
        /// <c>POST …/print</c>: renders the document as ESC/POS and sends it to the printer. With
        /// <see cref="ViewerEscPosOptions.AllowClientSettings"/> a JSON body may carry the browser's printer and
        /// ticket settings; otherwise (or without a host in the body) the printer comes from
        /// <see cref="ViewerEscPosOptions.Printer"/>. 204 on success; otherwise a JSON <c>{"error": code}</c>:
        /// 404 <c>no-printer</c>, 403 <c>printer-not-allowed</c>, 409 <c>paper-end</c>/<c>cover-open</c>/<c>offline</c>/<c>error</c>
        /// (status check), 502 <c>unreachable</c> (connection/timeout), 500 <c>failed</c>.
        /// </summary>
        public async Task ServePrint(HttpContext ctx)
        {
            var doc = store.Get((string)ctx.GetRouteValue("token")!, CurrentUser(ctx));
            if (doc is null)
            {
                ctx.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }
            var escPos = options.EscPos;
            if (escPos is null || (escPos.Printer is null && !escPos.AllowClientSettings))
            {
                await WriteJsonError(ctx, StatusCodes.Status404NotFound, "no-printer").ConfigureAwait(false);
                return;
            }

            var aborted = ctx.RequestAborted;
            try
            {
                var client = escPos.AllowClientSettings ? await ReadClientSettings(ctx, aborted).ConfigureAwait(false) : null;
                var transport = await ResolveTransport(ctx, doc, escPos, client, aborted).ConfigureAwait(false);
                if (transport is null) return;
                var paperNearEnd = false;
                if (escPos.CheckStatusBeforePrint && transport is IEscPosStatusSource statusSource)
                {
                    var status = await statusSource.QueryStatusAsync(aborted).ConfigureAwait(false);
                    if (!status.ReadyToPrint)
                    {
                        await WriteJsonError(ctx, StatusCodes.Status409Conflict, status.Code).ConfigureAwait(false);
                        return;
                    }
                    paperNearEnd = status.PaperNearEnd;
                }
                var renderer = RendererFor(escPos, client, doc.RenderList.Page.Size.Width);
                var bytes = new EscPosRenderer(renderer).Render(doc.RenderList, aborted);
                await transport.SendAsync(bytes, aborted).ConfigureAwait(false);
                // 200 con detalle (antes 204): el cliente avisa cuando el papel está por acabarse.
                ctx.Response.ContentType = "application/json; charset=utf-8";
                await using var json = new Utf8JsonWriter(ctx.Response.Body);
                json.WriteStartObject();
                json.WriteBoolean("ok", true);
                json.WriteNumber("bytes", bytes.Length);
                json.WriteNumber("copies", renderer.Copies);
                json.WriteBoolean("paperNearEnd", paperNearEnd);
                json.WriteEndObject();
            }
            catch (ArgumentException ex)
            {
                await WriteJsonError(ctx, StatusCodes.Status400BadRequest, "invalid-printer", ex.Message).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (aborted.IsCancellationRequested)
            {
                return;
            }
            catch (EscPosPrinterException ex)
            {
                Logger(ctx).LogWarning(ex, "NetReporter viewer could not reach the ESC/POS printer for report {ReportId}", doc.ReportId);
                await WriteJsonError(ctx, StatusCodes.Status502BadGateway, "unreachable", ex.Message).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Logger(ctx).LogError(ex, "NetReporter viewer could not print report {ReportId} as ESC/POS", doc.ReportId);
                await WriteJsonError(ctx, StatusCodes.Status500InternalServerError, "failed", ex.Message).ConfigureAwait(false);
            }
        }

        private async Task WriteJsonError(HttpContext ctx, int statusCode, string code, string? detail = null)
        {
            ctx.Response.StatusCode = statusCode;
            ctx.Response.ContentType = "application/json; charset=utf-8";
            await using var json = new Utf8JsonWriter(ctx.Response.Body);
            json.WriteStartObject();
            json.WriteString("error", code);
            if (detail is not null && options.IncludeErrorDetails) json.WriteString("detail", detail);
            json.WriteEndObject();
        }

        public async Task ServeExport(HttpContext ctx)
        {
            var doc = store.Get((string)ctx.GetRouteValue("token")!, CurrentUser(ctx));
            var format = ((string)ctx.GetRouteValue("format")!).ToLowerInvariant();
            var allowed = doc is not null && format switch
            {
                "pdf" => doc.Formats.HasFlag(ViewerFormats.Pdf),
                "html" => doc.Formats.HasFlag(ViewerFormats.Html),
                "xlsx" => doc.Formats.HasFlag(ViewerFormats.Xlsx),
                "csv" => doc.Formats.HasFlag(ViewerFormats.Csv),
                "escpos" => options.EscPos is { AllowDownload: true },
                _ => false,
            };
            if (doc is null || !allowed)
            {
                ctx.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            var aborted = ctx.RequestAborted;
            byte[] bytes;
            string contentType;
            try
            {
                (bytes, contentType) = format switch
                {
                    "pdf" => (new PdfRenderer(options.PdfOptions).Render(doc.RenderList, aborted), "application/pdf"),
                    "html" => (Encoding.UTF8.GetBytes(new HtmlRenderer().Render(doc.RenderList,
                                  new HtmlRenderOptions { Title = doc.Report.Title ?? doc.Report.Name }, aborted)),
                              "text/html; charset=utf-8"),
                    "escpos" => (new EscPosRenderer(options.EscPos!.Renderer).Render(doc.RenderList, aborted),
                                 "application/octet-stream"),
                    "csv" => (new CsvRenderer().Render(doc.Report, options.CsvOptions), "text/csv; charset=utf-8"),
                    "xlsx" => (new XlsxRenderer().Render(doc.Report, XlsxOptionsWithConverter(options.XlsxOptions)),
                               "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"),
                    _ => throw new UnreachableException(format),
                };
            }
            catch (OperationCanceledException) when (aborted.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                Logger(ctx).LogError(ex, "NetReporter viewer could not export report {ReportId} to {Format}", doc.ReportId, format);
                ctx.Response.StatusCode = StatusCodes.Status500InternalServerError;
                return;
            }

            var inline = ctx.Request.Query["inline"] == "1";
            if (options.OnExport is { } onExport)
            {
                try
                {
                    await onExport(new ViewerExportContext(ctx, doc.ReportId, format, bytes.Length, inline, doc.State), aborted);
                }
                catch (OperationCanceledException) when (aborted.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception ex)
                {
                    // The application couldn't record the export (an audit, say): nothing leaves.
                    Logger(ctx).LogError(ex, "NetReporter viewer export hook failed for report {ReportId} ({Format})", doc.ReportId, format);
                    ctx.Response.StatusCode = StatusCodes.Status500InternalServerError;
                    return;
                }
            }

            var disposition = new ContentDispositionHeaderValue(inline ? "inline" : "attachment");
            disposition.SetHttpFileName($"{FileBaseName(doc.Report)}.{format}");
            ctx.Response.Headers.ContentDisposition = disposition.ToString();
            ctx.Response.Headers.CacheControl = "private, no-cache";
            ctx.Response.Headers.XContentTypeOptions = "nosniff";
            ctx.Response.ContentType = contentType;
            ctx.Response.ContentLength = bytes.Length;
            await ctx.Response.Body.WriteAsync(bytes, aborted);
        }

        private static async Task WriteError(HttpContext ctx, int status, string code, string? detail)
        {
            ctx.Response.StatusCode = status;
            ctx.Response.ContentType = "application/json; charset=utf-8";
            await using var json = new Utf8JsonWriter(ctx.Response.Body);
            json.WriteStartObject();
            json.WriteString("error", code);
            if (detail is not null) json.WriteString("detail", detail);
            json.WriteEndObject();
        }
    }

    /// <summary>
    /// Language of the full-page viewer: <see cref="ReportViewerOptions.Language"/> when set; otherwise the first
    /// <c>Accept-Language</c> entry (by quality) that matches one of <see cref="ReportViewerOptions.SupportedLanguages"/>,
    /// exactly (<c>pt-BR</c>) or by language (<c>es-HN</c> → <c>es</c>); otherwise the first supported language.
    /// </summary>
    internal static string NegotiateLanguage(HttpContext ctx, ReportViewerOptions options)
    {
        if (options.LanguageResolver?.Invoke(ctx) is { } resolved && !string.IsNullOrWhiteSpace(resolved))
            return resolved.Trim().ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(options.Language)) return options.Language.Trim().ToLowerInvariant();

        var supported = options.SupportedLanguages.Where(l => !string.IsNullOrWhiteSpace(l)).Select(l => l.Trim().ToLowerInvariant()).ToList();
        if (supported.Count == 0) return "en";

        var accepted = ctx.Request.GetTypedHeaders().AcceptLanguage
            .Where(l => l.Value.HasValue && l.Value.Value != "*")
            .OrderByDescending(l => l.Quality ?? 1.0)
            .Select(l => l.Value.Value!.ToLowerInvariant());
        foreach (var tag in accepted)
        {
            if (supported.Contains(tag)) return tag;
            var language = tag.Split('-')[0];
            if (supported.Contains(language)) return language;
        }
        return supported[0];
    }

    /// <summary>File name without extension: resolved <c>fileName:</c> → title → name, minus invalid characters.</summary>
    internal static string FileBaseName(ReportDefinition report)
    {
        var raw = !string.IsNullOrWhiteSpace(report.FileName) ? report.FileName
                : !string.IsNullOrWhiteSpace(report.Title) ? report.Title
                : report.Name;
        var invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(raw.Length);
        foreach (var c in raw.Trim())
            sb.Append(Array.IndexOf(invalid, c) >= 0 || c is '/' or '\\' or ':' or '*' or '?' or '"' or '<' or '>' or '|' ? '_' : c);
        var name = sb.ToString().Trim('.', ' ');
        return name.Length == 0 ? "report" : name;
    }
}
