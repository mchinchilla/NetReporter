using NetReporter.Svg;
using SkiaSharp;

namespace NetReporter.Images.Svg;

/// <summary>Por qué un SVG no se dibuja. Los nombres son estables: sirven para avisar a quien lo sube.</summary>
public enum SvgImageIssue
{
    /// <summary>Se puede dibujar.</summary>
    None,
    /// <summary>Los bytes no son un documento SVG.</summary>
    NotSvg,
    /// <summary>Pesa más de <see cref="SvgImages.MaxBytes"/>.</summary>
    TooLarge,
    /// <summary>XML mal formado, o que usa entidades de una DTD (no se resuelven).</summary>
    Malformed,
    /// <summary>Referencia algo fuera del propio archivo: una URL, un archivo, una hoja de estilos o una fuente.</summary>
    ExternalReference,
    /// <summary>Trae script, manejadores de eventos, animaciones o contenido incrustado de otro lenguaje.</summary>
    ActiveContent,
    /// <summary>Demasiados elementos una vez expandidos sus <c>&lt;use&gt;</c>, patrones y filtros, o demasiado anidado.</summary>
    TooComplex,
    /// <summary>Sin tamaño, con tamaño cero o con dimensiones mayores que <see cref="SvgImages.MaxDimension"/>.</summary>
    InvalidSize,
    /// <summary>Usa algo que este lector no admite (un filtro de coste no acotado) o que no pudo leer.</summary>
    Unsupported,
}

/// <summary>Resultado de <see cref="SvgImages.Check"/>.</summary>
/// <param name="Issue">Motivo del rechazo, o <see cref="SvgImageIssue.None"/>.</param>
/// <param name="Detail">Qué lo causó (un nombre de elemento o atributo), para el registro; no es un texto para el usuario.</param>
/// <param name="Width">Ancho intrínseco en unidades de usuario, cuando es válido.</param>
/// <param name="Height">Alto intrínseco en unidades de usuario, cuando es válido.</param>
public readonly record struct SvgImageCheck(SvgImageIssue Issue, string? Detail, double Width, double Height)
{
    /// <summary>El SVG se dibujará.</summary>
    public bool IsValid => Issue == SvgImageIssue.None;
}

/// <summary>
/// Imágenes SVG para NetReporter. Tras <see cref="Register"/>, un elemento <c>image</c> cuyo origen
/// es un SVG se dibuja en el PDF, la página SVG (visor y Designer), ESC/POS y, con
/// <c>XlsxRenderOptions.ImageConverter = SkiaImages.Converter</c>, en el XLSX.
/// <para>
/// El SVG se pasa a una trama una vez por documento (<see cref="SkiaImages.RasterDpi"/> ppp de la
/// caja del elemento, lado mayor hasta <see cref="SkiaImages.MaxRasterSide"/> px): no queda como
/// vector en el PDF, y el visor nunca sirve el SVG original.
/// </para>
/// <para>
/// <b>El SVG es entrada no confiable.</b> Antes de leerlo se revisa (<see cref="Check"/>) y se
/// rechaza —la imagen se omite, el documento sale completo— si referencia algo fuera del archivo
/// (URL, archivo, hoja de estilos, fuente), si trae script, eventos, animación o
/// <c>foreignObject</c>, si usa entidades de DTD, o si es desproporcionado
/// (<see cref="MaxBytes"/>, <see cref="MaxElements"/>, <see cref="MaxDimension"/>). No es un
/// sandbox: acota los amplificadores conocidos, no garantiza un tiempo máximo de dibujo.
/// </para>
/// </summary>
public static class SvgImages
{
    /// <summary>Tamaño máximo del archivo SVG.</summary>
    public const int MaxBytes = 2 * 1024 * 1024;

    /// <summary>Elementos máximos una vez expandidas las referencias (<c>&lt;use&gt;</c>, patrones, máscaras, filtros…).</summary>
    public const int MaxElements = 50_000;

    /// <summary>Ancho, alto o <c>viewBox</c> máximos, en píxeles CSS.</summary>
    public const int MaxDimension = 32_768;

    private static readonly Decoder Instance = new();

    /// <summary>
    /// Registra el lector de SVG para todo el proceso. Llamar una vez al arrancar la aplicación, antes
    /// del primer render; repetir la llamada no hace nada.
    /// <para>
    /// También desactiva en la librería <c>Svg</c> la carga de recursos externos
    /// (<c>SvgDocument.ResolveExternalImages</c>, <c>ResolveExternalElements</c> y
    /// <c>ResolveExternalXmlEntites</c> pasan a <c>None</c>). Son estáticos de todo el proceso: si la
    /// aplicación usa esa librería por su cuenta, también le afecta.
    /// </para>
    /// </summary>
    public static void Register()
    {
        SvgRasterizer.LockDown();
        SkiaImages.RegisterDecoder(Instance);
    }

    /// <summary>
    /// Dice si un SVG se dibujará y, si no, por qué. Pensado para validar el archivo cuando el usuario
    /// lo sube, en vez de descubrir en el informe que el logo no sale. Hace el mismo trabajo que el
    /// render (revisión y lectura, ~2 ms para un logo); no necesita <see cref="Register"/>.
    /// </summary>
    public static SvgImageCheck Check(byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        using var svg = SvgRasterizer.Load(data, out var check);
        return check;
    }

    private sealed class Decoder : ISkiaImageDecoder
    {
        // El tipo MIME declarado no se mira: lo que cuenta es lo que traen los bytes.
        public SKImage? Decode(byte[] data, string? mimeType, int maxWidth, int maxHeight) =>
            SvgInspector.LooksLikeMarkup(data) ? SvgRasterizer.Rasterize(data, maxWidth, maxHeight) : null;
    }
}
