namespace NetReporter.Core.Elements;

/// <summary>Cómo encajar una imagen en su <c>Bounds</c>.</summary>
public enum ImageFit
{
    /// <summary>Estira la imagen para llenar el rectángulo (puede deformar el aspect ratio).</summary>
    Fill,
    /// <summary>Encaja preservando aspect ratio; deja espacio si las proporciones no coinciden.</summary>
    Contain
}

/// <summary>
/// Imagen embebida en el reporte. Los bytes se transportan tal cual al renderer, que los decodifica.
/// <para>Formatos: PNG, JPEG, GIF, WebP, BMP e ICO (los códecs de Skia) en PDF, SVG por página y ESC/POS;
/// SVG (<c>image/svg+xml</c>) cuando la aplicación registra un decodificador
/// (<c>SvgImages.Register()</c>, paquete <c>NetReporter.Images.Svg</c>), que lo dibuja como trama.
/// El HTML embebe los bytes con su <see cref="MimeType"/> y los dibuja el navegador. El XLSX lleva lo que
/// lee ClosedXML (PNG, JPEG, GIF, BMP…) y pasa el resto por <c>XlsxRenderOptions.ImageConverter</c>.</para>
/// <para>Una imagen que un renderer no puede leer se omite en esa salida; nunca aborta el documento.</para>
/// </summary>
public sealed record ImageElement : ReportElement
{
    /// <summary>Bytes de la imagen ya codificada (PNG, JPEG, etc.).</summary>
    public required byte[] Data { get; init; }

    /// <summary>MIME type, ej. <c>image/png</c>. Default png. Es una pista: los renderers que decodifican
    /// miran los bytes, y el HTML lo escribe en el <c>data:</c> URI.</summary>
    public string MimeType { get; init; } = "image/png";

    public ImageFit Fit { get; init; } = ImageFit.Contain;
}
