using System.Text;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using NetReporter.Core.Bands;
using NetReporter.Core.Definition;
using NetReporter.Core.Elements;
using NetReporter.Core.Primitives;
using NetReporter.Core.RenderList;
using NetReporter.Core.Styles;
using NetReporter.EscPos;
using NetReporter.EscPos.Tests;
using NetReporter.Html;
using NetReporter.Pdf;
using NetReporter.Svg;
using NetReporter.Xlsx;
using SkiaSharp;
using RlRenderList = NetReporter.Core.RenderList.RenderList;

namespace NetReporter.Images.Svg.Tests;

/// <summary>
/// Un <c>image</c> con SVG se ve en todas las salidas. El SVG se rasteriza una vez por documento y
/// esa trama es la que usan el PDF, la página SVG, ESC/POS y el XLSX; el HTML sigue entregando el
/// SVG al navegador.
/// </summary>
[Collection(nameof(SvgCollection))]
public sealed class SvgImageOutputsTests
{
    private static DrawImageCommand Image(byte[] svg, Rect? bounds = null, ImageFit fit = ImageFit.Contain) =>
        new(bounds ?? new Rect(36, 36, 144, 72), svg, "image/svg+xml", fit);

    private static RlRenderList List(params RenderCommand[] commands) =>
        new(PageSetup.Letter, [new RenderPage(1, commands)]);

    private static string Raw(byte[] pdf) => Encoding.Latin1.GetString(pdf);

    private static void AssertColor(SKColor actual, int r, int g, int b, int tolerance = 6)
    {
        Assert.True(actual.Alpha > 200 && Math.Abs(actual.Red - r) <= tolerance && Math.Abs(actual.Green - g) <= tolerance && Math.Abs(actual.Blue - b) <= tolerance,
            $"Esperado #{r:x2}{g:x2}{b:x2}, obtenido {actual}");
    }

    // === La trama ===

    [Fact]
    public void Decoder_DrawsWhatALogoUsuallyHas_AtThreeHundredDpiOfItsBox()
    {
        using var cache = new SkiaPaintCache();

        // Caja de 144×72 pt → 600×300 px.
        var image = cache.Image(Samples.Logo(), "image/svg+xml", 144, 72);

        Assert.NotNull(image);
        Assert.Equal((600, 300), (image.Width, image.Height));
        using var bitmap = SKBitmap.FromImage(image);
        AssertColor(bitmap.GetPixel(75, 75), 0x00, 0x57, 0xb8);        // clase .st0 de <style>
        AssertColor(bitmap.GetPixel(156, 75), 0x00, 0xa6, 0x51, 24);    // degradado, extremo izquierdo
        AssertColor(bitmap.GetPixel(294, 75), 0xff, 0xd2, 0x00, 24);    // degradado, extremo derecho
        AssertColor(bitmap.GetPixel(150, 225), 0xff, 0x66, 0x00);       // trazo de la clase .st1
        AssertColor(bitmap.GetPixel(450, 75), 0xcc, 0x00, 0x00);        // dentro del clipPath
        Assert.Equal(0, bitmap.GetPixel(315, 9).Alpha);                 // fuera del clipPath: transparente
        AssertColor(bitmap.GetPixel(390, 210), 0x80, 0x00, 0x80);       // <use>
    }

    [Fact]
    public void Decoder_KeepsTheAspectRatioOfTheSvg_InsideTheBox()
    {
        using var cache = new SkiaPaintCache();

        // 2:1 en una caja cuadrada de 72 pt (300 px): 300×150.
        var image = cache.Image(Samples.Logo(), "image/svg+xml", 72, 72);

        Assert.Equal((300, 150), (image!.Width, image.Height));
    }

    [Fact]
    public void Decoder_SvgWithText_UsesTheFontsRegisteredInSkiaFonts()
    {
        // En un host sin fuentes del sistema (nativo NoDependencies) el <text> salía vacío y sin error.
        var svg = Samples.Bytes("""
            <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 200 60" width="200" height="60"><text x="10" y="40" font-family="Lato" font-size="32" fill="#000">Hola Ñ</text></svg>
            """);
        using var cache = new SkiaPaintCache();

        var image = cache.Image(svg, "image/svg+xml", 144, 43.2);

        using var bitmap = SKBitmap.FromImage(image!);
        var ink = 0;
        for (var y = 0; y < bitmap.Height; y++)
            for (var x = 0; x < bitmap.Width; x++)
                if (bitmap.GetPixel(x, y).Alpha > 32) ink++;
        Assert.True(ink > 1000, $"Píxeles con tinta: {ink}");
        // La tipografía es la de SkiaFonts, compartida por todo el proceso: el lector no la libera.
        var lato = SkiaFonts.Resolve("Lato", FontWeight.Normal, FontStyleKind.Normal);
        Assert.Equal("Lato", lato.FamilyName);
        Assert.True(lato.GlyphCount > 0);
    }

