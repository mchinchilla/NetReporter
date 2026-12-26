using NetReporter.Svg;
using SkiaSharp;
using RlRenderList = NetReporter.Core.RenderList.RenderList;

namespace NetReporter.Pdf;

/// <summary>
/// Renderer PDF. Escribe el documento con el backend PDF de Skia (<see cref="SKDocument"/>) y
/// dibuja cada página con <see cref="SkiaPagePainter"/>, el mismo pintor del SvgRenderer: vectorial,
/// con texto seleccionable y exactamente las fuentes con las que midió el LayoutEngine.
/// Las fuentes se embeben recortadas a los glifos usados (ver <see cref="PdfRendererOptions.SubsetFonts"/>).
/// </summary>
public sealed class PdfRenderer
{
    private readonly PdfRendererOptions _options;

    public PdfRenderer() : this(new PdfRendererOptions()) { }

    public PdfRenderer(PdfRendererOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options;
    }

    public byte[] Render(RlRenderList renderList) => Render(renderList, CancellationToken.None);

    /// <summary>
    /// Igual que <see cref="Render(RlRenderList)"/>, abortando con
    /// <see cref="OperationCanceledException"/> cuando se cancela <paramref name="cancellationToken"/>
    /// (se revisa por página).
    /// </summary>
    public byte[] Render(RlRenderList renderList, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(renderList);
        cancellationToken.ThrowIfCancellationRequested();
        var pageWidth = (float)renderList.Page.Size.Width;
        var pageHeight = (float)renderList.Page.Size.Height;

        using var fonts = _options.SubsetFonts
            ? FontSubsetPlan.Build(renderList, _options.ShareFontSubsets, cancellationToken)
            : FontSubsetPlan.Empty();
        // Fuentes, imágenes y pinturas compartidas por todas las páginas del documento. Compartir el
        // SKImage es lo que hace que Skia embeba una imagen repetida (logo del PageHeader) una vez.
        using var cache = new SkiaPaintCache();
        var batch = new TextBatch();

        // Partir de Default es obligatorio: trae EncodingQuality = 101 (imágenes sin pérdida) y
        // RasterDpi = 72. Un `new SKDocumentPdfMetadata()` los deja en 0 y Skia recomprime las
        // imágenes como JPEG de calidad mínima.
        var metadata = SKDocumentPdfMetadata.Default;
        metadata.Creator = "NetReporter";
        metadata.Producer = "NetReporter";
        // Skia writes the wall clock it is given and an offset of its own making (the host's, badly: see PdfDates):
        // it gets the instant in UTC, and the offset is rewritten as +00'00' once the document is done.
        var date = DateTime.SpecifyKind((_options.CreationDate ?? _options.TimeProvider.GetUtcNow()).UtcDateTime, DateTimeKind.Unspecified);
        metadata.Creation = metadata.Modified = date;

        using var output = new MemoryStream();
        using (var document = SKDocument.CreatePdf(output, metadata)
                              ?? throw new InvalidOperationException("SkiaSharp no pudo crear el documento PDF."))
        {
            foreach (var page in renderList.Pages)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var canvas = document.BeginPage(pageWidth, pageHeight);
                SkiaPagePainter.DrawBatched(canvas, page, cache, batch, fonts.Map);
                document.EndPage();
            }
            document.Close();
        }

        var pdf = output.ToArray();
        PdfDates.WriteUtcOffsets(pdf);
        return pdf;
    }
}
