using System.Buffers.Binary;
using System.Text;
using System.Text.RegularExpressions;
using NetReporter.Core.Primitives;
using NetReporter.Core.RenderList;
using NetReporter.Core.Styles;
using NetReporter.Svg;
using SkiaSharp;
using RlRenderList = NetReporter.Core.RenderList.RenderList;

namespace NetReporter.Pdf.Tests;

public sealed class PdfRendererTests
{
    private static readonly ResolvedStyle DefaultStyle = new(
        FontFamily: "Helvetica",
        FontSize: 10,
        Weight: FontWeight.Normal,
        Italic: FontStyleKind.Normal,
        Foreground: Color.Black,
        Background: Color.Transparent,
        TextAlign: Core.Styles.TextAlignment.Left,
        VerticalAlign: VerticalAlignment.Top,
        Padding: Thickness.Zero,
        Border: null,
        NumberFormat: null);

    private static DrawTextCommand Text(string text) => new(new Rect(36, 36, 400, 14), text, DefaultStyle);

    private static RlRenderList BuildList(params RenderCommand[] commands) =>
        new(PageSetup.Letter, new[] { new RenderPage(1, commands) });

    // Los diccionarios del PDF son ASCII; Latin-1 permite buscarlos sin que los streams binarios estorben.
    private static string Raw(byte[] pdf) => Encoding.Latin1.GetString(pdf);

    [Fact]
    public void Render_WithACancelledToken_Throws()
    {
        var list = BuildList(Text("Factura"));

        Assert.ThrowsAny<OperationCanceledException>(() =>
            new PdfRenderer().Render(list, new CancellationToken(canceled: true)));
    }

    [Fact]
    public void Render_ProducesOnePdfPagePerRenderPage_WithPageSetupSize()
    {
        var list = new RlRenderList(PageSetup.Letter, new[]
        {
            new RenderPage(1, [Text("Página 1")]),
            new RenderPage(2, [Text("Página 2")]),
            new RenderPage(3, [])
        });

        var pdf = Raw(new PdfRenderer().Render(list));

        Assert.StartsWith("%PDF-", pdf);
        Assert.Equal(3, Regex.Matches(pdf, @"/Type /Page\b").Count);
        Assert.Equal(3, Regex.Matches(pdf, @"/MediaBox \[0 0 612 792\]").Count);
        Assert.Contains("/Producer (NetReporter)", pdf);
    }

    [Fact]
    public void Render_PngImage_IsEmbeddedLossless()
    {
        // Un `new SKDocumentPdfMetadata()` deja EncodingQuality en 0 y Skia recomprime las imágenes
        // como JPEG de calidad mínima (/DCTDecode). El renderer parte de Default para evitarlo.
        var list = BuildList(new DrawImageCommand(new Rect(36, 36, 120, 120), OpaquePng(), "image/png"));

        var pdf = Raw(new PdfRenderer().Render(list));

        Assert.Contains("/Subtype /Image", pdf);
        Assert.DoesNotContain("/DCTDecode", pdf);
    }

    [Fact]
    public void Render_SameImageOnEveryPage_IsEmbeddedOnce()
    {
        // El LayoutEngine emite el mismo byte[] del elemento en cada página (un logo en el PageHeader).
        // Skia deduplica imágenes por instancia de SKImage, así que el painter decodifica cada arreglo
        // una vez por documento; antes cada página embebía su propia copia y un listado de 300 páginas
        // con un membrete de 400 KB pesaba más de 100 MB.
        var logo = OpaquePng();
        var other = OpaquePng(seed: 90);
        DrawImageCommand Logo() => new(new Rect(36, 36, 120, 60), logo, "image/png");
        var list = new RlRenderList(PageSetup.Letter, new RenderPage[]
        {
            new(1, [Logo()]),
            new(2, [Logo()]),
            new(3, [Logo(), new DrawImageCommand(new Rect(36, 200, 120, 60), other, "image/png")])
        });

        var pdf = Raw(new PdfRenderer().Render(list));

        Assert.Equal(3, Regex.Matches(pdf, @"/Type /Page\b").Count);
        Assert.Equal(2, Regex.Matches(pdf, "/Subtype /Image").Count);
    }

