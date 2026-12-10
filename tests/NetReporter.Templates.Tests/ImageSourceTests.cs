using NetReporter.Core.Elements;

namespace NetReporter.Templates.Tests;

/// <summary>
/// El tipo MIME con el que el cargador YAML etiqueta una imagen. El renderer HTML lo escribe tal
/// cual en el <c>data:</c> URI, así que un SVG leído de un archivo tiene que salir como SVG.
/// </summary>
public sealed class ImageSourceTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("nr-image-source-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private static ImageElement? LoadImage(string source)
    {
        var report = YamlReportLoader.Parse($$"""
            name: Imagen
            page: { size: Letter }
            styles:
              Default: { fontFamily: Helvetica, fontSize: 10 }
            bands:
              - kind: ReportHeader
                height: 40
                elements:
                  - type: image
                    bounds: { x: 0, y: 0, width: 120, height: 30 }
                    source: "{{source}}"
            """).Bind("{}");
        return report.Bands.SelectMany(b => b.Elements).OfType<ImageElement>().SingleOrDefault();
    }

    [Theory]
    [InlineData("logo.svg", "image/svg+xml")]
    [InlineData("LOGO.SVG", "image/svg+xml")]
    [InlineData("favicon.ico", "image/x-icon")]
    [InlineData("logo.png", "image/png")]
    [InlineData("foto.jpeg", "image/jpeg")]
    public void FilePath_MimeTypeComesFromTheExtension(string fileName, string expected)
    {
        var path = Path.Combine(_dir, fileName);
        File.WriteAllBytes(path, "<svg xmlns=\"http://www.w3.org/2000/svg\"/>"u8.ToArray());

        var image = LoadImage(path.Replace('\\', '/'));

        Assert.NotNull(image);
        Assert.Equal(expected, image.MimeType);
    }

    [Fact]
    public void DataUri_KeepsItsDeclaredMimeType()
    {
        var image = LoadImage("data:image/svg+xml;base64," + Convert.ToBase64String("<svg xmlns=\"http://www.w3.org/2000/svg\"/>"u8.ToArray()));

        Assert.NotNull(image);
        Assert.Equal("image/svg+xml", image.MimeType);
    }
}
