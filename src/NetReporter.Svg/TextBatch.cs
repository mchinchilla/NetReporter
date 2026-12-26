using System.Runtime.InteropServices;
using NetReporter.Core.RenderList;
using SkiaSharp;

namespace NetReporter.Svg;

/// <summary>
/// Glifos ya posicionados de textos seguidos que comparten tipografía, tamaño y color, pendientes de
/// salir en un solo <c>DrawText</c> (ver <see cref="SkiaPagePainter.DrawBatched"/>). Los búferes se
/// reutilizan durante todo el documento. Una instancia por documento y por hilo: no es thread-safe.
/// <para>
/// También junta en un solo rectángulo los rellenos contiguos del mismo color (los fondos de las celdas de una
/// fila), que llegan intercalados con los textos: el relleno pendiente siempre queda debajo de ellos.
/// </para>
/// </summary>
internal sealed class TextBatch
{
    /// <summary>Holgura de las comparaciones de cajas, en puntos: el redondeo a float y a milésimas de em.</summary>
    private const float Slack = 0.05f;

    private readonly List<ushort> _glyphs = [];
    private readonly List<SKPoint> _positions = [];
    private readonly List<SKRect> _painted = [];  // lo que pintan los pendientes, una caja por renglón
    private SKTypeface? _typeface;
    private float _size;
    private SKColor _color;
    private SKRect _fill;                        // relleno pendiente, sin dibujar todavía
    private SKColor _fillColor;
    private bool _hasFill;
    private bool _textOverFill;                  // hay textos pendientes posteriores al relleno: pueden ir sobre él

    /// <summary>
    /// Deja pendiente un tramo cuyo primer glifo va en <paramref name="origin"/>. Si no comparte tipografía, tamaño
    /// y color con los pendientes, primero los dibuja. <paramref name="advances"/> es la tabla de la tipografía
    /// original: <paramref name="typeface"/> puede ser su versión recortada.
    /// </summary>
    public void Add(SKCanvas canvas, SkiaPaintCache cache, SKTypeface typeface, float size, SKColor color,
                    GlyphAdvances advances, ReadOnlySpan<ushort> glyphs, SKPoint origin)
    {
        // Dentro de un mismo objeto de texto un PDF no mezcla entre sí los glifos translúcidos que se enciman
        // (text knockout): esos salen cada uno en el suyo.
        if (!ReferenceEquals(typeface, _typeface) || size != _size || color != _color || color.Alpha < 255) FlushText(canvas, cache);
        (_typeface, _size, _color) = (typeface, size, color);
        _textOverFill = _hasFill;

        var start = _glyphs.Count;
        _glyphs.AddRange(glyphs);
        CollectionsMarshal.SetCount(_positions, start + glyphs.Length);
        var positions = CollectionsMarshal.AsSpan(_positions)[start..];
        advances.Position(glyphs, positions, origin);

        var ink = advances.Ink(glyphs, positions);
        if (ink.IsEmpty) return;
        // Los textos de un renglón llegan seguidos: crecer la última caja mientras se solapen en vertical deja
        // una por renglón, y una celda de la fila siguiente no parece tocar a toda la tabla.
        if (_painted.Count > 0 && _painted[^1] is var last && ink.Top < last.Bottom && ink.Bottom > last.Top)
        {
            last.Union(ink);
            _painted[^1] = last;
        }
        else _painted.Add(ink);
    }

    /// <summary>
    /// Deja pendiente un relleno recto que no toca los textos pendientes (<see cref="Touches"/>). Si continúa por la
    /// derecha al anterior, con el mismo alto y color, lo alarga; si no, dibuja el anterior. Sin las costuras entre
    /// celdas que deja el antialias, y con un dibujo por fila en vez de uno por columna.
    /// </summary>
    public void AddFill(SKCanvas canvas, SkiaPaintCache cache, SKRect rect, SKColor color)
    {
        if (_hasFill && color == _fillColor && rect.Left == _fill.Right && rect.Top == _fill.Top && rect.Bottom == _fill.Bottom
            && rect.Width > 0 && _fill.Width > 0)
        {
            _fill.Right = rect.Right;
            return;
        }
        FlushFill(canvas, cache);
        (_fill, _fillColor, _hasFill, _textOverFill) = (rect, color, true, false);
    }