    [Fact]
    public void FontSubsetPlan_Build_KeepsEveryGlyphOfRepeatedAndFallbackTexts()
    {
        // Build deduplica textos y junta los caracteres por tipografía antes de mapear a glifos. El
        // recorte tiene que conservar el contorno de cada glifo usado, incluidos los de los tramos
        // con fuente de respaldo (▸ no existe en Helvetica/Arial).
        string[] texts = ["Código", "Nombre", "Crédito", "▸ Región Norte", "Distribuidora Ejemplo S. de R.L.", "ÁÉÍÓÚÑ áéíóúñ"];
        var pages = Enumerable.Range(1, 3).Select(n => new RenderPage(n, texts.Select(Text).ToArray())).ToArray();
        var list = new RlRenderList(PageSetup.Letter, pages);

        using var plan = FontSubsetPlan.Build(list);

        var primary = SkiaFonts.Resolve(DefaultStyle);
        foreach (var text in texts)
        foreach (var run in SkiaFonts.SplitRuns(text, primary))
        {
            var mapped = plan.Map(run.Typeface);
            if (ReferenceEquals(mapped, run.Typeface)) continue;   // fuente no recortable en este host (CFF, variable…)
            using var expectedFont = new SKFont(run.Typeface, 100);
            using var actualFont = new SKFont(mapped, 100);
            foreach (var glyph in expectedFont.GetGlyphs(run.Text))
            {
                using var expected = expectedFont.GetGlyphPath(glyph);
                using var actual = actualFont.GetGlyphPath(glyph);
                if (expected is null || expected.IsEmpty) continue;   // espacio
                Assert.NotNull(actual);
                Assert.Equal(expected.Bounds, actual.Bounds);
            }
        }
    }

    [Fact]
    public void Render_SubsetFonts_ShrinksTheFile_WhenTheSystemFontIsTrueType()
    {
        var list = BuildList(Text("Factura 000-001-01-00001234 · Total: L 169,740.00"));

        var subset = new PdfRenderer().Render(list);
        var full = new PdfRenderer(new PdfRendererOptions { SubsetFonts = false }).Render(list);

        Assert.True(subset.Length <= full.Length, $"subset {subset.Length} b > completo {full.Length} b");
        using var plan = FontSubsetPlan.Build(list);
        var typeface = SkiaFonts.Resolve(DefaultStyle);
        if (!ReferenceEquals(plan.Map(typeface), typeface))
            Assert.True(subset.Length < full.Length / 2, $"subset {subset.Length} b vs completo {full.Length} b");
        // Si no, la fuente del sistema no es recortable (CFF, variable…) y se embebe completa.
    }

    [Fact]
    public void Render_ShareFontSubsets_EmbedsASubsetThatIsReusedAcrossDocuments()
    {
        var options = new PdfRendererOptions { ShareFontSubsets = true };
        var list = BuildList(Text("Factura 000-001-01-00001234 · Total: L 169,740.00"));

        var shared = new PdfRenderer(options).Render(list);
        var full = new PdfRenderer(new PdfRendererOptions { SubsetFonts = false }).Render(list);

        Assert.True(shared.Length <= full.Length, $"compartido {shared.Length} b > completo {full.Length} b");
        using var first = FontSubsetPlan.Build(list, shared: true);
        using var second = FontSubsetPlan.Build(BuildList(Text("Total: L 169,740.00 · Factura 000-001")), shared: true);   // sin glifos nuevos
        var typeface = SkiaFonts.Resolve(DefaultStyle);
        if (ReferenceEquals(first.Map(typeface), typeface)) return;   // fuente del sistema no recortable (CFF, variable…)
        Assert.Same(first.Map(typeface), second.Map(typeface));
        Assert.True(shared.Length < full.Length / 2, $"compartido {shared.Length} b vs completo {full.Length} b");
    }

    [Fact]
    public void SharedFontSubsets_ReuseOneTypeface_AndGrowIntoASupersetWhenANewGlyphAppears()
    {
        using var lato = TrueTypeSubsetterTests.Load(TrueTypeSubsetterTests.Lato);
        ushort[] Glyphs(string text) => TrueTypeSubsetterTests.GlyphsOf(lato, text);

        var first = SharedFontSubsets.Get(lato, Glyphs("Factura 001"));
        var second = SharedFontSubsets.Get(lato, Glyphs("Factura 100"));

        Assert.NotNull(first);
        Assert.Same(first, second);   // mismos glifos: no hay nada que añadir

        // Un glifo nuevo hace crecer el recorte, que sigue cubriendo lo anterior.
        var grown = SharedFontSubsets.Get(lato, Glyphs("Nómina ÁÉÍÓÚÑ áéíóúñ"));
        Assert.NotNull(grown);
        Assert.NotSame(first, grown);
        Assert.Same(grown, SharedFontSubsets.Get(lato, Glyphs("Factura Ñ 100")));
        // Un carácter que la fuente no tiene (▸) cae en .notdef, que siempre va en el recorte: no lo hace crecer.
        Assert.Same(grown, SharedFontSubsets.Get(lato, Glyphs("▸ Factura")));

        const string text = "Factura 001 Nómina ÁÉÍÓÚÑ áéíóúñ";
        using var expectedFont = new SKFont(lato, 100);
        using var actualFont = new SKFont(grown, 100);
        foreach (var glyph in expectedFont.GetGlyphs(text))
        {
            using var expected = expectedFont.GetGlyphPath(glyph);
            using var actual = actualFont.GetGlyphPath(glyph);
            if (expected is null || expected.IsEmpty) continue;   // espacio
            Assert.NotNull(actual);
            Assert.Equal(expected.Bounds, actual.Bounds);
        }
        Assert.Equal(expectedFont.MeasureText(text), actualFont.MeasureText(text));
    }