    [Fact]
    public void Decoder_ManyDocumentsAtOnce_AllGetTheirImage()
    {
        var results = new bool[64];

        Parallel.For(0, results.Length, i =>
        {
            using var cache = new SkiaPaintCache();
            results[i] = cache.Image(Samples.Logo(), "image/svg+xml", 144, 72) is { Width: 600, Height: 300 };
        });

        Assert.All(results, Assert.True);
    }

    [Fact]
    public void Decoder_TextInManyDocumentsAtOnce_DrawsTheSameInAll()
    {
        // El <text> pasa por la tipografía compartida de SkiaFonts y por el motor de texto del lector:
        // una carrera ahí dejaría un logo sin letras en un documento y bien en el siguiente.
        var svg = Samples.Bytes("""
            <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 200 60" width="200" height="60"><style>.t{fill:#036}</style><linearGradient id="g"><stop offset="0" stop-color="#0a5"/><stop offset="1" stop-color="#fd0"/></linearGradient><rect width="200" height="8" fill="url(#g)"/><text class="t" x="10" y="45" font-family="Lato" font-size="32" font-weight="bold">Hola Ñ 123</text></svg>
            """);
        var ink = new int[48];

        Parallel.For(0, ink.Length, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i =>
        {
            using var cache = new SkiaPaintCache();
            using var bitmap = SKBitmap.FromImage(cache.Image((byte[])svg.Clone(), "image/svg+xml", 144, 43.2)!);
            var count = 0;
            for (var y = bitmap.Height / 4; y < bitmap.Height; y++)
                for (var x = 0; x < bitmap.Width; x++)
                    if (bitmap.GetPixel(x, y).Alpha > 32) count++;
            ink[i] = count;
        });

        Assert.True(ink[0] > 1000, $"Píxeles con tinta: {ink[0]}");
        Assert.All(ink, count => Assert.Equal(ink[0], count));
    }

    // === PDF ===

    [Fact]
    public void Pdf_SvgImage_IsDrawn()
    {
        // Antes: SKImage.FromEncodedData devolvía null y la página salía sin el logo.
        var pdf = Raw(new PdfRenderer().Render(List(Image(Samples.Logo()))));

        Assert.Contains("/Subtype /Image", pdf);
    }

    [Fact]
    public void Pdf_SameSvgOnEveryPage_IsEmbeddedOnce()
    {
        var logo = Samples.Logo();
        var onePage = Raw(new PdfRenderer().Render(List(Image(logo))));
        var threePages = Raw(new PdfRenderer().Render(new RlRenderList(PageSetup.Letter, new RenderPage[]
        {
            new(1, [Image(logo)]), new(2, [Image(logo)]), new(3, [Image(logo)])
        })));

        Assert.Equal(3, Regex.Matches(threePages, @"/Type /Page\b").Count);
        var images = Regex.Matches(onePage, "/Subtype /Image").Count;
        Assert.True(images > 0);
        // La trama (y su máscara de transparencia) aparece las mismas veces con una página que con tres.
        Assert.Equal(images, Regex.Matches(threePages, "/Subtype /Image").Count);
    }

    // === Página SVG (visor, Designer) ===

