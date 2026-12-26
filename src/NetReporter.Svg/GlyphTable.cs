using System.Runtime.InteropServices;
using SkiaSharp;

namespace NetReporter.Svg;

/// <summary>
/// Lo que el motor le pregunta a Skia de cada carácter y cada glifo de una tipografía, guardado la primera vez:
/// qué glifo es un carácter y qué caja pinta. Las dos consultas toman locks de la tipografía o de todo el proceso
/// (ver <see cref="GlyphAdvances"/>) y se hacían varias veces por texto. Nada depende del tamaño, así que hay una
/// instancia por tipografía para todo el proceso: <see cref="SkiaFonts.Glyphs"/>. Thread-safe.
/// </summary>
internal sealed class GlyphTable
{
    private const float InkSize = 1000;
    private const int PageSize = 256;

    private sealed record Box(SKRect Rect);

    private readonly SKFont _font;
    // Por páginas: una fuente CJK tiene 65,000 glifos y un documento usa unas decenas. Las carreras son benignas:
    // dos hilos pueden preguntar por lo mismo o crear la misma página, y guardan el mismo valor.
    private readonly int[]?[] _glyphs = new int[]?[char.MaxValue / PageSize + 1];   // glifo + 1; 0 = sin consultar
    private readonly Box?[]?[] _ink = new Box?[]?[ushort.MaxValue / PageSize + 1];

    internal GlyphTable(SKTypeface typeface) => _font = SkiaFonts.CreateFont(typeface, InkSize);

    /// <summary>Glifo de cada carácter, el mismo que <see cref="SKFont.GetGlyphs(string)"/>: 0 si la fuente no lo tiene.</summary>
    public ushort[] Of(string text)
    {
        var glyphs = new ushort[text.Length];
        for (var i = 0; i < text.Length; i++)
        {
            // Fuera del BMP un carácter son dos char: lo resuelve Skia.
            if (char.IsSurrogate(text[i])) return _font.GetGlyphs(text);
            glyphs[i] = Of(text[i]);
        }
        return glyphs;
    }

    /// <summary>True si la fuente tiene todos los caracteres, como <see cref="SKFont.ContainsGlyphs(string)"/>.</summary>
    public bool ContainsAll(string text)
    {
        foreach (var c in text)
        {
            if (char.IsSurrogate(c)) return _font.ContainsGlyphs(text);
            if (Of(c) == 0) return false;
        }
        return true;
    }

    /// <summary>Caja que pinta el glifo, relativa a su origen y en em; vacía si no pinta nada (el espacio).</summary>
    public SKRect Ink(ushort glyph)
    {
        var page = _ink[glyph / PageSize] ??= new Box?[PageSize];
        return (page[glyph % PageSize] ??= new Box(MeasureInk(glyph))).Rect;
    }

    private ushort Of(char c)
    {
        var page = _glyphs[c / PageSize] ??= new int[PageSize];
        var known = page[c % PageSize];
        if (known == 0) page[c % PageSize] = known = _font.GetGlyph(c) + 1;
        return (ushort)(known - 1);
    }

    private SKRect MeasureInk(ushort glyph)
    {
        ReadOnlySpan<ushort> id = [glyph];
        SKRect[] bounds;
        lock (_font) _font.GetGlyphWidths(MemoryMarshal.AsBytes(id), SKTextEncoding.GlyphId, out bounds, null);
        var box = bounds[0];
        return new SKRect(box.Left / InkSize, box.Top / InkSize, box.Right / InkSize, box.Bottom / InkSize);
    }
}
