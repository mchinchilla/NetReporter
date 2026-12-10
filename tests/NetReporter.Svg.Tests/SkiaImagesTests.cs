using System.Text.RegularExpressions;
using NetReporter.Core.Primitives;
using NetReporter.Core.RenderList;
using SkiaSharp;
using RlRenderList = NetReporter.Core.RenderList.RenderList;

namespace NetReporter.Svg.Tests;

/// <summary>
/// Punto de extensión para los formatos que Skia no decodifica (SVG…): un
/// <see cref="ISkiaImageDecoder"/> registrado en <see cref="SkiaImages"/> entrega una trama, que el
/// PDF, la página SVG y el conversor a PNG usan como cualquier otra imagen. El registro es global
/// al proceso, así que estos tests van en la colección sin paralelismo.
/// </summary>
[Collection(nameof(RegisteredFontsCollection))]
public sealed class SkiaImagesTests : IDisposable
{
    private static readonly SKColor Teal = new(0, 128, 128);

    public void Dispose() => SkiaImages.ResetDecoders();

    /// <summary>Decodifica solo los bytes que empiezan por "FAKE": una trama lisa de 40×20.</summary>
    private sealed class FakeDecoder : ISkiaImageDecoder
    {
        public List<(int MaxWidth, int MaxHeight)> Calls { get; } = [];

        public SKImage? Decode(byte[] data, string? mimeType, int maxWidth, int maxHeight)
        {
            if (!data.AsSpan().StartsWith("FAKE"u8)) return null;
            Calls.Add((maxWidth, maxHeight));
            if (data.AsSpan().StartsWith("FAKE-THROW"u8)) throw new InvalidOperationException("decodificador roto");
            using var bitmap = new SKBitmap(40, 20, SKColorType.Rgba8888, SKAlphaType.Premul);
            bitmap.Erase(Teal);
            return SKImage.FromBitmap(bitmap);
        }
    }

    private static byte[] Fake(string suffix = "") => System.Text.Encoding.ASCII.GetBytes("FAKE" + suffix);

    private static FakeDecoder Register()
    {
        var decoder = new FakeDecoder();
        SkiaImages.RegisterDecoder(decoder);
        return decoder;
    }

    private static string RenderSvg(params RenderCommand[] commands) =>
        new SvgRenderer().Render(new RlRenderList(PageSetup.Letter, [new RenderPage(1, commands)]))[0];

    private static byte[] Png(int width, int height)
    {
        using var bitmap = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque);
        bitmap.Erase(SKColors.CornflowerBlue);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    /// <summary>ICO con un PNG dentro: Skia lo lee, ClosedXML no.</summary>
    private static byte[] Ico()
    {
        var png = Png(16, 16);
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write((short)0); w.Write((short)1); w.Write((short)1);        // ICONDIR: reservado, tipo icono, 1 imagen
        w.Write((byte)16); w.Write((byte)16); w.Write((byte)0); w.Write((byte)0);
        w.Write((short)1); w.Write((short)32);                          // planos, bits por píxel
        w.Write(png.Length); w.Write(22);                               // tamaño y desplazamiento
        w.Write(png);
        return ms.ToArray();
    }

    // === SkiaPaintCache ===

    [Fact]
    public void PaintCache_ImageSkiaCannotRead_ComesFromTheDecoder_OncePerByteArray()
    {
        var decoder = Register();
        var data = Fake();
        using var cache = new SkiaPaintCache();

        var first = cache.Image(data, "image/x-fake", 144, 72);
        var second = cache.Image(data, "image/x-fake", 144, 72);

        Assert.NotNull(first);
        Assert.Same(first, second);
        Assert.Equal((40, 20), (first.Width, first.Height));
        // Un logo en el PageHeader se lee una vez por documento, a 300 dpi de su caja (144×72 pt).
        Assert.Equal((600, 300), Assert.Single(decoder.Calls));
    }

    [Fact]
    public void PaintCache_DecoderBox_IsCappedAt2048PixelsOnTheLongSide()
    {
        var decoder = Register();
        using var cache = new SkiaPaintCache();

        cache.Image(Fake(), "image/x-fake", 1000, 500);

        Assert.Equal((2048, 1024), Assert.Single(decoder.Calls));
    }

    [Fact]
    public void PaintCache_ImageSkiaReads_NeverReachesTheDecoder()
    {
        var decoder = Register();
        using var cache = new SkiaPaintCache();

        Assert.NotNull(cache.Image(Png(8, 8), "image/png", 100, 100));
        Assert.Empty(decoder.Calls);
    }

