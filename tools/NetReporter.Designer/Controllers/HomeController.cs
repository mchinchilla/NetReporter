using System.Globalization;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using NetReporter.Core.Layout;
using NetReporter.Core.RenderList;
using NetReporter.Designer.Models;
using NetReporter.Designer.Services;
using NetReporter.Barcodes;
using NetReporter.Html;
using NetReporter.Pdf;
using NetReporter.Svg;
using NetReporter.Templates;
using NetReporter.Templates.Schema;

using NetReporter.EscPos;

namespace NetReporter.Designer.Controllers;

public sealed class HomeController : Controller
{
    private readonly SvgRenderer _svg = new();
    private readonly TemplateStore _store;
    private readonly SampleStore _samples;
    private readonly IStringLocalizer<DesignerStrings> _l;

    public HomeController(TemplateStore store, SampleStore samples, IStringLocalizer<DesignerStrings> localizer)
    {
        _store = store;
        _samples = samples;
        _l = localizer;
    }

    /// <summary>Remembers the UI language in the culture cookie (one year) and returns to the designer.</summary>
    [HttpGet]
    public IActionResult SetLanguage(string? culture, string? returnUrl = null)
    {
        if (culture is not ("es" or "en")) return BadRequest();
        Response.Cookies.Append(
            CookieRequestCultureProvider.DefaultCookieName,
            CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(culture)),
            new CookieOptions { Expires = DateTimeOffset.UtcNow.AddYears(1), IsEssential = true, SameSite = SameSiteMode.Lax });
        return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl! : "/");
    }

    public IActionResult Index()
    {
        return View(new DesignerViewModel
        {
            Yaml = DefaultContent.Yaml,
            Json = DefaultContent.Json
        });
    }

    [HttpPost]
    public IActionResult Preview([FromForm] PreviewRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return PartialView("_Preview", BuildPreview(request.Yaml, request.Json));
    }

    [HttpPost]
    public async Task<IActionResult> Move([FromForm] MoveRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return await ApplyChange(
            request.Json,
            () => YamlReportRewriter.MoveElement(
                request.Yaml ?? string.Empty,
                request.Path ?? string.Empty,
                request.DeltaX,
                request.DeltaY));
    }

    [HttpPost]
    public async Task<IActionResult> Update([FromForm] UpdateRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        // Un SVG que no se va a dibujar se avisa al elegirlo, en vez de dejar el hueco en la página.
        if (RejectedSvg(request.Source) is { } rejected)
            return Json(new { error = _l["Server.SvgRejected", rejected].Value, toast = true });
        var patch = new ElementPatch
        {
            X = request.X, Y = request.Y, Width = request.Width, Height = request.Height,
            Style = request.Style, Content = request.Content,
            Color = request.Color, Thickness = request.Thickness, Fill = request.Fill,
            Rows = request.Rows,
            HeaderMode = request.HeaderMode,
            HeaderHeight = request.HeaderHeight,
            RowHeight = request.RowHeight,
            HeaderStyle = request.HeaderStyle,
            RowStyle = request.RowStyle,
            AlternateRowStyle = request.AlternateRowStyle,
            MinRowsBeforeBreak = request.MinRowsBeforeBreak,
            Visible = request.Visible,
            CornerRadius = request.CornerRadius,
            Source = request.Source,
            Fit = request.Fit,
            Value = request.Value,
            BarcodeFormat = request.BarcodeFormat,
            BarcodeForeground = request.BarcodeForeground,
            BarcodeBackground = request.BarcodeBackground,
            ChartType = request.ChartType,
            Category = request.Category,
            Title = request.Title,
            Legend = request.Legend,
            ShowValues = request.ShowValues,
            ShowPercent = request.ShowPercent,
            Stacked = request.Stacked,
            ValueFormat = request.ValueFormat,
            BarRadius = request.BarRadius,
            ColorScheme = request.ColorScheme
        };
        return await ApplyChange(
            request.Json,
            () => YamlReportRewriter.ApplyPatch(
                request.Yaml ?? string.Empty,
                request.Path ?? string.Empty,
                patch));
    }

    [HttpPost]
    public async Task<IActionResult> Delete([FromForm] DeleteRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return await ApplyChange(
            request.Json,
            () => YamlReportRewriter.DeleteElement(
                request.Yaml ?? string.Empty,
                request.Path ?? string.Empty));
    }

    [HttpPost]
    public async Task<IActionResult> UpdateColumns([FromForm] UpdateColumnsRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        List<TableColumnYaml> cols;
        try
        {
            var parsed = System.Text.Json.JsonSerializer.Deserialize<List<TableColumnPayload>>(
                request.ColumnsJson ?? "[]",
                new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                ?? new List<TableColumnPayload>();
            cols = parsed.Select(p => new TableColumnYaml
            {
                Header = p.Header,
                Binding = p.Binding,
                Width = p.Width,
                Format = string.IsNullOrWhiteSpace(p.Format) ? null : p.Format,
                Align = string.IsNullOrWhiteSpace(p.Align) ? "left" : p.Align
            }).ToList();
        }
        catch (Exception ex)
        {
            return Json(new { error = _l["Server.ColumnsJsonInvalid", ex.Message].Value });
        }

        return await ApplyChange(
            request.Json,
            () => YamlReportRewriter.UpdateColumns(
                request.Yaml ?? string.Empty,
                request.Path ?? string.Empty,
                cols));
    }

    // === Multi-selección + clipboard ===

    private static readonly System.Text.Json.JsonSerializerOptions s_jsonOptions =
        new() { PropertyNameCaseInsensitive = true };

    [HttpPost]
    public async Task<IActionResult> MoveMany([FromForm] MoveManyRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return await ApplyChange(request.Json, () =>
        {
            var moves = System.Text.Json.JsonSerializer.Deserialize<List<MovePayload>>(request.MovesJson ?? "[]", s_jsonOptions)
                        ?? new List<MovePayload>();
            return YamlReportRewriter.MoveElements(
                request.Yaml ?? string.Empty,
                moves.Where(m => !string.IsNullOrWhiteSpace(m.Path)).Select(m => (m.Path!, m.Dx, m.Dy)));
        });
    }

    [HttpPost]
    public async Task<IActionResult> DeleteMany([FromForm] MultiPathRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return await ApplyChange(request.Json, () =>
            YamlReportRewriter.DeleteElements(request.Yaml ?? string.Empty, ParsePaths(request.PathsJson)));
    }

    [HttpPost]
    public IActionResult Copy([FromForm] MultiPathRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        try
        {
            var clipboard = YamlReportRewriter.CopyElements(request.Yaml ?? string.Empty, ParsePaths(request.PathsJson));
            return Json(new { clipboard });
        }
        catch (Exception ex) { return Json(new { error = $"{ex.GetType().Name}: {ex.Message}" }); }
    }

    [HttpPost]
    public async Task<IActionResult> Paste([FromForm] PasteRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        string newYaml;
        IReadOnlyList<string> newPaths;
        try
        {
            (newYaml, newPaths) = YamlReportRewriter.PasteElements(
                request.Yaml ?? string.Empty, request.Clipboard ?? string.Empty,
                request.BandIndex, request.OffsetX, request.OffsetY);
        }
        catch (Exception ex) { return Json(new { error = $"{ex.GetType().Name}: {ex.Message}" }); }

        var preview = BuildPreview(newYaml, request.Json ?? "{}");
        var previewHtml = await RenderPartialToString("_Preview", preview);
        return Json(new { yaml = newYaml, previewHtml, newPaths });
    }

    [HttpPost]
    public async Task<IActionResult> UpdateSeries([FromForm] UpdateSeriesRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return await ApplyChange(request.Json, () =>
        {
            var parsed = System.Text.Json.JsonSerializer.Deserialize<List<ChartSeriesPayload>>(request.SeriesJson ?? "[]", s_jsonOptions)
                         ?? new List<ChartSeriesPayload>();
            return YamlReportRewriter.UpdateSeries(request.Yaml ?? string.Empty, request.Path ?? string.Empty,
                parsed.Select(p => new ChartSeriesYaml { Name = p.Name, Value = p.Value, Color = p.Color }).ToList());
        });
    }

    private static List<string> ParsePaths(string? json) =>
        System.Text.Json.JsonSerializer.Deserialize<List<string>>(json ?? "[]", s_jsonOptions) ?? new List<string>();

    [HttpPost]
    public async Task<IActionResult> Duplicate([FromForm] DuplicateRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        string newYaml;
        string newPath;
        try
        {
            (newYaml, newPath) = YamlReportRewriter.DuplicateElement(
                request.Yaml ?? string.Empty,
                request.Path ?? string.Empty);
        }
        catch (Exception ex)
        {
            return Json(new { error = $"{ex.GetType().Name}: {ex.Message}" });
        }

        var preview = BuildPreview(newYaml, request.Json ?? "{}");
        var previewHtml = await RenderPartialToString("_Preview", preview);
        return Json(new { yaml = newYaml, previewHtml, newPath });
    }

    [HttpPost]
    public async Task<IActionResult> AddBand([FromForm] AddBandRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return await ApplyChange(
            request.Json,
            () => YamlReportRewriter.AddBand(
                request.Yaml ?? string.Empty,
                request.Kind ?? "Detail",
                request.Height).Yaml);
    }

    [HttpPost]
    public async Task<IActionResult> DeleteBand([FromForm] BandIndexRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return await ApplyChange(
            request.Json,
            () => YamlReportRewriter.DeleteBand(
                request.Yaml ?? string.Empty,
                request.BandIndex));
    }

    [HttpPost]
    public async Task<IActionResult> MoveBand([FromForm] MoveBandRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return await ApplyChange(
            request.Json,
            () => YamlReportRewriter.MoveBand(
                request.Yaml ?? string.Empty,
                request.FromIndex,
                request.ToIndex));
    }

    [HttpPost]
    public IActionResult ExportPdf([FromForm] PreviewRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        try
        {
            var template = YamlReportLoader.Parse(request.Yaml ?? string.Empty);
            var report = template.Bind(request.Json ?? "{}");
            var layout = new LayoutEngine(SkiaTextMeasurer.Instance, ZXingBarcodeGenerator.Instance).Layout(report);
            var bytes = new PdfRenderer().Render(layout);
            return File(bytes, "application/pdf", ResolveExportFileName(report, "pdf"));
        }
        catch (Exception ex)
        {
            return Content(_l["Server.ExportError", "PDF", $"{ex.GetType().Name}: {ex.Message}"].Value,
                           "text/plain", System.Text.Encoding.UTF8);
        }
    }

    // === ESC/POS (impresoras térmicas) ===

    /// <summary>
    /// Opciones del renderer a partir del diálogo de impresora. Papel "auto": hasta 60 mm de página →
    /// rollo de 58 mm (384 puntos), si no → 80 mm (576); páginas más anchas se escalan al rollo.
    /// </summary>
    private static EscPosRendererOptions BuildEscPosOptions(EscPosRequest request, double pageWidthPt)
    {
        var options = (request.Paper ?? "auto").ToLowerInvariant() switch
        {
            "58" => EscPosRendererOptions.ForRoll58(),
            "80" => EscPosRendererOptions.ForRoll80(),
            _ => pageWidthPt <= NetReporter.Core.Primitives.Units.Mm(60) ? EscPosRendererOptions.ForRoll58() : EscPosRendererOptions.ForRoll80(),
        };
        options.Cut = (request.Cut ?? "partial").ToLowerInvariant() switch
        {
            "full" => EscPosCut.Full,
            "none" => EscPosCut.None,
            _ => EscPosCut.Partial,
        };
        if (request.FeedLines is { } feed) options.FeedLinesBeforeCut = Math.Clamp(feed, 0, 255);
        options.OpenCashDrawer = request.OpenDrawer;
        options.CashDrawerPin = request.DrawerPin == 1 ? 1 : 0;
        if (string.Equals(request.Dithering, "fs", StringComparison.OrdinalIgnoreCase))
        {
            options.Dithering = EscPosDithering.FloydSteinberg;
            options.Threshold = Math.Clamp(request.Threshold ?? 128, 0, 255);
        }
        else if (request.Threshold is { } threshold)
        {
            options.Threshold = Math.Clamp(threshold, 0, 255);
        }
        if (request.Copies is { } copies) options.Copies = Math.Clamp(copies, 1, 10);
        return options;
    }

    /// <summary>
    /// Misma política que el visor: el Designer solo abre conexiones a impresoras con IP privada, de loopback
    /// o link-local (<see cref="EscPosPrinterPolicy.IsPrivateAddress"/>); otra cosa responde <c>printer-not-allowed</c>.
    /// </summary>
    private static bool PrinterAllowed(EscPosRequest request) => EscPosPrinterPolicy.IsPrivateAddress(request.Host, request.Port);

    private static EscPosTcpPrinter BuildPrinter(EscPosRequest request) => new(new EscPosTcpPrinterOptions
    {
        Host = request.Host?.Trim() ?? string.Empty,
        Port = request.Port,
        ConnectTimeout = TimeSpan.FromSeconds(3),
        SendTimeout = TimeSpan.FromSeconds(15),
        StatusTimeout = TimeSpan.FromSeconds(2),
    });

    /// <summary>Abre la gaveta sin imprimir (<see cref="EscPosControl.OpenDrawer"/>) en la impresora del diálogo.</summary>
    [HttpPost]
    public async Task<IActionResult> DrawerEscPos([FromForm] EscPosRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var aborted = HttpContext.RequestAborted;
        try
        {
            if (!PrinterAllowed(request)) return Json(new { error = "printer-not-allowed" });
            await BuildPrinter(request).OpenDrawerAsync(request.DrawerPin == 1 ? 1 : 0, aborted);
            return Json(new { ok = true });
        }
        catch (OperationCanceledException) when (aborted.IsCancellationRequested) { return new EmptyResult(); }
        catch (ArgumentException ex) { return Json(new { error = "invalid-printer", detail = ex.Message }); }
        catch (EscPosPrinterException ex) { return Json(new { error = "unreachable", detail = ex.Message }); }
    }

    /// <summary>Bytes ESC/POS del ticket (raster) con los ajustes del diálogo de impresora.</summary>
    [HttpPost]
    public IActionResult ExportEscPos([FromForm] EscPosRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        try
        {
            var template = YamlReportLoader.Parse(request.Yaml ?? string.Empty);
            var report = template.Bind(request.Json ?? "{}");
            var layout = new LayoutEngine(SkiaTextMeasurer.Instance, ZXingBarcodeGenerator.Instance).Layout(report);
            var bytes = new EscPosRenderer(BuildEscPosOptions(request, layout.Page.Size.Width)).Render(layout, HttpContext.RequestAborted);
            return File(bytes, "application/octet-stream", ResolveExportFileName(report, "escpos"));
        }
        catch (Exception ex)
        {
            return Content(_l["Server.ExportError", "ESC/POS", $"{ex.GetType().Name}: {ex.Message}"].Value,
                           "text/plain", System.Text.Encoding.UTF8);
        }
    }

    /// <summary>
    /// Estado de la impresora (DLE EOT) para el botón "Probar conexión" del diálogo: <c>{ ok, code, ready,
    /// online, coverOpen, paperEnd, paperNearEnd, error }</c> o <c>{ error: "unreachable" | "invalid-printer", detail }</c>.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> StatusEscPos([FromForm] EscPosRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var aborted = HttpContext.RequestAborted;
        try
        {
            if (!PrinterAllowed(request)) return Json(new { error = "printer-not-allowed" });
            var status = await BuildPrinter(request).QueryStatusAsync(aborted);
            return Json(new
            {
                ok = true,
                code = status.Code,
                ready = status.ReadyToPrint,
                online = status.Online,
                coverOpen = status.CoverOpen,
                paperEnd = status.PaperEnd,
                paperNearEnd = status.PaperNearEnd,
                error = status.Error,
            });
        }
        catch (OperationCanceledException) when (aborted.IsCancellationRequested) { return new EmptyResult(); }
        catch (ArgumentException ex) { return Json(new { error = "invalid-printer", detail = ex.Message }); }
        catch (EscPosPrinterException ex) { return Json(new { error = "unreachable", detail = ex.Message }); }
    }

    /// <summary>
    /// Imprime el ticket en la impresora del diálogo: consulta su estado (DLE EOT) y, si está lista, manda
    /// los bytes. Responde <c>{ ok, bytes }</c> o <c>{ error: código, detail }</c> con los mismos códigos
    /// estables del visor (<c>paper-end</c>, <c>cover-open</c>, <c>offline</c>, <c>error</c>, <c>unreachable</c>, <c>failed</c>).
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> PrintEscPos([FromForm] EscPosRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var aborted = HttpContext.RequestAborted;
        try
        {
            if (!PrinterAllowed(request)) return Json(new { error = "printer-not-allowed" });
            var printer = BuildPrinter(request);

            var template = YamlReportLoader.Parse(request.Yaml ?? string.Empty);
            var report = template.Bind(request.Json ?? "{}");
            var layout = new LayoutEngine(SkiaTextMeasurer.Instance, ZXingBarcodeGenerator.Instance).Layout(report);
            var options = BuildEscPosOptions(request, layout.Page.Size.Width);
            var bytes = new EscPosRenderer(options).Render(layout, aborted);

            var status = await printer.QueryStatusAsync(aborted);
            if (!status.ReadyToPrint) return Json(new { error = status.Code });

            await printer.SendAsync(bytes, aborted);
            return Json(new { ok = true, bytes = bytes.Length, copies = options.Copies, paperNearEnd = status.PaperNearEnd });
        }
        catch (OperationCanceledException) when (aborted.IsCancellationRequested)
        {
            return new EmptyResult();
        }
        catch (ArgumentException ex)
        {
            return Json(new { error = "invalid-printer", detail = ex.Message });
        }
        catch (EscPosPrinterException ex)
        {
            return Json(new { error = "unreachable", detail = ex.Message });
        }
        catch (Exception ex)
        {
            return Json(new { error = "failed", detail = $"{ex.GetType().Name}: {ex.Message}" });
        }
    }

    [HttpPost]
    public IActionResult ExportHtml([FromForm] PreviewRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        try
        {
            var template = YamlReportLoader.Parse(request.Yaml ?? string.Empty);
            var report = template.Bind(request.Json ?? "{}");
            var layout = new LayoutEngine(SkiaTextMeasurer.Instance, ZXingBarcodeGenerator.Instance).Layout(report);
            var html = new HtmlRenderer().Render(layout,
                new HtmlRenderOptions { Title = report.Title ?? report.Name });
            var fileName = ResolveExportFileName(report, "html");
            // Content-Disposition para que el browser proponga el filename al guardar.
            Response.Headers["Content-Disposition"] =
                $"inline; filename=\"{fileName}\"";
            return Content(html, "text/html", System.Text.Encoding.UTF8);
        }
        catch (Exception ex)
        {
            return Content($"<!doctype html><body><pre>{System.Net.WebUtility.HtmlEncode(_l["Server.ExportError", "HTML", $"{ex.GetType().Name}: {ex.Message}"].Value)}</pre></body>",
                           "text/html", System.Text.Encoding.UTF8);
        }
    }

    [HttpPost]
    public IActionResult ExportXlsx([FromForm] PreviewRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        try
        {
            var template = YamlReportLoader.Parse(request.Yaml ?? string.Empty);
            var report = template.Bind(request.Json ?? "{}");
            // XlsxRenderer es semántico: consume ReportDefinition directo, no usa LayoutEngine.
            // El conversor pasa a PNG las imágenes que ClosedXML no lee (SVG, ICO).
            var bytes = new NetReporter.Xlsx.XlsxRenderer().Render(report,
                new NetReporter.Xlsx.XlsxRenderOptions { ImageConverter = SkiaImages.Converter });
            return File(bytes,
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                ResolveExportFileName(report, "xlsx"));
        }
        catch (Exception ex)
        {
            return Content(_l["Server.ExportError", "XLSX", $"{ex.GetType().Name}: {ex.Message}"].Value,
                           "text/plain", System.Text.Encoding.UTF8);
        }
    }

    private static string ResolveExportFileName(
        NetReporter.Core.Definition.ReportDefinition report, string extension)
    {
        // Prioridad: FileName resuelto → Title sanitizado → "report".
        var baseName = !string.IsNullOrWhiteSpace(report.FileName)
            ? report.FileName
            : !string.IsNullOrWhiteSpace(report.Title)
                ? YamlReportLoader.SanitizeFileName(report.Title)
                : null;
        if (string.IsNullOrWhiteSpace(baseName)) baseName = "report";
        return $"{baseName}.{extension}";
    }

    [HttpPost]
    public async Task<IActionResult> Add([FromForm] AddRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        string newYaml;
        string newPath;
        try
        {
            (newYaml, newPath) = YamlReportRewriter.AddElement(
                request.Yaml ?? string.Empty,
                request.BandIndex,
                request.Kind ?? "text",
                request.X,
                request.Y,
                request.Width,
                request.Height);
        }
        catch (Exception ex)
        {
            return Json(new { error = $"{ex.GetType().Name}: {ex.Message}" });
        }

        var preview = BuildPreview(newYaml, request.Json ?? "{}");
        var previewHtml = await RenderPartialToString("_Preview", preview);
        return Json(new { yaml = newYaml, previewHtml, newPath });
    }

    // === Template persistence ===

    [HttpGet]
    public IActionResult ListTemplates()
    {
        try { return Json(_store.List()); }
        catch (Exception ex) { return Json(new { error = $"{ex.GetType().Name}: {ex.Message}" }); }
    }

    [HttpGet]
    public IActionResult LoadTemplate(string name)
    {
        try
        {
            var (yaml, json) = _store.Load(name ?? string.Empty);
            return Json(new { yaml, json });
        }
        catch (Exception ex) { return Json(new { error = $"{ex.GetType().Name}: {ex.Message}" }); }
    }

    [HttpPost]
    public IActionResult SaveTemplate([FromForm] SaveTemplateRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        try
        {
            _store.Save(request.Name ?? string.Empty, request.Yaml ?? string.Empty, request.Json ?? "{}");
            return Json(new { saved = true });
        }
        catch (Exception ex) { return Json(new { error = $"{ex.GetType().Name}: {ex.Message}" }); }
    }

    [HttpPost]
    public IActionResult DeleteTemplate([FromForm] DeleteTemplateRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        try
        {
            _store.Delete(request.Name ?? string.Empty);
            return Json(new { deleted = true });
        }
        catch (Exception ex) { return Json(new { error = $"{ex.GetType().Name}: {ex.Message}" }); }
    }

    // === Samples (builtin, read-only) ===

    [HttpGet]
    public IActionResult ListSamples()
    {
        try { return Json(_samples.List()); }
        catch (Exception ex) { return Json(new { error = $"{ex.GetType().Name}: {ex.Message}" }); }
    }

    [HttpGet]
    public IActionResult LoadSample(string name)
    {
        try
        {
            var (yaml, json) = _samples.Load(name ?? string.Empty);
            return Json(new { yaml, json });
        }
        catch (Exception ex) { return Json(new { error = $"{ex.GetType().Name}: {ex.Message}" }); }
    }

    // === Helpers ===

    private async Task<IActionResult> ApplyChange(string? json, Func<string> rewrite)
    {
        string newYaml;
        try { newYaml = rewrite(); }
        catch (Exception ex) { return Json(new { error = $"{ex.GetType().Name}: {ex.Message}" }); }

        var preview = BuildPreview(newYaml, json ?? "{}");
        var previewHtml = await RenderPartialToString("_Preview", preview);
        return Json(new { yaml = newYaml, previewHtml });
    }

    // === Helpers ===

    /// <summary>
    /// Motivo por el que un <c>data:image/svg+xml</c> no se dibujará (<c>SvgImages.Check</c>), o null si
    /// el origen no es un SVG incrustado o sí se puede dibujar.
    /// </summary>
    private static string? RejectedSvg(string? source)
    {
        const string prefix = "data:image/svg+xml;base64,";
        if (source is null || !source.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return null;
        byte[] svg;
        try { svg = Convert.FromBase64String(source[prefix.Length..]); }
        catch (FormatException) { return nameof(NetReporter.Images.Svg.SvgImageIssue.Malformed); }
        var check = NetReporter.Images.Svg.SvgImages.Check(svg);
        if (check.IsValid) return null;
        return check.Detail is null ? check.Issue.ToString() : $"{check.Issue}: {check.Detail}";
    }

    private PreviewViewModel BuildPreview(string? yaml, string? json)
    {
        try
        {
            var template = YamlReportLoader.Parse(yaml ?? string.Empty);
            var yamlModel = YamlReportLoader.ParseModel(yaml ?? string.Empty);
            var report = template.Bind(json ?? "{}");
            var layout = new LayoutEngine(SkiaTextMeasurer.Instance, ZXingBarcodeGenerator.Instance).Layout(report);
            var svgPages = _svg.Render(layout);

            // Mapa path → ElementYaml para enriquecer InteractiveElement con props actuales.
            var elementByPath = BuildElementIndex(yamlModel);

            var yamlBands = yamlModel.Bands ?? new List<BandYaml>();
            var bandKinds = yamlBands.Select(b => b.Kind ?? "Detail").ToArray();
            var bandElementCounts = yamlBands.Select(b => b.Elements?.Count ?? 0).ToArray();
            var bandDeclaredHeights = yamlBands.Select(b => b.Height).ToArray();

            var pages = new List<PreviewPage>(svgPages.Count);
            for (int i = 0; i < svgPages.Count; i++)
            {
                var interactive = ExtractInteractive(layout.Pages[i], elementByPath);
                var bands = ExtractBandRanges(layout.Pages[i], bandKinds,
                    bandElementCounts, bandDeclaredHeights, report.Page.Margins.Top);
                pages.Add(new PreviewPage(i + 1, svgPages[i], interactive, bands));
            }

            var styleNames = yamlModel.Styles?.Keys.ToArray() ?? Array.Empty<string>();

            return new PreviewViewModel
            {
                Pages = pages,
                StyleNames = styleNames,
                // Del RenderList, no de la definición: en papel continuo la altura la decide el layout.
                PageWidthPt = layout.Page.Size.Width,
                PageHeightPt = layout.Page.Size.Height,
                MarginLeftPt = report.Page.Margins.Left,
                MarginTopPt = report.Page.Margins.Top,
                MarginRightPt = report.Page.Margins.Right,
                MarginBottomPt = report.Page.Margins.Bottom,
                YamlLines = YamlSourceMap.Build(yaml ?? string.Empty)
            };
        }
        catch (Exception ex)
        {
            var at = YamlSourceMap.Locate(ex);
            return new PreviewViewModel
            {
                Error = $"{ex.GetType().Name}: {ex.Message}",
                ErrorSource = at?.Source,
                ErrorLine = at?.Line,
                ErrorColumn = at?.Column
            };
        }
    }

    private static Dictionary<string, ElementYaml> BuildElementIndex(ReportYaml model)
    {
        var dict = new Dictionary<string, ElementYaml>(StringComparer.Ordinal);
        var bands = model.Bands ?? new List<BandYaml>();
        for (int i = 0; i < bands.Count; i++)
        {
            var elements = bands[i].Elements ?? new List<ElementYaml>();
            for (int j = 0; j < elements.Count; j++)
                dict[$"bands.{i}.elements.{j}"] = elements[j];
        }
        return dict;
    }

    private static IReadOnlyList<BandRange> ExtractBandRanges(
        RenderPage page,
        IReadOnlyList<string> bandKinds,
        IReadOnlyList<int> bandElementCounts,
        IReadOnlyList<double> bandDeclaredHeights,
        double marginTop)
    {
        // Agrupa comandos por bandIndex extraído del SourcePath ("bands.N.elements.M").
        var byBand = new Dictionary<int, (double MinY, double MaxBottom)>();
        foreach (var cmd in page.Commands)
        {
            if (cmd.SourcePath is null) continue;
            var parts = cmd.SourcePath.Split('.');
            if (parts.Length < 2 || !int.TryParse(parts[1], out var idx)) continue;

            if (byBand.TryGetValue(idx, out var existing))
            {
                byBand[idx] = (
                    Math.Min(existing.MinY, cmd.Bounds.Y),
                    Math.Max(existing.MaxBottom, cmd.Bounds.Bottom));
            }
            else
            {
                byBand[idx] = (cmd.Bounds.Y, cmd.Bounds.Bottom);
            }
        }

        // Emite un rango por cada banda declarada en el YAML. Si no hay commands trazables
        // (banda vacía), genera un rango sintético de 32pt debajo del cursor acumulado.
        const double SyntheticHeight = 32;
        var result = new List<BandRange>(bandKinds.Count);
        var cursor = marginTop;

        for (int i = 0; i < bandKinds.Count; i++)
        {
            var elemCount = i < bandElementCounts.Count ? bandElementCounts[i] : 0;
            var declaredH = i < bandDeclaredHeights.Count ? bandDeclaredHeights[i] : 0;

            if (byBand.TryGetValue(i, out var range))
            {
                result.Add(new BandRange(i, bandKinds[i],
                    range.MinY, range.MaxBottom - range.MinY, elemCount, declaredH));
                cursor = range.MaxBottom;
            }
            else
            {
                result.Add(new BandRange(i, bandKinds[i],
                    cursor, SyntheticHeight, elemCount, declaredH));
                cursor += SyntheticHeight;
            }
        }

        return result;
    }

    private static IReadOnlyList<InteractiveElement> ExtractInteractive(
        RenderPage page,
        IReadOnlyDictionary<string, ElementYaml> elementByPath)
    {
        // Agrupa todos los commands por SourcePath y calcula el bounding box.
        // Para text/line/rectangle hay un solo command → bbox = el mismo rect.
        // Para tablas, múltiples commands (header + cells) → bbox = unión.
        var byPath = new Dictionary<string, (double MinX, double MinY, double MaxRight, double MaxBottom, RenderCommand First)>(
            StringComparer.Ordinal);

        foreach (var cmd in page.Commands)
        {
            if (cmd.SourcePath is null) continue;
            if (byPath.TryGetValue(cmd.SourcePath, out var agg))
            {
                byPath[cmd.SourcePath] = (
                    Math.Min(agg.MinX, cmd.Bounds.X),
                    Math.Min(agg.MinY, cmd.Bounds.Y),
                    Math.Max(agg.MaxRight, cmd.Bounds.Right),
                    Math.Max(agg.MaxBottom, cmd.Bounds.Bottom),
                    agg.First);
            }
            else
            {
                byPath[cmd.SourcePath] = (cmd.Bounds.X, cmd.Bounds.Y, cmd.Bounds.Right, cmd.Bounds.Bottom, cmd);
            }
        }

        var result = new List<InteractiveElement>(byPath.Count);
        foreach (var (path, agg) in byPath)
        {
            elementByPath.TryGetValue(path, out var source);

            // Preferimos Type del YAML si está disponible (detecta 'table'); fallback al command.
            var kind = source?.Type?.ToLowerInvariant() switch
            {
                "table"     => "table",
                "text"      => "text",
                "line"      => "line",
                "rectangle" => "rectangle",
                "image"     => "image",
                "barcode"   => "barcode",
                "chart"     => "chart",
                _ => agg.First switch
                {
                    DrawTextCommand      => "text",
                    DrawLineCommand      => "line",
                    DrawRectangleCommand => "rectangle",
                    _ => "unknown"
                }
            };

            var columns = source?.Columns?.Select(c => new TableColumnView(
                Header: c.Header ?? "",
                Binding: c.Binding ?? "",
                Width: c.Width,
                Format: c.Format,
                Align: c.Align ?? "left")).ToArray();

            result.Add(new InteractiveElement(
                path, kind,
                agg.MinX, agg.MinY,
                agg.MaxRight - agg.MinX, agg.MaxBottom - agg.MinY,
                Style: source?.Style,
                Content: source?.Content,
                Color: source?.Color,
                Thickness: source?.Thickness,
                Fill: source?.Fill,
                Rows: source?.Rows,
                HeaderMode: source?.HeaderMode,
                HeaderHeight: source?.HeaderHeight,
                RowHeight: source?.RowHeight,
                HeaderStyle: source?.HeaderStyle,
                RowStyle: source?.RowStyle,
                AlternateRowStyle: source?.AlternateRowStyle,
                MinRowsBeforeBreak: source?.MinRowsBeforeBreak,
                ColumnCount: source?.Columns?.Count,
                Columns: columns,
                Visible: source?.Visible,
                CornerRadius: source?.CornerRadius,
                // Los data URI pueden pesar cientos de KB: el overlay solo necesita saber si es uno.
                Source: source?.Source is { } src && src.StartsWith("data:", StringComparison.OrdinalIgnoreCase)
                    ? "data:" : source?.Source,
                Fit: source?.Fit,
                Value: source?.Value,
                BarcodeFormat: kind == "barcode" ? source?.Format : null,
                BarcodeForeground: source?.BarcodeForeground,
                BarcodeBackground: source?.BarcodeBackground,
                ChartType: source?.ChartType,
                Category: source?.Category,
                Title: source?.Title,
                Legend: source?.Legend,
                ShowValues: source?.ShowValues,
                ShowPercent: source?.ShowPercent,
                Stacked: source?.Stacked,
                ValueFormat: source?.ValueFormat,
                Series: source?.Series?.Select(se => new ChartSeriesView(se.Name ?? "", se.Value ?? "", se.Color ?? "")).ToArray(),
                BarRadius: source?.BarRadius,
                ColorScheme: source?.ColorScheme,
                HasBorder: source?.BorderLine is not null,
                BoundsX: source?.Bounds?.X,
                BoundsY: source?.Bounds?.Y,
                BoundsWidth: source?.Bounds?.Width,
                BoundsHeight: source?.Bounds?.Height));
        }

        return result;
    }

    private async Task<string> RenderPartialToString(string viewName, object model)
    {
        ViewData.Model = model;
        await using var writer = new StringWriter();

        var engine = HttpContext.RequestServices
            .GetRequiredService<Microsoft.AspNetCore.Mvc.ViewEngines.ICompositeViewEngine>();
        var viewResult = engine.FindView(ControllerContext, viewName, isMainPage: false);
        if (!viewResult.Success)
            throw new InvalidOperationException($"View '{viewName}' no encontrada.");

        var viewContext = new Microsoft.AspNetCore.Mvc.Rendering.ViewContext(
            ControllerContext, viewResult.View, ViewData, TempData, writer,
            new Microsoft.AspNetCore.Mvc.ViewFeatures.HtmlHelperOptions());

        await viewResult.View.RenderAsync(viewContext);
        return writer.ToString();
    }
}

