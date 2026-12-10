using System.Text;
using NetReporter.Svg;

namespace NetReporter.Images.Svg.Tests;

// El registro de decodificadores y el de fuentes son globales al proceso: se hacen una vez para
// toda la colección, que corre sin paralelismo (como hace una aplicación al arrancar).
[CollectionDefinition(nameof(SvgCollection), DisableParallelization = true)]
public sealed class SvgCollection : ICollectionFixture<SvgFixture>;

public sealed class SvgFixture
{
    public SvgFixture()
    {
        SkiaFonts.RegisterFont(Path.Combine(AppContext.BaseDirectory, "Fonts", "Lato-Regular.ttf"));
        SvgImages.Register();
    }
}

/// <summary>Documentos SVG de prueba.</summary>
internal static class Samples
{
    public static byte[] Bytes(string svg) => Encoding.UTF8.GetBytes(svg);

    /// <summary>Envuelve el cuerpo en un <c>&lt;svg&gt;</c> de 100×100 con los espacios de nombres habituales.</summary>
    public static byte[] Wrap(string body) => Bytes(
        "<svg xmlns=\"http://www.w3.org/2000/svg\" xmlns:xlink=\"http://www.w3.org/1999/xlink\" viewBox=\"0 0 100 100\" width=\"100\" height=\"100\">"
        + body + "</svg>");

    /// <summary>
    /// Logo 2:1 con lo que suelen traer los de verdad: clases en <c>&lt;style&gt;</c> (Illustrator),
    /// degradado, <c>clipPath</c> y <c>&lt;use&gt;</c>.
    /// </summary>
    public const string LogoSvg = """
        <svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" viewBox="0 0 200 100" width="200" height="100">
          <defs>
            <style>.st0{fill:#0057b8}.st1{fill:none;stroke:#ff6600;stroke-width:4}</style>
            <linearGradient id="g" x1="0" x2="1"><stop offset="0" stop-color="#00a651"/><stop offset="1" stop-color="#ffd200"/></linearGradient>
            <clipPath id="c"><circle cx="150" cy="25" r="20"/></clipPath>
            <rect id="r" width="20" height="20"/>
          </defs>
          <rect class="st0" x="0" y="0" width="50" height="50"/>
          <rect fill="url(#g)" x="50" y="0" width="50" height="50"/>
          <path class="st1" d="M10 75 L90 75"/>
          <rect fill="#cc0000" x="100" y="0" width="100" height="50" clip-path="url(#c)"/>
          <use xlink:href="#r" x="120" y="60" fill="#800080"/>
        </svg>
        """;

    public static byte[] Logo() => Bytes(LogoSvg);

    /// <summary>Rectángulo negro que llena un lienzo 2:1: fácil de encontrar en una trama de 1 bit.</summary>
    public static byte[] BlackBox() => Bytes(
        "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 20 10\" width=\"20\" height=\"10\"><rect width=\"20\" height=\"10\" fill=\"#000\"/></svg>");

    /// <summary>PNG rojo de 8×8 como <c>data:</c> URI, para un <c>&lt;image&gt;</c> incrustado.</summary>
    public static string RedPngDataUri()
    {
        using var bitmap = new SkiaSharp.SKBitmap(8, 8, SkiaSharp.SKColorType.Rgba8888, SkiaSharp.SKAlphaType.Opaque);
        bitmap.Erase(new SkiaSharp.SKColor(255, 0, 0));
        using var image = SkiaSharp.SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
        return "data:image/png;base64," + Convert.ToBase64String(data.ToArray());
    }
}