    [Theory]
    [InlineData("-THROW")]   // el decodificador lanza
    [InlineData(null)]       // nadie reconoce los bytes
    public void PaintCache_ImageNobodyCanRead_IsNull(string? suffix)
    {
        Register();
        var data = suffix is null ? "no es una imagen"u8.ToArray() : Fake(suffix);
        using var cache = new SkiaPaintCache();

        Assert.Null(cache.Image(data, "image/x-fake", 100, 100));
    }

    [Theory]
    [InlineData("")]         // el decodificador la lee
    [InlineData("-THROW")]   // el decodificador la rechaza: tampoco se reintenta
    public void PaintCache_SameImageAgain_NeverAsksTheDecoderTwice(string suffix)
    {
        // Un logo que no se puede leer está en el PageHeader de todas las páginas: un intento por documento.
        var decoder = Register();
        var data = Fake(suffix);
        using var cache = new SkiaPaintCache();

        for (var page = 0; page < 3; page++) cache.Image(data, "image/x-fake", 144, 72);

        Assert.Single(decoder.Calls);
    }

    [Theory]
    [InlineData("")]
    [InlineData("-THROW")]
    public void SvgPages_SameImageOnEveryPage_AskTheDecoderOncePerDocument(string suffix)
    {
        var decoder = Register();
        var data = Fake(suffix);
        RenderPage Page(int number) => new(number, [new DrawImageCommand(new Rect(0, 0, 100, 100), data, "image/x-fake")]);

        var pages = new SvgRenderer().Render(new RlRenderList(PageSetup.Letter, [Page(1), Page(2), Page(3)]));

        Assert.Equal(3, pages.Count);
        Assert.Single(decoder.Calls);
    }

    [Theory]
    [InlineData("")]
    [InlineData("-THROW")]
    public void SvgContext_EncodedImageAgain_NeverAsksTheDecoderTwice(string suffix)
    {
        // El visor pide la imagen por URL, quizá varias veces: no vuelve a decodificar.
        var decoder = Register();
        var data = Fake(suffix);
        using var ctx = new SvgWriterContext(null);

        var first = ctx.EncodedImage(data, "image/x-fake", 144, 72);
        var second = ctx.EncodedImage(data, "image/x-fake", 144, 72);

        Assert.Equal(suffix.Length == 0, first is not null);
        Assert.Equal(first?.Content, second?.Content);
        Assert.Single(decoder.Calls);
    }

    // === Pintor (PDF, ESC/POS) ===

    [Fact]
    public void Painter_DrawsADecoderImage_InTheImageTargetRectangle()
    {
        Register();
        var page = new RenderPage(1, [new DrawImageCommand(new Rect(10, 10, 100, 100), Fake(), "image/x-fake")]);
        using var bitmap = new SKBitmap(120, 120, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);
        using var cache = new SkiaPaintCache();

        SkiaPagePainter.Draw(canvas, page, cache);

        // 2:1 en una caja cuadrada con Contain: ancho completo, alto 50, centrada (y de 35 a 85).
        Assert.Equal(Teal, bitmap.GetPixel(60, 60));
        Assert.Equal(SKColors.White, bitmap.GetPixel(60, 20));
        Assert.Equal(SKColors.White, bitmap.GetPixel(60, 100));
    }

    // === Página SVG ===

    [Fact]
    public void SvgPage_DecoderImage_IsEmbeddedAsPng_InTheImageTargetRectangle()
    {
        Register();
        var cmd = new DrawImageCommand(new Rect(0, 0, 100, 100), Fake(), "image/x-fake");

        var svg = RenderSvg(cmd);

        // El mismo rectángulo que usa el pintor del PDF con la trama del decodificador (40×20).
        var target = PageGeometry.ImageTarget(cmd, 40, 20);
        Assert.Equal((0f, 25f, 100f, 50f), (target.Left, target.Top, target.Width, target.Height));
        var m = Regex.Match(svg, "<image x=\"0\" y=\"25\" width=\"100\" height=\"50\" preserveAspectRatio=\"none\" href=\"data:image/png;base64,([^\"]+)\"/>");
        Assert.True(m.Success, svg);
        using var embedded = SKBitmap.Decode(Convert.FromBase64String(m.Groups[1].Value));
        Assert.Equal((40, 20), (embedded.Width, embedded.Height));
        Assert.Equal(Teal, embedded.GetPixel(20, 10));
        // Los bytes originales (que el navegador no sabría leer) no salen en la página.
        Assert.DoesNotContain("x-fake", svg);
    }

