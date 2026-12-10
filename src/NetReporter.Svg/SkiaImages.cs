using NetReporter.Core.Imaging;
using SkiaSharp;

namespace NetReporter.Svg;

/// <summary>
/// Decodificador de un formato de imagen que Skia no trae (SVG…). Se registra con
/// <see cref="SkiaImages.RegisterDecoder"/>; el paquete <c>NetReporter.Images.Svg</c> trae el de SVG.
/// </summary>
public interface ISkiaImageDecoder
{
    /// <summary>
    /// Trama de la imagen, o <c>null</c> si los bytes no son de su formato o no se pueden leer. Una
    /// imagen vectorial se rasteriza para caber en <paramref name="maxWidth"/> × <paramref name="maxHeight"/>
    /// píxeles conservando su proporción. El llamador libera el <see cref="SKImage"/>.
    /// <para>
    /// Se llama una vez por imagen y documento, desde el hilo que lo renderiza; con varios documentos
    /// a la vez las llamadas son concurrentes, así que la implementación no debe guardar estado.
    /// </para>
    /// </summary>
    /// <param name="data">Bytes de la imagen tal como los trae el elemento.</param>
    /// <param name="mimeType">Tipo MIME declarado en el elemento, si lo hay (puede no ser cierto).</param>
    /// <param name="maxWidth">Ancho máximo de la trama, en píxeles.</param>
    /// <param name="maxHeight">Alto máximo de la trama, en píxeles.</param>
    SKImage? Decode(byte[] data, string? mimeType, int maxWidth, int maxHeight);
}

/// <summary>
/// Lectura de imágenes para el PDF, la página SVG, ESC/POS y el conversor a PNG del XLSX: primero
/// los códecs de Skia (PNG, JPEG, GIF, WebP, BMP, ICO…) y, si no la reconocen, los
/// <see cref="ISkiaImageDecoder"/> registrados (SVG con <c>NetReporter.Images.Svg</c>). Una imagen
/// que nadie sabe leer se omite; nunca aborta el documento.
/// </summary>
public static class SkiaImages
{
    /// <summary>Resolución, respecto a la caja del elemento, a la que se rasteriza una imagen vectorial.</summary>
    public const int RasterDpi = 300;

    /// <summary>Lado mayor máximo, en píxeles, de la trama de una imagen vectorial.</summary>
    public const int MaxRasterSide = 2048;

    // Copy-on-write: se registra al arrancar y se lee en cada documento, sin candado en la lectura.
    private static ISkiaImageDecoder[] _decoders = [];
    private static readonly Lock Gate = new();

    /// <summary>
    /// Registra un decodificador para todo el proceso. Llamar al arrancar, antes del primer render;
    /// registrar dos veces la misma instancia no hace nada. Se consultan en orden de registro, y solo
    /// con las imágenes que Skia no decodifica.
    /// </summary>
    public static void RegisterDecoder(ISkiaImageDecoder decoder)
    {
        ArgumentNullException.ThrowIfNull(decoder);
        lock (Gate)
        {
            if (Array.IndexOf(_decoders, decoder) >= 0) return;
            _decoders = [.. _decoders, decoder];
        }
    }

    /// <summary>
    /// Conversor a PNG para <c>XlsxRenderOptions.ImageConverter</c>: pasa a PNG lo que Skia o un
    /// decodificador registrado saben leer y ClosedXML no (ICO, SVG…).
    /// </summary>
    public static IImageConverter Converter { get; } = new PngConverter();

    /// <summary>Quita todos los decodificadores (tests).</summary>
    internal static void ResetDecoders()
    {
        lock (Gate) _decoders = [];
    }

    /// <summary>
    /// Caja en píxeles para rasterizar una imagen vectorial que se dibuja en <paramref name="width"/> ×
    /// <paramref name="height"/> puntos: <see cref="RasterDpi"/>, con el lado mayor acotado a
    /// <see cref="MaxRasterSide"/>. Sin caja conocida, el máximo.
    /// </summary>
    internal static (int Width, int Height) RasterBox(double width, double height)
    {
        if (!(width > 0) || !(height > 0) || double.IsInfinity(width) || double.IsInfinity(height))
            return (MaxRasterSide, MaxRasterSide);
        return CapBox(width * RasterDpi / 72.0, height * RasterDpi / 72.0);
    }

    /// <summary>La caja pedida, reducida en proporción hasta que su lado mayor quepa en <see cref="MaxRasterSide"/>.</summary>
    internal static (int Width, int Height) CapBox(double width, double height)
    {
        width = Math.Max(1, width);
        height = Math.Max(1, height);
        var scale = Math.Min(1.0, MaxRasterSide / Math.Max(width, height));
        return (Math.Max(1, (int)Math.Round(width * scale)), Math.Max(1, (int)Math.Round(height * scale)));
    }

    /// <summary>
    /// Trama de un decodificador registrado para los bytes que Skia no leyó, o null. Un decodificador
    /// que lanza cuenta como «no la reconozco»: la imagen se omite.
    /// </summary>
    internal static SKImage? DecodeWithRegistered(byte[] data, string? mimeType, int maxWidth, int maxHeight)
    {
        foreach (var decoder in Volatile.Read(ref _decoders))
        {
            try
            {
                var image = decoder.Decode(data, mimeType, maxWidth, maxHeight);
                if (image is null) continue;
                if (image.Width > 0 && image.Height > 0) return image;
                image.Dispose();
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // Sigue con el siguiente decodificador.
            }
        }
        return null;
    }

    /// <summary>PNG de <paramref name="image"/> (sin pérdida).</summary>
    internal static byte[]? EncodePng(SKImage image)
    {
        using var encoded = image.Encode(SKEncodedImageFormat.Png, 100);
        return encoded?.ToArray();
    }

    private sealed class PngConverter : IImageConverter
    {
        public byte[]? ToPng(byte[] data, string? mimeType, int maxWidth, int maxHeight)
        {
            if (data is not { Length: > 0 }) return null;
            try
            {
                using var image = SKImage.FromEncodedData(data);
                if (image is not null) return EncodePng(image);
                var (width, height) = CapBox(maxWidth, maxHeight);
                using var decoded = DecodeWithRegistered(data, mimeType, width, height);
                return decoded is null ? null : EncodePng(decoded);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                return null;
            }
        }
    }
}