    [Fact]
    public void SharedFontSubsets_FontWhoseLicenseForbidsSubsetting_IsEmbeddedWhole()
    {
        var bytes = (byte[])TrueTypeSubsetterTests.Lato.Clone();
        BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(TrueTypeSubsetterTests.FindTable(bytes, "OS/2") + 8), 0x0100);
        using var restricted = TrueTypeSubsetterTests.Load(bytes);
        var glyphs = TrueTypeSubsetterTests.GlyphsOf(restricted, "Factura");

        Assert.Null(SharedFontSubsets.Get(restricted, glyphs));
        Assert.Null(SharedFontSubsets.Get(restricted, glyphs));   // se recuerda: no se vuelve a intentar
    }

    [Fact]
    public void FontSubsetPlan_MapsTypefaceToSubsetWithSameAdvances()
    {
        const string text = "Factura 001 ÁÉÍÓÚÑ áéíóúñ";
        using var lato = TrueTypeSubsetterTests.Load(TrueTypeSubsetterTests.Lato);
        var used = new Dictionary<SKTypeface, HashSet<ushort>>(ReferenceEqualityComparer.Instance)
        {
            [lato] = [.. TrueTypeSubsetterTests.GlyphsOf(lato, text)]
        };

        using var plan = FontSubsetPlan.FromGlyphUsage(used);

        var mapped = plan.Map(lato);
        Assert.NotSame(lato, mapped);
        using var expected = new SKFont(lato, 12);
        using var actual = new SKFont(mapped, 12);
        Assert.Equal(expected.MeasureText(text), actual.MeasureText(text));
    }

    private static byte[] OpaquePng(int seed = 0)
    {
        using var bitmap = new SKBitmap(64, 64, SKColorType.Rgba8888, SKAlphaType.Opaque);
        for (var y = 0; y < 64; y++)
        for (var x = 0; x < 64; x++)
            bitmap.SetPixel(x, y, new SKColor((byte)(x * 4 + seed), (byte)(y * 4), (byte)((x ^ y) * 4)));
        using var image = SKImage.FromBitmap(bitmap);
        using var png = image.Encode(SKEncodedImageFormat.Png, 100);
        return png.ToArray();
    }

    /// <summary>
    /// Una tabla sale en unos pocos dibujos de texto y no en uno por celda: cada uno pasa por un lock global de
    /// Skia, y así un listado grande frenaba a los demás documentos que se generaban a la vez.
    /// </summary>
    [Fact]
    public void Render_ATable_WritesItsCellsInFewTextObjects()
    {
        var commands = new List<RenderCommand>();
        for (var row = 0; row < 30; row++)
            for (var column = 0; column < 5; column++)
            {
                var cell = new Rect(36 + column * 100, 36 + row * 20, 100, 20);
                commands.Add(new DrawRectangleCommand(cell, Color.White, null));
                commands.Add(new DrawTextCommand(new Rect(cell.X + 4, cell.Y + 3, 92, 14), $"A {row}-{column}", DefaultStyle));
            }

        var content = PageContent(new PdfRenderer().Render(BuildList([.. commands])));

        Assert.InRange(Regex.Matches(content, @"^BT$", RegexOptions.Multiline).Count, 1, 3);
    }

    /// <summary>
    /// En un PDF los glifos de un mismo objeto de texto no se mezclan entre sí: dos textos translúcidos encimados
    /// en uno solo perderían la zona más oscura donde se cruzan.
    /// </summary>
    [Fact]
    public void Render_TranslucentTexts_KeepTheirOwnTextObject()
    {
        var style = DefaultStyle with { Foreground = new Color(0, 0, 0, 100) };
        var pdf = new PdfRenderer().Render(BuildList(
            new DrawTextCommand(new Rect(36, 36, 200, 14), "Uno", style),
            new DrawTextCommand(new Rect(38, 37, 200, 14), "Dos", style)));

        Assert.Equal(2, Regex.Matches(PageContent(pdf), @"^BT$", RegexOptions.Multiline).Count);
    }

    /// <summary>Contenido descomprimido de la página: el stream con objetos de texto.</summary>
    private static string PageContent(byte[] pdf)
    {
        foreach (Match stream in Regex.Matches(Raw(pdf), @"stream\r?\n(.*?)\r?\nendstream", RegexOptions.Singleline))
        {
            using var output = new MemoryStream();
            try
            {
                using var inflate = new System.IO.Compression.ZLibStream(
                    new MemoryStream(Encoding.Latin1.GetBytes(stream.Groups[1].Value)), System.IO.Compression.CompressionMode.Decompress);
                inflate.CopyTo(output);
            }
            catch (InvalidDataException) { continue; }
            var text = Encoding.Latin1.GetString(output.ToArray());
            if (Regex.IsMatch(text, @"^BT$", RegexOptions.Multiline)) return text;
        }
        throw new InvalidOperationException("El PDF no tiene contenido de texto.");
    }
}
