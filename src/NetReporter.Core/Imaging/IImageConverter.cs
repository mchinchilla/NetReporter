namespace NetReporter.Core.Imaging;

/// <summary>
/// Convierte una imagen a PNG para las salidas que no leen su formato. El renderer XLSX lo recibe en
/// sus opciones y lo usa con las imágenes que ClosedXML no sabe leer (SVG, ICO…); sin él, esas
/// imágenes se omiten. <c>NetReporter.Svg</c> trae una implementación con SkiaSharp
/// (<c>SkiaImages.Converter</c>).
/// </summary>
public interface IImageConverter
{
    /// <summary>
    /// PNG de la imagen, o <c>null</c> si no se puede leer. Una imagen vectorial se rasteriza para
    /// caber en <paramref name="maxWidth"/> × <paramref name="maxHeight"/> píxeles conservando su
    /// proporción; una imagen de trama puede conservar sus propios píxeles.
    /// </summary>
    /// <param name="data">Bytes de la imagen tal como los trae el elemento.</param>
    /// <param name="mimeType">Tipo MIME declarado, si se conoce.</param>
    /// <param name="maxWidth">Ancho máximo de la trama, en píxeles.</param>
    /// <param name="maxHeight">Alto máximo de la trama, en píxeles.</param>
    byte[]? ToPng(byte[] data, string? mimeType, int maxWidth, int maxHeight);
}
