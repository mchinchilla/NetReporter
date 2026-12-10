using System.Net;
using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Logging;
using NetReporter.Core.Definition;
using NetReporter.Templates;
using NetReporter.Viewer;
using SkiaSharp;

namespace NetReporter.Images.Svg.Tests;

/// <summary>
/// El visor con un logo SVG: la página lo referencia por URL y el endpoint de imágenes entrega la
/// trama PNG. El SVG de quien lo subió nunca se sirve desde el origen de la aplicación.
/// </summary>
[Collection(nameof(SvgCollection))]
public sealed class SvgImageViewerTests : IAsyncLifetime
{
    // Con script y con una referencia interna legítima: el script hace que se rechace entero.
    private static ReportDefinition Report(byte[] svg) => YamlReportLoader.Parse($$"""
        name: ConLogoSvg
        page: { size: Letter }
        styles:
          Default: { fontFamily: Lato, fontSize: 10 }
        bands:
          - kind: PageHeader
            height: 60
            elements:
              - type: image
                bounds: { x: 0, y: 0, width: 120, height: 60 }
                source: "data:image/svg+xml;base64,{{Convert.ToBase64String(svg)}}"
          - kind: Detail
            height: 20
            elements:
              - type: text
                bounds: { x: 0, y: 0, width: 200, height: 12 }
                content: "hola"
        """).Bind("{}");

    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        _app = builder.Build();
        _app.MapNetReporterViewer("/logo", (_, _) => ValueTask.FromResult<ReportDefinition?>(Report(Samples.Logo())));
        _app.MapNetReporterViewer("/hostile", (_, _) => ValueTask.FromResult<ReportDefinition?>(
            Report(Samples.Wrap("<script>alert(document.cookie)</script><rect width=\"100\" height=\"100\"/>"))));
        await _app.StartAsync();
        _client = _app.GetTestClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    private async Task<JsonElement> Open(string url)
    {
        var text = await _client.GetStringAsync(url);
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    [Fact]
    public async Task Page_ReferencesTheLogo_AndTheImageEndpointServesItsPng()
    {
        var doc = await Open("/logo/x/open");
        var pageUrl = doc.GetProperty("pageUrl").GetString()!;
        var imagesUrl = pageUrl.Replace("/pages/", "/images/");

        var page = await _client.GetStringAsync(pageUrl + "1");
        using var image = await _client.GetAsync(imagesUrl + "0");

        // 2:1 en una caja de 120×60: la ocupa entera (el margen por defecto de la plantilla son 20 mm).
        Assert.Contains($"<image x=\"56.693\" y=\"56.693\" width=\"120\" height=\"60\" preserveAspectRatio=\"none\" href=\"{imagesUrl}0\"/>", page);
        Assert.Equal(HttpStatusCode.OK, image.StatusCode);
        Assert.Equal("image/png", image.Content.Headers.ContentType!.MediaType);
        Assert.Contains("nosniff", image.Headers.GetValues("X-Content-Type-Options"));
        using var bitmap = SKBitmap.Decode(await image.Content.ReadAsByteArrayAsync());
        // 120×60 pt a 300 dpi.
        Assert.Equal((500, 250), (bitmap.Width, bitmap.Height));
        Assert.Equal(new SKColor(0x00, 0x57, 0xb8), bitmap.GetPixel(60, 60));
    }

    [Fact]
    public async Task HostileSvg_IsNeitherReferencedNorServed()
    {
        var doc = await Open("/hostile/x/open");
        var pageUrl = doc.GetProperty("pageUrl").GetString()!;

        var page = await _client.GetStringAsync(pageUrl + "1");
        using var image = await _client.GetAsync(pageUrl.Replace("/pages/", "/images/") + "0");

        Assert.DoesNotContain("<image", page);
        Assert.DoesNotContain("script", page);
        Assert.Equal(HttpStatusCode.NotFound, image.StatusCode);
    }

    [Fact]
    public async Task XlsxExport_EmbedsTheLogo_WithoutTheHostConfiguringAnything()
    {
        var doc = await Open("/logo/x/open");

        var bytes = await _client.GetByteArrayAsync(doc.GetProperty("exports").GetProperty("xlsx").GetString());

        using var workbook = new XLWorkbook(new MemoryStream(bytes));
        Assert.Single(workbook.Worksheet(1).Pictures);
    }

    [Fact]
    public async Task PdfExport_DrawsTheLogo()
    {
        var doc = await Open("/logo/x/open");

        var bytes = await _client.GetByteArrayAsync(doc.GetProperty("exports").GetProperty("pdf").GetString());

        Assert.Contains("/Subtype /Image", System.Text.Encoding.Latin1.GetString(bytes));
    }
}