internal static class DefaultContent
{
    public const string Yaml = """
        name: ClientesReport
        title: Reporte de clientes

        page:
          size: Letter
          orientation: Portrait
          margins:
            horizontal: 1.5cm
            vertical: 1.8cm

        culture: es-HN

        styles:
          Default:
            fontFamily: Helvetica
            fontSize: 10
            foreground: "#0F172A"
          Title:
            basedOn: Default
            fontSize: 18
            bold: true
          Caption:
            basedOn: Default
            fontSize: 8
            foreground: "#64748B"
          CaptionCenter:
            basedOn: Caption
            align: center
          TableHeader:
            basedOn: Default
            bold: true
            background: "#F1F5F9"
            padding: { horizontal: 4, vertical: 3 }
            border:
              bottom: { thickness: 0.5, color: "#CBD5E1" }
          TableRow:
            basedOn: Default
            padding: { horizontal: 4, vertical: 3 }
          TableRowAlt:
            basedOn: TableRow
            background: "#F8FAFC"

        bands:
          - kind: ReportHeader
            height: 70
            elements:
              - type: text
                bounds: { x: 0, y: 0, width: 527, height: 24 }
                content: "{{ $.titulo }}"
                style: Title
              - type: text
                bounds: { x: 0, y: 30, width: 527, height: 12 }
                content: "Generado: {{ $.generadoEn }}"
                style: Caption
              - type: line
                bounds: { x: 0, y: 50, width: 527, height: 0 }
                color: "#CBD5E1"
                thickness: 0.5

          - kind: Detail
            height: 0
            elements:
              - type: table
                bounds: { x: 0, y: 0, width: 527, height: 0 }
                rows: "$.clientes"
                headerStyle: TableHeader
                rowStyle: TableRow
                alternateRowStyle: TableRowAlt
                headerMode: RepeatOnPageBreak
                headerHeight: 22
                rowHeight: 18
                columns:
                  - header: Código
                    binding: "$.codigo"
                    width: 70
                  - header: Nombre
                    binding: "$.nombre"
                    width: 200
                  - header: Email
                    binding: "$.email"
                    width: 180
                  - header: Crédito
                    binding: "$.credito"
                    width: 77
                    format: "N2"
                    align: right

          - kind: PageFooter
            height: 24
            elements:
              - type: line
                bounds: { x: 0, y: 0, width: 527, height: 0 }
                color: "#CBD5E1"
                thickness: 0.5
              - type: text
                bounds: { x: 0, y: 8, width: 527, height: 10 }
                content: "Página {{ pageNumber }} de {{ totalPages }}"
                style: CaptionCenter
        """;

    public const string Json = """
        {
          "titulo": "Reporte de clientes activos",
          "generadoEn": "2026-04-22 15:30",
          "clientes": [
            { "codigo": "C001", "nombre": "Distribuidora Ejemplo S. de R.L.", "email": "ventas@ejemplo.hn",       "credito":  50000.00 },
            { "codigo": "C002", "nombre": "Comercial Palmira",                  "email": "contacto@palmira.hn",     "credito":  125000.50 },
            { "codigo": "C003", "nombre": "Ferretería Central",                 "email": "admin@ferrecentral.hn",   "credito":  18500.00 },
            { "codigo": "C004", "nombre": "Tecnología Moderna S.A.",            "email": "info@tecmoderna.hn",      "credito":  275000.75 },
            { "codigo": "C005", "nombre": "Suministros Industriales",           "email": "ventas@sumind.hn",        "credito":  89200.00 }
          ]
        }
        """;
}
