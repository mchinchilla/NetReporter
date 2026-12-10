using System.Text;
using ClosedXML.Excel;
using NetReporter.Core.Bands;
using NetReporter.Core.Definition;
using NetReporter.Core.Elements;
using NetReporter.Core.Expressions;
using NetReporter.Core.Imaging;
using NetReporter.Core.Primitives;
using NetReporter.Core.Styles;

namespace NetReporter.Xlsx.Tests;

/// <summary>
/// Imágenes en el XLSX: una que ClosedXML no sabe leer nunca aborta el libro (se salta, o pasa por
/// el <see cref="IImageConverter"/> de las opciones), y el tamaño respeta <see cref="ImageFit"/>.
/// </summary>
public sealed class XlsxImageTests
{
    // PNG rojo de 20×10 px (este proyecto no referencia Skia).
    private static readonly byte[] Png20x10 = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAABQAAAAKCAYAAAC0VX7mAAAAAXNSR0IArs4c6QAAAARnQU1BAACxjwv8YQUAAAAJcEhZcwAADsMAAA7DAcdvqGQAAAAc" +
        "SURBVDhPYzjDwPCfmpgBXYBSPGog5XjUQMoxADcXZqhdZB7HAAAAAElFTkSuQmCC");

    private static readonly byte[] Svg = Encoding.UTF8.GetBytes(
        "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 20 10\" width=\"20\" height=\"10\"><rect width=\"20\" height=\"10\" fill=\"#c00\"/></svg>");

    private static readonly byte[] Garbage = Encoding.UTF8.GetBytes("esto no es una imagen");

    private static ReportDefinition ReportWith(ImageElement image) => new()
    {
        Name = "Test",
        Page = PageSetup.Letter,
        Styles = new StyleSheetBuilder().Add("Default", s => s.FontFamily("Helvetica").FontSize(10)).Build(),
        Bands =
        [
            new ReportHeaderBand
            {
                Height = 120,
                Elements =
                [
                    image,
                    new TextElement { Bounds = new Rect(0, 100, 200, 20), Content = Expr.Str("Después del logo"), Style = new StyleRef("Default") }
                ]
            }
        ]
    };

    private static ImageElement Image(byte[] data, string mime, ImageFit fit = ImageFit.Contain, double width = 144, double height = 72) => new()
    {
        Bounds = new Rect(0, 0, width, height),
        Data = data,
        MimeType = mime,
        Fit = fit,
        Style = new StyleRef("Default")
    };

    private static IXLWorksheet Open(byte[] xlsx) => new XLWorkbook(new MemoryStream(xlsx)).Worksheet(1);

    private sealed class FakeConverter(Func<byte[], byte[]?> convert) : IImageConverter
    {
        public List<(byte[] Data, string? Mime, int MaxWidth, int MaxHeight)> Calls { get; } = [];

        public byte[]? ToPng(byte[] data, string? mimeType, int maxWidth, int maxHeight)
        {
            Calls.Add((data, mimeType, maxWidth, maxHeight));
            return convert(data);
        }
    }

    [Theory]
    [InlineData("garbage")]
    [InlineData("svg")]
    public void Render_ImageThatCannotBeRead_IsSkippedAndTheWorkbookIsComplete(string kind)
    {
        // Antes: ws.AddPicture lanzaba «Unable to determine the format of the image» y se perdía el libro entero.
        var data = kind == "svg" ? Svg : Garbage;
        var report = ReportWith(Image(data, kind == "svg" ? "image/svg+xml" : "image/png"));

        var ws = Open(new XlsxRenderer().Render(report));

        Assert.Empty(ws.Pictures);
        // Sin imagen no se reservan filas: el texto queda en la primera.
        Assert.Equal("Después del logo", ws.Cell(1, 1).GetString());
    }

    [Fact]
    public void Render_ImageClosedXmlCannotRead_IsEmbeddedThroughTheConverter()
    {
        var converter = new FakeConverter(_ => Png20x10);
        var report = ReportWith(Image(Svg, "image/svg+xml"));

        var ws = Open(new XlsxRenderer().Render(report, new XlsxRenderOptions { ImageConverter = converter }));

        Assert.Single(ws.Pictures);
        var call = Assert.Single(converter.Calls);
        Assert.Same(Svg, call.Data);
        Assert.Equal("image/svg+xml", call.Mime);
        // 144×72 pt a 300 dpi.
        Assert.Equal((600, 300), (call.MaxWidth, call.MaxHeight));
    }

    [Theory]
    [InlineData("null")]
    [InlineData("throws")]
    [InlineData("garbage")]
    public void Render_ConverterThatFails_SkipsTheImage(string failure)
    {
        var converter = new FakeConverter(_ => failure switch
        {
            "null" => null,
            "throws" => throw new InvalidOperationException("no se pudo convertir"),
            _ => Garbage
        });
        var report = ReportWith(Image(Svg, "image/svg+xml"));

        var ws = Open(new XlsxRenderer().Render(report, new XlsxRenderOptions { ImageConverter = converter }));

        Assert.Empty(ws.Pictures);
        Assert.Equal("Después del logo", ws.Cell(1, 1).GetString());
    }

    [Fact]
    public void Render_ImageClosedXmlReads_DoesNotGoThroughTheConverter()
    {
        var converter = new FakeConverter(_ => throw new InvalidOperationException("no debería llamarse"));
        var report = ReportWith(Image(Png20x10, "image/png"));

        var ws = Open(new XlsxRenderer().Render(report, new XlsxRenderOptions { ImageConverter = converter }));

        Assert.Single(ws.Pictures);
        Assert.Empty(converter.Calls);
    }

    [Fact]
    public void Render_ContainImage_KeepsItsAspectRatioInsideTheBounds()
    {
        // Imagen 2:1 en una caja de 100×100 pt (133×133 px): antes se estiraba a la caja entera.
        var report = ReportWith(Image(Png20x10, "image/png", ImageFit.Contain, width: 100, height: 100));

        var picture = Assert.Single(Open(new XlsxRenderer().Render(report)).Pictures);

        Assert.Equal((133, 67), (picture.Width, picture.Height));
    }

    [Fact]
    public void Render_FillImage_TakesTheWholeBounds()
    {
        var report = ReportWith(Image(Png20x10, "image/png", ImageFit.Fill, width: 100, height: 100));

        var picture = Assert.Single(Open(new XlsxRenderer().Render(report)).Pictures);

        Assert.Equal((133, 133), (picture.Width, picture.Height));
    }
}