    /// <summary>True si <paramref name="cmd"/> puede pintar sobre los textos pendientes.</summary>
    public bool Touches(RenderCommand cmd)
    {
        if (_painted.Count == 0) return false;
        // Medio trazo sale de la caja del comando; en un vértice en punta de un polígono, algo más.
        var stroke = cmd switch
        {
            DrawLineCommand line => line.Thickness,
            DrawRectangleCommand rect => rect.Border?.Thickness ?? 0,
            DrawPathCommand path => path.Stroke?.Thickness ?? 0,
            _ => 0
        };
        var margin = (float)stroke + Slack;
        var area = Area(cmd);
        area.Inflate(margin, margin);
        for (var i = _painted.Count - 1; i >= 0; i--)
        {
            var painted = _painted[i];
            if (area.Left < painted.Right && area.Right > painted.Left && area.Top < painted.Bottom && area.Bottom > painted.Top) return true;
        }
        return false;
    }

    /// <summary>
    /// Lo que cubre el comando sin su trazo. Un rectángulo de ancho o alto negativo se pinta igual, así que se
    /// ordenan sus lados; una ruta se pinta por sus puntos, y su caja la pudo dar cualquiera.
    /// </summary>
    private static SKRect Area(RenderCommand cmd)
    {
        if (cmd is DrawPathCommand { Points.Count: > 0 } path)
        {
            var first = path.Points[0];
            var hull = new SKRect((float)first.X, (float)first.Y, (float)first.X, (float)first.Y);
            foreach (var point in path.Points)
                hull = new SKRect(Math.Min(hull.Left, (float)point.X), Math.Min(hull.Top, (float)point.Y),
                                  Math.Max(hull.Right, (float)point.X), Math.Max(hull.Bottom, (float)point.Y));
            return hull;
        }
        var bounds = cmd.Bounds;
        return new SKRect((float)Math.Min(bounds.X, bounds.Right), (float)Math.Min(bounds.Y, bounds.Bottom),
                          (float)Math.Max(bounds.X, bounds.Right), (float)Math.Max(bounds.Y, bounds.Bottom));
    }

    /// <summary>Dibuja lo pendiente, el relleno y encima los textos, y queda vacío.</summary>
    public void Flush(SKCanvas canvas, SkiaPaintCache cache)
    {
        FlushFill(canvas, cache);
        FlushText(canvas, cache);
    }

    /// <summary>Dibuja el relleno pendiente, si lo hay.</summary>
    public void FlushFill(SKCanvas canvas, SkiaPaintCache cache)
    {
        if (!_hasFill) return;
        canvas.DrawRect(_fill, cache.Fill(_fillColor));
        _hasFill = _textOverFill = false;
    }

    private void FlushText(SKCanvas canvas, SkiaPaintCache cache)
    {
        if (_glyphs.Count == 0) return;
        // Un relleno posterior a todos los textos pendientes no toca a ninguno: puede seguir esperando.
        if (_textOverFill) FlushFill(canvas, cache);

        // Límites holgados: solo sirven al quickReject de Skia (ver SkiaPagePainter.DrawText).
        var bounds = _painted.Count > 0 ? _painted[0] : SKRect.Empty;
        foreach (var painted in _painted) bounds.Union(painted);
        bounds.Inflate(_size, _size);

        var run = cache.BlobBuilder.AllocatePositionedRun(cache.Font(_typeface!, _size), _glyphs.Count, bounds);
        CollectionsMarshal.AsSpan(_glyphs).CopyTo(run.Glyphs);
        CollectionsMarshal.AsSpan(_positions).CopyTo(run.Positions);
        using (var blob = cache.BlobBuilder.Build())
            if (blob is not null) canvas.DrawText(blob, 0, 0, cache.Fill(_color));

        _glyphs.Clear();
        _positions.Clear();
        _painted.Clear();
    }
}
