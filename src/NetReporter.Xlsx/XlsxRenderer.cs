using ClosedXML.Excel;
using NetReporter.Core.Bands;
using NetReporter.Core.Definition;
using NetReporter.Core.Elements;
using NetReporter.Core.Styles;

namespace NetReporter.Xlsx;

/// <summary>
/// Renderer XLSX semántico. Consume <see cref="ReportDefinition"/> directamente
/// (NO el RenderList): los <see cref="TextElement"/>s se vuelven celdas y los
/// <see cref="TableElement{TRow}"/> se vuelven rangos de Excel reales — editables,
/// filtrables, sortables. Los <see cref="ChartElement"/> se exportan como su tabla de datos
/// (categoría + una columna por serie). Elementos puramente decorativos (Line/Rectangle/Barcode)
/// se omiten ya que XLSX no es un formato de layout absoluto. Las imágenes se insertan como
/// imágenes del libro; la que ClosedXML no lee (SVG, ICO) pasa por
/// <see cref="XlsxRenderOptions.ImageConverter"/> y, si no lo hay o no puede, se omite:
/// una imagen nunca aborta el libro.
/// </summary>
public sealed class XlsxRenderer
{
    public byte[] Render(ReportDefinition report, XlsxRenderOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(report);
        options ??= new XlsxRenderOptions();

        using var workbook = new XLWorkbook();
        var sheetName = SanitizeSheetName(options.WorksheetName ?? report.Name);
        var ws = workbook.Worksheets.Add(sheetName);

        var ctx = new XlsxEvaluationContext { Culture = report.Culture };
        var cursor = new RowCursor();

        foreach (var band in report.Bands)
        {
            if (band.Visible is { } v && !v.Evaluate(ctx)) continue;
            EmitBand(band, ws, report, ctx, cursor, options);
        }

        ApplyPageSetup(ws, report);

        ws.Columns().AdjustToContents();

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static void EmitBand(
        Band band,
        IXLWorksheet ws,
        ReportDefinition report,
        XlsxEvaluationContext ctx,
        RowCursor cursor,
        XlsxRenderOptions options)
    {
        foreach (var element in band.Elements)
        {
            if (element.Visible is { } v && !v.Evaluate(ctx)) continue;
            EmitElement(element, ws, report, ctx, cursor, options);
        }
    }

    private static void EmitElement(
        ReportElement element,
        IXLWorksheet ws,
        ReportDefinition report,
        XlsxEvaluationContext ctx,
        RowCursor cursor,
        XlsxRenderOptions options)
    {
        if (element is TextElement text)
        {
            EmitText(text, ws, report, ctx, cursor);
            return;
        }

        if (XlsxTableEmitter.IsTable(element))
        {
            var startRow = cursor.AdvanceRow(); // header row
            var lastRow = XlsxTableEmitter.EmitAt(element, startRow, ws, report, ctx, options);
            cursor.JumpTo(lastRow);
            cursor.BlankRow();
            return;
        }

        if (element is ImageElement image)
        {
            EmitImage(image, ws, cursor, options);
            return;
        }

        if (element is ChartElement chart)
        {
            EmitChart(chart, ws, report, cursor, options);
            return;
        }

        // Line / Rectangle / Barcode: omitidos — son ornamentos visuales sin equivalente semántico
        // en una hoja de cálculo. (Un código de barras como rectángulos individuales no tendría
        // utilidad en Excel.)
    }

    /// <summary>Resolución a la que se pide la trama de una imagen que hay que convertir (SVG…).</summary>
    private const double ConvertedImageDpi = 300;

    private static void EmitImage(ImageElement image, IXLWorksheet ws, RowCursor cursor, XlsxRenderOptions options)
    {
        // Una imagen que no se puede leer se omite: nunca se pierde el libro por un logo.
        var picture = AddPicture(ws, image, options);
        if (picture is null) return;

        var anchorRow = cursor.AdvanceRow();
        picture.MoveTo(ws.Cell(anchorRow, 1));
        // Move (no MoveAndSize) permite cambiar el tamaño después del MoveTo.
        picture.Placement = ClosedXML.Excel.Drawings.XLPicturePlacement.Move;

        // Bounds están en puntos. ClosedXML usa pixels @ 96dpi: 1pt = 96/72 px.
        const double PtToPx = 96.0 / 72.0;
        var widthPx  = image.Bounds.Width  * PtToPx;
        var heightPx = image.Bounds.Height * PtToPx;
        if (image.Fit == ImageFit.Contain && picture.OriginalWidth > 0 && picture.OriginalHeight > 0)
        {
            // La mayor caja con la proporción de la imagen (como PageGeometry.ImageTarget en PDF/SVG),
            // anclada a la celda: en una hoja no hay con qué centrarla.
            var scale = Math.Min(widthPx / picture.OriginalWidth, heightPx / picture.OriginalHeight);
            widthPx = picture.OriginalWidth * scale;
            heightPx = picture.OriginalHeight * scale;
        }
        var w = (int)Math.Round(widthPx);
        var h = (int)Math.Round(heightPx);
        if (w > 0 && h > 0)
            picture.WithSize(w, h);

        // Reservar filas para que el cursor no escriba encima de la imagen.
        // Default row height en Excel ≈ 15 pt → ceil(image.height / 15) filas.
        var rowsNeeded = Math.Max(1, (int)Math.Ceiling(image.Bounds.Height / 15.0));
        cursor.AdvanceRows(rowsNeeded - 1); // ya tomamos 1 con AdvanceRow.
    }

    /// <summary>
    /// Agrega la imagen a la hoja: tal cual si ClosedXML la lee; si no, convertida a PNG por
    /// <see cref="XlsxRenderOptions.ImageConverter"/>. Devuelve null cuando ninguna de las dos funciona.
    /// </summary>
    private static ClosedXML.Excel.Drawings.IXLPicture? AddPicture(IXLWorksheet ws, ImageElement image, XlsxRenderOptions options)
    {
        if (image.Data is not { Length: > 0 } data) return null;
        if (TryAddPicture(ws, data) is { } direct) return direct;
        if (options.ImageConverter is not { } converter) return null;

        byte[]? png;
        try
        {
            var maxWidth  = Math.Max(1, (int)Math.Round(image.Bounds.Width  * ConvertedImageDpi / 72.0));
            var maxHeight = Math.Max(1, (int)Math.Round(image.Bounds.Height * ConvertedImageDpi / 72.0));
            png = converter.ToPng(data, image.MimeType, maxWidth, maxHeight);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
        return png is { Length: > 0 } ? TryAddPicture(ws, png) : null;
    }

    private static ClosedXML.Excel.Drawings.IXLPicture? TryAddPicture(IXLWorksheet ws, byte[] data)
    {
        try
        {
            using var stream = new MemoryStream(data);
            return ws.AddPicture(stream);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // ClosedXML lanza ArgumentException con los formatos que no reconoce (SVG, ICO…).
            return null;
        }
    }

    /// <summary>
    /// Un chart no tiene equivalente de celda útil como dibujo, pero sus datos sí: se emiten como
    /// una tabla (título opcional + categoría + una columna por serie), que en Excel se puede graficar.
    /// La cabecera de la categoría es <see cref="ChartElement.CategoryLabel"/> (si no hay, <c>Category</c>).
    /// </summary>
    private static void EmitChart(
        ChartElement chart,
        IXLWorksheet ws,
        ReportDefinition report,
        RowCursor cursor,
        XlsxRenderOptions options)
    {
        var baseStyle = report.Styles.Resolve(chart.Style);
        var headerStyle = baseStyle with { Weight = FontWeight.Bold, Background = NetReporter.Core.Primitives.Color.Transparent };

        if (!string.IsNullOrWhiteSpace(chart.Title))
        {
            var titleCell = ws.Cell(cursor.AdvanceRow(), 1);
            titleCell.Value = chart.Title;
            XlsxStyleApplier.Apply(titleCell.Style, headerStyle);
        }

        var series = chart.Kind is ChartKind.Pie or ChartKind.Donut
            ? chart.Series.Take(1).ToList()
            : chart.Series.ToList();
        if (series.Count == 0 || chart.Categories.Count == 0) return;

        var headerRow = cursor.AdvanceRow();
        ws.Cell(headerRow, 1).Value = string.IsNullOrWhiteSpace(chart.CategoryLabel) ? "Category" : chart.CategoryLabel;
        XlsxStyleApplier.Apply(ws.Cell(headerRow, 1).Style, headerStyle);
        for (var s = 0; s < series.Count; s++)
        {
            var cell = ws.Cell(headerRow, s + 2);
            cell.Value = series[s].Name;
            XlsxStyleApplier.Apply(cell.Style, headerStyle with { TextAlign = TextAlignment.Right });
        }

        for (var c = 0; c < chart.Categories.Count; c++)
        {
            var row = cursor.AdvanceRow();
            ws.Cell(row, 1).Value = chart.Categories[c];
            XlsxStyleApplier.Apply(ws.Cell(row, 1).Style, baseStyle);
            for (var s = 0; s < series.Count; s++)
            {
                var cell = ws.Cell(row, s + 2);
                var value = c < series[s].Values.Count ? series[s].Values[c] : null;
                XlsxStyleApplier.Apply(cell.Style, baseStyle with { TextAlign = TextAlignment.Right });
                XlsxValueWriter.Write(cell, value, chart.ValueFormat, report.Culture);
            }
        }

        var lastRow = headerRow + chart.Categories.Count;
        if (options.EmitNativeTables)
            ws.Range(headerRow, 1, lastRow, series.Count + 1).CreateTable($"C_{headerRow}");
        cursor.BlankRow();
    }

    private static void EmitText(
        TextElement text,
        IXLWorksheet ws,
        ReportDefinition report,
        XlsxEvaluationContext ctx,
        RowCursor cursor)
    {
        var content = text.Content.Evaluate(ctx);
        var style = text.StyleSelector?.Evaluate(ctx) is { } dynamicName
                    && !string.IsNullOrWhiteSpace(dynamicName) && report.Styles.Contains(dynamicName.Trim())
            ? report.Styles.Resolve(new StyleRef(dynamicName.Trim()))
            : report.Styles.Resolve(text.Style);

        var row = cursor.AdvanceRow();
        var cell = ws.Cell(row, 1);
        cell.Value = content;
        XlsxStyleApplier.Apply(cell.Style, style);
    }

    private static void ApplyPageSetup(IXLWorksheet ws, ReportDefinition report)
    {
        var page = report.Page;

        ws.PageSetup.PaperSize = MapPaperSize(page);
        ws.PageSetup.PageOrientation = page.Size.Width > page.Size.Height
            ? XLPageOrientation.Landscape
            : XLPageOrientation.Portrait;

        // Convertir puntos a pulgadas (1 in = 72 pt) — ClosedXML usa pulgadas.
        ws.PageSetup.Margins.Top    = page.Margins.Top    / 72.0;
        ws.PageSetup.Margins.Bottom = page.Margins.Bottom / 72.0;
        ws.PageSetup.Margins.Left   = page.Margins.Left   / 72.0;
        ws.PageSetup.Margins.Right  = page.Margins.Right  / 72.0;
    }

    private static XLPaperSize MapPaperSize(NetReporter.Core.Primitives.PageSetup page)
    {
        // Tolerancia de 1pt para floating-point al matchear.
        var w = page.Size.Width;
        var h = page.Size.Height;
        bool Matches(double a, double b) => (Math.Abs(w - a) < 1 && Math.Abs(h - b) < 1)
                                         || (Math.Abs(w - b) < 1 && Math.Abs(h - a) < 1);

        if (Matches(612, 792))    return XLPaperSize.LetterPaper;
        if (Matches(612, 1008))   return XLPaperSize.LegalPaper;
        if (Matches(792, 1224))   return XLPaperSize.TabloidPaper;
        if (Matches(522, 756))    return XLPaperSize.ExecutivePaper;
        if (Matches(396, 612))    return XLPaperSize.StatementPaper;
        if (Matches(842, 1191))   return XLPaperSize.A3Paper;
        if (Matches(595, 842))    return XLPaperSize.A4Paper;
        if (Matches(420, 595))    return XLPaperSize.A5Paper;
        if (Matches(708, 1000))   return XLPaperSize.B4Paper;
        if (Matches(499, 708))    return XLPaperSize.B5Paper;
        return XLPaperSize.LetterPaper;
    }

    /// <summary>
    /// Sanitiza el nombre de la worksheet — Excel exige ≤31 chars y prohibe <c>: / \ ? * [ ]</c>.
    /// </summary>
    private static string SanitizeSheetName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "Report";
        var clean = new string(name.Select(c => c switch
        {
            ':' or '/' or '\\' or '?' or '*' or '[' or ']' => '_',
            _ => c
        }).ToArray()).Trim();
        if (clean.Length > 31) clean = clean[..31];
        return string.IsNullOrEmpty(clean) ? "Report" : clean;
    }

    /// <summary>Tracker de la fila actual de escritura. Avanza linealmente conforme se emiten elementos.</summary>
    private sealed class RowCursor
    {
        private int _row;

        /// <summary>Reserva una fila y devuelve su índice 1-based.</summary>
        public int AdvanceRow() => ++_row;

        /// <summary>Reserva <paramref name="count"/> filas y devuelve la primera 1-based.</summary>
        public int AdvanceRows(int count)
        {
            var start = _row + 1;
            _row += count;
            return start;
        }

        /// <summary>Inserta una fila en blanco como separador.</summary>
        public void BlankRow() => _row++;

        /// <summary>Sincroniza el cursor a una fila específica (1-based).</summary>
        public void JumpTo(int row) { if (row > _row) _row = row; }
    }
}
