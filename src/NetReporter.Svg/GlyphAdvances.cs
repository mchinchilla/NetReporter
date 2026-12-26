using System.Runtime.InteropServices;
using SkiaSharp;

namespace NetReporter.Svg;

/// <summary>
/// Avances de los glifos de una tipografía a un tamaño, tal como los entrega Skia para la fuente de
/// <see cref="SkiaFonts.CreateFont"/>, guardados la primera vez que se ve cada glifo. Con la tabla
/// caliente, medir o posicionar un texto es sumar floats en memoria, en el mismo orden en que lo
/// hace <c>SKFont.MeasureText</c>, así que el resultado es el mismo bit a bit.
/// <para>
/// Existe porque Skia protege su strike cache (las métricas de los glifos) con un lock global:
/// cada <c>MeasureText</c> y cada <c>DrawText</c> lo tomaban, y con varios documentos en paralelo
/// renderizar en 8 hilos rendía menos que en uno.
/// </para>
/// Thread-safe. Una instancia por (tipografía, tamaño) para todo el proceso: <see cref="SkiaFonts.Advances"/>.
/// </summary>
public sealed class GlyphAdvances
{
    private readonly SKFont _font;
    private readonly float[] _advances;   // NaN = aún no consultado a Skia
    private readonly GlyphTable _table;
    private readonly float _size;

    internal GlyphAdvances(SKTypeface typeface, float size)
    {
        _font = SkiaFonts.CreateFont(typeface, size);
        _advances = new float[Math.Max(1, typeface.GlyphCount)];
        Array.Fill(_advances, float.NaN);
        _table = SkiaFonts.Glyphs(typeface);
        _size = size;
    }

    /// <summary>Glifos de <paramref name="text"/> según el cmap de la tipografía. No toca el strike cache.</summary>
    public ushort[] Glyphs(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return _table.Of(text);
    }

    /// <summary>Avance del glifo, en puntos.</summary>
    public float Of(ushort glyph)
    {
        if (glyph >= _advances.Length) return Measure(glyph);
        var advance = _advances[glyph];
        if (float.IsNaN(advance))
            _advances[glyph] = advance = Measure(glyph);   // carrera benigna: todos los hilos escriben el mismo valor
        return advance;
    }

    /// <summary>Ancho de <paramref name="text"/>: la misma suma, en el mismo orden, que <c>SKFont.MeasureText</c>.</summary>
    public float Width(string text) => Width(Glyphs(text));

    public float Width(ReadOnlySpan<ushort> glyphs)
    {
        float width = 0;
        foreach (var glyph in glyphs) width += Of(glyph);
        return width;
    }

    /// <summary>
    /// Posición de cada glifo sobre la línea base partiendo de (0, 0), igual que
    /// <see cref="SKFont.GetGlyphPositions(string, SKPoint)"/>; el origen del texto se pasa aparte al dibujar.
    /// </summary>
    public void Position(ReadOnlySpan<ushort> glyphs, Span<SKPoint> positions) => Position(glyphs, positions, default);

    /// <summary>Como <see cref="Position(ReadOnlySpan{ushort}, Span{SKPoint})"/>, con el origen ya sumado a cada posición.</summary>
    internal void Position(ReadOnlySpan<ushort> glyphs, Span<SKPoint> positions, SKPoint origin)
    {
        float x = 0;
        for (var i = 0; i < glyphs.Length; i++)
        {
            positions[i] = new SKPoint(origin.X + x, origin.Y);
            x += Of(glyphs[i]);
        }
    }

    /// <summary>
    /// Caja de lo que pintan los glifos ya posicionados (no la de sus avances: una cursiva o un acento pueden
    /// salirse de ella). <see cref="SKRect.Empty"/> si ninguno pinta nada.
    /// </summary>
    internal SKRect Ink(ReadOnlySpan<ushort> glyphs, ReadOnlySpan<SKPoint> positions)
    {
        var ink = SKRect.Empty;
        var size = _size;
        for (var i = 0; i < glyphs.Length; i++)
        {
            var box = _table.Ink(glyphs[i]);
            if (box.IsEmpty) continue;
            var at = positions[i];
            var glyph = new SKRect(at.X + box.Left * size, at.Y + box.Top * size, at.X + box.Right * size, at.Y + box.Bottom * size);
            if (ink.IsEmpty) ink = glyph;
            else ink.Union(glyph);
        }
        return ink;
    }

    private float Measure(ushort glyph)
    {
        ReadOnlySpan<ushort> id = [glyph];
        lock (_font)
            return _font.GetGlyphWidths(MemoryMarshal.AsBytes(id), SKTextEncoding.GlyphId, null)[0];
    }
}