    [Fact]
    public void SvgPage_SvgImage_IsAPngInTheImageTargetRectangle()
    {
        // Caja de 96 pt: 400 px a 300 ppp, y la trama 2:1 sale de 400×200 exactos.
        var cmd = Image(Samples.Logo(), new Rect(0, 0, 96, 96));

        var page = new SvgRenderer().Render(List(cmd))[0];

        // El rectángulo de PageGeometry.ImageTarget con la trama 2:1 (SkiaImagesTests lo compara con el
        // del pintor del PDF): ancho completo, centrada en vertical.
        var m = Regex.Match(page, "<image x=\"0\" y=\"24\" width=\"96\" height=\"48\" preserveAspectRatio=\"none\" href=\"data:image/png;base64,([^\"]+)\"/>");
        Assert.True(m.Success, page[..Math.Min(600, page.Length)]);
        using var embedded = SKBitmap.Decode(Convert.FromBase64String(m.Groups[1].Value));
        Assert.Equal((400, 200), (embedded.Width, embedded.Height));
        AssertColor(embedded.GetPixel(embedded.Width / 8, embedded.Height / 4), 0x00, 0x57, 0xb8);
        // El SVG de quien lo subió nunca sale en la página: solo su trama.
        Assert.DoesNotContain("image/svg+xml", page);
        Assert.DoesNotContain("linearGradient", page);
    }

    // === ESC/POS ===

    [Fact]
    public void EscPos_SvgImage_AppearsInTheRaster()
    {
        var page = PageSetup.Roll80 with { Size = new Size(PageSetup.Roll80.Size.Width, 100) };
        var left = page.Margins.Left;
        // Caja de 72×36 pt a 10 pt del borde superior: a 203 dpi, unos 203×101 puntos negros.
        var list = new RlRenderList(page, [new RenderPage(1, [Image(Samples.BlackBox(), new Rect(left, 10, 72, 36))])]);

        var decoded = EscPosDecoder.Decode(new EscPosRenderer().Render(list));

        const double dotsPerPoint = 203.2 / 72.0;
        var right = (int)(72 * dotsPerPoint);
        var top = (int)Math.Ceiling(10 * dotsPerPoint);
        var bottom = (int)(46 * dotsPerPoint);
        Assert.True(decoded.IsBlack(right / 2, (top + bottom) / 2));
        Assert.True(decoded.CountBlack(2, top + 2, right - 2, bottom - 2) > (right - 4) * (bottom - top - 4) * 0.98);
        Assert.Equal(0, decoded.CountBlack(right + 8, 0, decoded.Width, decoded.Height));
    }

    // === XLSX ===

    private static ReportDefinition ReportWithImage(byte[] svg, ImageFit fit) => new()
    {
        Name = "Test",
        Page = PageSetup.Letter,
        Styles = new StyleSheetBuilder().Add("Default", s => s.FontFamily("Lato").FontSize(10)).Build(),
        Bands =
        [
            new ReportHeaderBand
            {
                Height = 120,
                Elements = [new ImageElement { Bounds = new Rect(0, 0, 100, 100), Data = svg, MimeType = "image/svg+xml", Fit = fit }]
            }
        ]
    };

    [Fact]
    public void Xlsx_SvgImage_IsEmbeddedAsAPicture()
    {
        // Antes: ws.AddPicture lanzaba y se perdía el libro entero.
        var bytes = new XlsxRenderer().Render(ReportWithImage(Samples.Logo(), ImageFit.Contain),
            new XlsxRenderOptions { ImageConverter = SkiaImages.Converter });

        using var workbook = new XLWorkbook(new MemoryStream(bytes));
        var picture = Assert.Single(workbook.Worksheet(1).Pictures);
        Assert.Equal(ClosedXML.Excel.Drawings.XLPictureFormat.Png, picture.Format);
        // 2:1 en una caja de 100×100 pt (133 px): 133×67.
        Assert.Equal((133, 67), (picture.Width, picture.Height));
    }

    [Fact]
    public void Xlsx_SvgImage_WithoutAConverter_IsSkippedAndTheWorkbookIsComplete()
    {
        var bytes = new XlsxRenderer().Render(ReportWithImage(Samples.Logo(), ImageFit.Contain));

        using var workbook = new XLWorkbook(new MemoryStream(bytes));
        Assert.Empty(workbook.Worksheet(1).Pictures);
    }

    // === HTML ===

    [Fact]
    public void Html_SvgImage_StillGoesToTheBrowserAsSvg()
    {
        // HtmlRenderer no tiene Skia: el navegador dibuja el SVG dentro de <img>, donde no ejecuta
        // script ni carga recursos externos. Esto no cambia.
        var logo = Samples.Logo();

        var html = new HtmlRenderer().Render(List(Image(logo)));

        Assert.Contains("src=\"data:image/svg+xml;base64," + Convert.ToBase64String(logo) + "\"", html);
    }
}
