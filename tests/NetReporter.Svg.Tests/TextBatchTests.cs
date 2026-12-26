using NetReporter.Core.Primitives;
using NetReporter.Core.RenderList;
using NetReporter.Core.Styles;
using SkiaSharp;
using NrColor = NetReporter.Core.Primitives.Color;

namespace NetReporter.Svg.Tests;

/// <summary>
/// El PDF junta los textos seguidos del mismo estilo en un dibujo (<see cref="SkiaPagePainter.DrawBatched"/>). El
/// oráculo es el pintor de siempre, texto por texto: la misma página debe dar los mismos píxeles.
/// </summary>
public sealed class TextBatchTests
{
    private static readonly ResolvedStyle Style = SvgPageWriterTests.Lato with { FontSize = 9 };
    private static readonly NrColor Red = new(200, 0, 0);
    private static readonly NrColor Gray = new(230, 230, 230);

    private static DrawTextCommand Text(double x, double y, string text, ResolvedStyle? style = null, double width = 90, double height = 14) =>
        new(new Rect(x, y, width, height), text, style ?? Style);

    private static DrawRectangleCommand Box(double x, double y, double width, double height, NrColor? fill, BorderLine? border = null) =>
        new(new Rect(x, y, width, height), fill, border);

    private static byte[] Pixels(Action<SKCanvas> draw)
    {
        using var bitmap = new SKBitmap(1200, 900, SKColorType.Rgba8888, SKAlphaType.Premul);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.White);
            canvas.Scale(3);
            draw(canvas);
        }
        return bitmap.GetPixelSpan().ToArray();
    }

    private static void AssertSamePixels(params RenderCommand[] commands)
    {
        var page = new RenderPage(1, commands);
        using var cache = new SkiaPaintCache();
        var batch = new TextBatch();
        var expected = Pixels(canvas => SkiaPagePainter.Draw(canvas, page, cache));
        Assert.Contains(expected, value => value != 255);
        Assert.Equal(expected, Pixels(canvas => SkiaPagePainter.DrawBatched(canvas, page, cache, batch, null)));
        // El lote queda vacío: la página siguiente no arrastra nada.
        Assert.Equal(expected, Pixels(canvas => SkiaPagePainter.DrawBatched(canvas, page, cache, batch, null)));
    }

    [Fact]
    public void Table_WithACellBackgroundBeforeEachText_LooksTheSame()
    {
        var commands = new List<RenderCommand>();
        for (var row = 0; row < 15; row++)
            for (var column = 0; column < 4; column++)
            {
                commands.Add(Box(4 + column * 95, 4 + row * 16, 95, 16, row % 2 == 0 ? Gray : null));
                commands.Add(Text(6 + column * 95, 5 + row * 16, $"Ñandú ÁÉ {row}-{column}",
                                  column == 3 ? Style with { TextAlign = TextAlignment.Right } : null));
            }
        AssertSamePixels([.. commands]);
    }

    [Fact]
    public void Shapes_PaintedOverAPendingText_StillCoverIt() => AssertSamePixels(
        Text(10, 10, "tapado"), Box(12, 8, 12, 16, Gray),
        Text(10, 40, "borde"), Box(8, 47, 40, 30, null, new BorderLine(4, Red)),
        Text(10, 90, "tachado"), new DrawLineCommand(new Point(8, 97), new Point(60, 97), 1, Red),
        Text(10, 120, "ruta"), DrawPathCommand.Create([new Point(5, 120), new Point(30, 120), new Point(18, 140)], true, Gray, null),
        Text(10, 160, "último"));

    [Fact]
    public void Shapes_WithNegativeSizeOrWrongBounds_StillCoverAPendingText() => AssertSamePixels(
        Text(10, 10, "tapado"), Box(40, 26, -30, -18, Gray),
        Text(10, 50, "ruta"),
        new DrawPathCommand(Rect.Empty, [new Point(5, 50), new Point(30, 50), new Point(18, 70)], true, Gray, null),
        Text(10, 90, "último"));

    [Fact]
    public void Text_WithFallbackCharactersOrOnlySpaces_LooksTheSame() => AssertSamePixels(
        Text(10, 10, "antes"), Text(10, 30, "a 中文 b", height: 30), Text(10, 70, "   "), Text(10, 90, "después"));

    [Fact]
    public void Text_PaintedOverAnotherText_KeepsTheOrder() => AssertSamePixels(
        Text(10, 10, "negro"),
        Text(12, 11, "rojo", Style with { Foreground = Red }),
        Text(13, 12, "negro otra vez"));

    [Fact]
    public void Text_LargerThanItsBox_IsStillClipped() => AssertSamePixels(
        Text(10, 10, "cabe"),
        Text(10, 30, "este texto no cabe en su caja", width: 40),
        Text(10, 50, "cabe también"),
        Text(10, 70, "caja muy baja", height: 2));

    [Fact]
    public void Glyphs_AreTheOnesSkiaMaps_AlsoOutsideTheBmp()
    {
        var typeface = SkiaFonts.Resolve(Style);
        var table = SkiaFonts.Glyphs(typeface);
        using var font = SkiaFonts.CreateFont(typeface, 9);
        string[] texts = ["Factura Ñ 1,234.50", "tab\tnueva\nlínea", "\u4e2d\u6587", "a😀b", "\ud83d", "", "\u00a0\u200b\u0301"];
        foreach (var text in texts)
            for (var pass = 0; pass < 2; pass++)   // la segunda sale de la tabla
            {
                Assert.Equal(font.GetGlyphs(text), table.Of(text));
                Assert.Equal(font.ContainsGlyphs(text), table.ContainsAll(text));
            }
    }

    [Fact]
    public void Glyphs_FromManyThreadsOverAColdTable_AreTheSame()
    {
        const string text = "Factura 001-002 ÁÉÍÓÚÑ áéíóúñ 0123456789";
        var typeface = SkiaFonts.Resolve(Style);
        using var font = SkiaFonts.CreateFont(typeface, 9);
        var expected = font.GetGlyphs(text);
        var table = new GlyphTable(typeface);
        var results = new ushort[64][];
        Parallel.For(0, results.Length, i => results[i] = table.Of(text));
        Assert.All(results, glyphs => Assert.Equal(expected, glyphs));
    }
}