    [Fact]
    public void SvgPage_DecoderImageWithAnHrefResolver_IsReferencedAsPng()
    {
        Register();
        var data = Fake();
        using var ctx = new SvgWriterContext((bytes, mime) => ReferenceEquals(bytes, data) ? $"/img/{mime}" : null);
        var page = new RenderPage(1, [new DrawImageCommand(new Rect(0, 0, 10, 10), data, "image/x-fake")]);

        var svg = SvgRenderer.RenderPage(page, 612, 792, ctx);

        Assert.Contains("href=\"/img/image/png\"", svg);
        Assert.DoesNotContain("data:", svg);
    }

    [Fact]
    public void SvgPage_DecoderThatThrows_SkipsTheImage()
    {
        Register();

        var svg = RenderSvg(new DrawImageCommand(new Rect(0, 0, 100, 100), Fake("-THROW"), "image/x-fake"));

        Assert.DoesNotContain("<image", svg);
    }

    [Fact]
    public void SvgContext_EncodedImage_GivesTheOriginalBytesOrThePngOfTheDecoder()
    {
        Register();
        var png = Png(8, 8);
        using var ctx = new SvgWriterContext();

        var raster = ctx.EncodedImage(png, "image/jpeg", 10, 10);
        var converted = ctx.EncodedImage(Fake(), "image/svg+xml", 10, 10);

        Assert.Same(png, raster!.Value.Content);
        Assert.Equal("image/png", raster.Value.Mime);
        Assert.Equal("image/png", converted!.Value.Mime);
        using var decoded = SKBitmap.Decode(converted.Value.Content);
        Assert.Equal(Teal, decoded.GetPixel(1, 1));
        Assert.Null(ctx.EncodedImage("no es una imagen"u8.ToArray(), "image/svg+xml", 10, 10));
    }

    // === Conversor a PNG (XLSX) ===

    [Fact]
    public void Converter_FormatSkiaReads_BecomesPng()
    {
        // ICO: ClosedXML no lo lee y Skia sí.
        var png = SkiaImages.Converter.ToPng(Ico(), "image/x-icon", 100, 100);

        Assert.NotNull(png);
        Assert.Equal("image/png", ImageMime.Sniff(png));
        using var decoded = SKBitmap.Decode(png);
        Assert.Equal((16, 16), (decoded.Width, decoded.Height));
    }

    [Fact]
    public void Converter_DecoderFormat_IsRasterizedInsideTheRequestedBox()
    {
        var decoder = Register();

        var png = SkiaImages.Converter.ToPng(Fake(), "image/x-fake", 600, 300);

        Assert.NotNull(png);
        Assert.Equal((600, 300), Assert.Single(decoder.Calls));
        using var decoded = SKBitmap.Decode(png);
        Assert.Equal(Teal, decoded.GetPixel(20, 10));
    }

    [Theory]
    [InlineData("-THROW")]
    [InlineData(null)]
    public void Converter_ImageNobodyCanRead_IsNull(string? suffix)
    {
        Register();
        var data = suffix is null ? "no es una imagen"u8.ToArray() : Fake(suffix);

        Assert.Null(SkiaImages.Converter.ToPng(data, "image/x-fake", 100, 100));
    }

    // === Registro ===

    [Fact]
    public void RegisterDecoder_SameInstanceTwice_IsAskedOnce()
    {
        var decoder = new FakeDecoder();
        SkiaImages.RegisterDecoder(decoder);
        SkiaImages.RegisterDecoder(decoder);
        using var cache = new SkiaPaintCache();

        cache.Image("FAKE-pero-otro"u8.ToArray(), null, 10, 10);

        Assert.Single(decoder.Calls);
    }

    // === MIME ===

    [Theory]
    [InlineData("image/svg+xml")]
    [InlineData("text/xml")]
    [InlineData("IMAGE/SVG+XML")]
    public void ImageMime_NeverTrustsAnSvgOrXmlHint(string hint)
    {
        // Lo que se sirve o incrusta desde aquí es siempre una trama: aunque el elemento declare SVG,
        // la respuesta no debe llevar un tipo que el navegador ejecute como documento.
        var mime = ImageMime.Resolve("bytes que no se reconocen"u8, hint);

        Assert.DoesNotContain("svg", mime, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("xml", mime, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ImageMime_KeepsARasterHintItDoesNotRecognizeByContent()
    {
        Assert.Equal("image/x-icon", ImageMime.Resolve(Ico(), "image/x-icon"));
    }
}
