using System.Xml;
using NetReporter.Core.Styles;
using NetReporter.Svg;
using SkiaSharp;
using Svg.Skia;
using Svg.Skia.TypefaceProviders;

namespace NetReporter.Images.Svg;

/// <summary>
/// Lee un SVG con <c>Svg.Skia</c> y lo pasa a una trama. Solo recibe documentos que
/// <see cref="SvgInspector"/> aceptó; aun así el lector se configura cerrado (sin script, sin carga
/// externa, sin marcadores de «imagen rota») como segunda barrera.
/// </summary>
internal static class SvgRasterizer
{
    private static readonly ITypefaceProvider Fonts = new SkiaFontsProvider();

    static SvgRasterizer()
    {
        // Estáticos de la librería, de todo el proceso: por defecto descarga <image> y <use> remotos
        // y lee archivos locales. Una aplicación que use Svg.NET por su cuenta los verá cambiados.
        global::Svg.SvgDocument.ResolveExternalImages = global::Svg.ExternalType.None;
        global::Svg.SvgDocument.ResolveExternalElements = global::Svg.ExternalType.None;
        global::Svg.SvgDocument.ResolveExternalXmlEntites = global::Svg.ExternalType.None;
    }

    /// <summary>Fuerza el constructor estático: deja cerrada la carga externa de la librería.</summary>
    public static void LockDown() { }

    /// <summary>
    /// Revisa y lee el documento. Devuelve el lector (que el llamador libera) cuando se puede dibujar;
    /// <paramref name="check"/> lleva el motivo cuando no, o el tamaño intrínseco.
    /// </summary>
    public static SKSvg? Load(byte[] data, out SvgImageCheck check)
    {
        check = SvgInspector.Inspect(data);
        if (!check.IsValid) return null;

        var svg = new SKSvg();
        try
        {
            var settings = svg.Settings;
            settings.EnableJavaScript = false;
            settings.EnableExternalJavaScript = false;
            settings.JavaScriptRuntimeFactory = null;
            settings.NavigationHandler = null;
            settings.EnableBrokenImagePlaceholders = false;
            settings.EnableTextSelectionRendering = false;
            // Lo que la revisión ya rechaza, apagado también aquí.
            settings.EnableSvgFonts = false;
            settings.EnableTextReferences = false;
            settings.EnableFilterBackgroundInputs = false;
            // <text> con las fuentes de SkiaFonts: las del sistema pueden no existir (nativo
            // NoDependencies), y entonces el texto saldría vacío y sin error.
            settings.TypefaceProviders = [Fonts];

            using var reader = XmlReader.Create(new MemoryStream(data, writable: false), SvgInspector.ReaderSettings());
            var picture = svg.Load(reader);
            if (picture is null)
            {
                check = new SvgImageCheck(SvgImageIssue.Unsupported, "reader", 0, 0);
                svg.Dispose();
                return null;
            }

            var size = picture.CullRect;
            if (!(size.Width > 0) || !(size.Height > 0)
                || !float.IsFinite(size.Width) || !float.IsFinite(size.Height)
                || size.Width > SvgImages.MaxDimension || size.Height > SvgImages.MaxDimension)
            {
                check = new SvgImageCheck(SvgImageIssue.InvalidSize, "size", 0, 0);
                svg.Dispose();
                return null;
            }

            check = new SvgImageCheck(SvgImageIssue.None, null, size.Width, size.Height);
            return svg;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // La librería lanza tipos muy distintos según lo que no entienda; ninguno aborta el documento.
            svg.Dispose();
            check = new SvgImageCheck(ex is XmlException ? SvgImageIssue.Malformed : SvgImageIssue.Unsupported, ex.GetType().Name, 0, 0);
            return null;
        }
    }

    /// <summary>
    /// Trama del SVG, lo más grande que quepa en <paramref name="maxWidth"/> × <paramref name="maxHeight"/>
    /// conservando su proporción, con fondo transparente. Null si no se puede dibujar.
    /// </summary>
    public static SKImage? Rasterize(byte[] data, int maxWidth, int maxHeight)
    {
        if (maxWidth <= 0 || maxHeight <= 0) return null;
        using var svg = Load(data, out var check);
        if (svg?.Picture is not { } picture) return null;

        var cull = picture.CullRect;
        var scale = Math.Min(maxWidth / check.Width, maxHeight / check.Height);
        var width = Math.Clamp((int)Math.Round(check.Width * scale), 1, maxWidth);
        var height = Math.Clamp((int)Math.Round(check.Height * scale), 1, maxHeight);

        using var surface = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        if (surface is null) return null;
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.Transparent);
        canvas.Scale(width / cull.Width, height / cull.Height);
        canvas.Translate(-cull.Left, -cull.Top);
        canvas.DrawPicture(picture);
        return surface.Snapshot();
    }

    /// <summary>
    /// Tipografías para el <c>&lt;text&gt;</c> del SVG, las mismas que usa el resto del documento
    /// (registradas → sistema → equivalente métrico). Son de <see cref="SkiaFonts"/> y están
    /// compartidas por todo el proceso: la librería no las libera.
    /// </summary>
    private sealed class SkiaFontsProvider : ITypefaceProvider
    {
        public SKTypeface? FromFamilyName(string fontFamily, SKFontStyleWeight fontWeight, SKFontStyleWidth fontWidth, SKFontStyleSlant fontStyle)
        {
            try
            {
                return SkiaFonts.Resolve(
                    FirstFamily(fontFamily),
                    fontWeight >= SKFontStyleWeight.SemiBold ? FontWeight.Bold : FontWeight.Normal,
                    fontStyle != SKFontStyleSlant.Upright ? FontStyleKind.Italic : FontStyleKind.Normal);
            }
            catch (InvalidOperationException)
            {
                // Ninguna fuente tiene glifos (host sin fuentes y sin registrar ninguna): sin texto.
                return null;
            }
        }

        /// <summary>La primera familia de una lista CSS (<c>'Arial', Helvetica, sans-serif</c>), sin comillas.</summary>
        private static string FirstFamily(string? families)
        {
            if (string.IsNullOrWhiteSpace(families)) return "sans-serif";
            var comma = families.IndexOf(',');
            var first = (comma >= 0 ? families[..comma] : families).Trim().Trim('"', '\'').Trim();
            return first.Length > 0 ? first : "sans-serif";
        }
    }
}
