using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using NetReporter.Core.Primitives;
using NetReporter.Core.RenderList;
using NetReporter.Pdf;
using NetReporter.Svg;
using SkiaSharp;
using RlRenderList = NetReporter.Core.RenderList.RenderList;

namespace NetReporter.Images.Svg.Tests;

/// <summary>
/// El SVG lo sube un usuario: es entrada no confiable. Uno que referencia algo externo, trae
/// contenido activo o es desproporcionado se rechaza antes de llegar al lector — la imagen se salta,
/// el documento sale completo, no se hace ninguna petición y no se queda colgado.
/// </summary>
[Collection(nameof(SvgCollection))]
public sealed class SvgImageSafetyTests : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly List<string> _requests = [];
    private readonly CancellationTokenSource _stop = new();
    private readonly int _port;

    public SvgImageSafetyTests()
    {
        // Un servidor local que apunta cada conexión: si el lector pidiera algo, quedaría registrado.
        _listener.Start();
        _port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _ = Task.Run(async () =>
        {
            try
            {
                while (!_stop.IsCancellationRequested)
                {
                    using var client = await _listener.AcceptTcpClientAsync(_stop.Token);
                    await using var stream = client.GetStream();
                    var buffer = new byte[1024];
                    var read = await stream.ReadAsync(buffer, _stop.Token);
                    lock (_requests) _requests.Add(Encoding.ASCII.GetString(buffer, 0, read).Split('\r')[0]);
                    await stream.WriteAsync("HTTP/1.1 404 Not Found\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"u8.ToArray(), _stop.Token);
                }
            }
            catch (OperationCanceledException) { }
            catch (ObjectDisposedException) { }
            catch (SocketException) { }
        });
    }

    public void Dispose()
    {
        _stop.Cancel();
        _listener.Stop();
        _stop.Dispose();
    }

    private string Url(string path) => $"http://127.0.0.1:{_port}/{path}";

    private void AssertNoRequests()
    {
        Thread.Sleep(100);
        lock (_requests) Assert.True(_requests.Count == 0, "El lector hizo peticiones: " + string.Join(" | ", _requests));
    }

    private static string Nested(int levels, int fanOut, Func<int, string> reference)
    {
        var sb = new StringBuilder("<defs><rect id=\"l0\" width=\"1\" height=\"1\"/>");
        for (var level = 1; level <= levels; level++)
        {
            sb.Append($"<g id=\"l{level}\">");
            for (var k = 0; k < fanOut; k++) sb.Append(reference(level - 1));
            sb.Append("</g>");
        }
        return sb.Append("</defs>").Append(reference(levels)).ToString();
    }

    /// <summary>Máscaras que se referencian en cadena: pocos bytes, coste exponencial.</summary>
    private static string NestedMasks(int levels, int fanOut)
    {
        var sb = new StringBuilder("<defs><mask id=\"m0\"><rect width=\"1\" height=\"1\" fill=\"#fff\"/></mask>");
        for (var level = 1; level <= levels; level++)
        {
            sb.Append($"<mask id=\"m{level}\">");
            for (var k = 0; k < fanOut; k++) sb.Append($"<rect width=\"1\" height=\"1\" fill=\"#fff\" mask=\"url(#m{level - 1})\"/>");
            sb.Append("</mask>");
        }
        return sb.Append($"</defs><rect width=\"1\" height=\"1\" mask=\"url(#m{levels})\"/>").ToString();
    }

    /// <summary>Cadena de <paramref name="levels"/> definiciones en la que cada una referencia a la anterior.</summary>
    private static string Chain(int levels, string first, Func<int, string> link, Func<int, string> last, bool backwards = false)
    {
        var links = Enumerable.Range(1, levels).Select(link);
        return "<defs>" + (backwards ? string.Concat(links.Reverse()) + first : first + string.Concat(links)) + "</defs>" + last(levels);
    }

    private static string UseChain(int levels, bool backwards = false) => Chain(levels,
        "<g id=\"l0\"><rect width=\"100\" height=\"100\" fill=\"#f00\"/></g>",
        i => $"<g id=\"l{i}\"><use xlink:href=\"#l{i - 1}\"/></g>",
        i => $"<use xlink:href=\"#l{i}\"/>", backwards);

    /// <summary>Bomba de <c>&lt;use&gt;</c> con cada nivel definido dos veces: uno vacío y otro que se multiplica.</summary>
    private static string DuplicateIdBomb(bool emptyFirst)
    {
        var sb = new StringBuilder("<defs><rect id=\"l0\" width=\"1\" height=\"1\"/>");
        for (var level = 1; level <= 10; level++)
        {
            var empty = $"<g id=\"l{level}\"/>";
            var full = $"<g id=\"l{level}\">" + string.Concat(Enumerable.Repeat($"<use xlink:href=\"#l{level - 1}\"/>", 10)) + "</g>";
            sb.Append(emptyFirst ? empty + full : full + empty);
        }
        return sb.Append("</defs><use xlink:href=\"#l10\"/>").ToString();
    }

    private const string HeavyMarker = "<marker id=\"k\" markerWidth=\"4\" markerHeight=\"4\">"
                                       + "<circle r=\"2\"/><circle r=\"2\"/><circle r=\"2\"/><circle r=\"2\"/><circle r=\"2\"/><circle r=\"2\"/><circle r=\"2\"/><circle r=\"2\"/></marker>";

    private static string ManyPoints(int pairs) => string.Concat(Enumerable.Repeat("1,1 9,9 ", pairs));

    private byte[] Rejected(string name) => name switch
    {
        // --- referencias externas ---
        "image-http" => Samples.Wrap($"<image width=\"50\" height=\"50\" xlink:href=\"{Url("img.png")}\"/>"),
        "image-href-http" => Samples.Wrap($"<image width=\"50\" height=\"50\" href=\"{Url("img.png")}\"/>"),
        "image-https" => Samples.Wrap("<image width=\"50\" height=\"50\" href=\"https://example.invalid/img.png\"/>"),
        "image-protocol-relative" => Samples.Wrap("<image width=\"50\" height=\"50\" href=\"//example.invalid/img.png\"/>"),
        "image-file" => Samples.Wrap("<image width=\"50\" height=\"50\" xlink:href=\"file:///etc/passwd\"/>"),
        "image-relative-path" => Samples.Wrap("<image width=\"50\" height=\"50\" xlink:href=\"logo.png\"/>"),
        "image-svg-data-uri" => Samples.Wrap("<image width=\"50\" height=\"50\" href=\"data:image/svg+xml;base64,"
                                             + Convert.ToBase64String(Samples.Logo()) + "\"/>"),
        "image-data-uri-that-is-not-an-image" => Samples.Wrap("<image width=\"50\" height=\"50\" href=\"data:image/png;base64,"
                                                              + Convert.ToBase64String(Samples.Logo()) + "\"/>"),
        "use-http" => Samples.Wrap($"<use xlink:href=\"{Url("ext.svg#a")}\"/>"),
        "css-import" => Samples.Wrap($"<style>@import url('{Url("a.css")}');</style><rect width=\"10\" height=\"10\"/>"),
        "css-import-without-url" => Samples.Wrap($"<style>@import '{Url("a.css")}';</style><rect width=\"10\" height=\"10\"/>"),
        "css-url" => Samples.Wrap($"<style>.a{{fill:url({Url("p.svg#g")})}}</style><rect class=\"a\" width=\"10\" height=\"10\"/>"),
        "css-font-face" => Samples.Wrap($"<style>@font-face{{font-family:x;src:url(\"{Url("f.woff")}\")}}</style><rect width=\"10\" height=\"10\"/>"),
        "css-font-face-local" => Samples.Wrap("<style>@font-face{font-family:x;src:local(Arial)}</style><rect width=\"10\" height=\"10\"/>"),
        "css-font-face-uppercase" => Samples.Wrap("<style>@FONT-FACE{font-family:x}</style><rect width=\"10\" height=\"10\"/>"),
        "fill-url" => Samples.Wrap($"<rect width=\"50\" height=\"50\" fill=\"url({Url("p.svg#g")})\"/>"),
        "style-attribute-url" => Samples.Wrap($"<rect width=\"50\" height=\"50\" style=\"fill:url( '{Url("p.svg#g")}' )\"/>"),
        "xml-base" => Samples.Bytes($"<svg xmlns=\"http://www.w3.org/2000/svg\" xmlns:xlink=\"http://www.w3.org/1999/xlink\" viewBox=\"0 0 10 10\" xml:base=\"{Url("")}\"><use xlink:href=\"#a\"/></svg>"),
        "css-escaped-url" => Samples.Wrap($"<style>.a{{fill:u\\72l({Url("p.svg#g")})}}</style><rect class=\"a\" width=\"10\" height=\"10\"/>"),
        "style-attribute-escaped-url" => Samples.Wrap($"<rect width=\"10\" height=\"10\" style=\"fill:\\75rl({Url("p.svg#g")})\"/>"),
        "image-in-another-namespace" => Samples.Wrap($"<x:image xmlns:x=\"urn:x\" width=\"50\" height=\"50\" x:href=\"{Url("img.png")}\"/>"),
        "css-import-split-by-cdata" => Samples.Wrap($"<style>@imp<![CDATA[ort '{Url("a.css")}';]]></style><rect width=\"10\" height=\"10\"/>"),
        "css-url-split-by-a-comment" => Samples.Wrap($"<style>.a{{fill:ur<!-- -->l({Url("p.svg#g")})}}</style><rect class=\"a\" width=\"10\" height=\"10\"/>"),
        "css-url-split-by-an-element" => Samples.Wrap($"<style>.a{{fill:u<g/>rl({Url("p.svg#g")})}}</style><rect class=\"a\" width=\"10\" height=\"10\"/>"),
        "filter-url" => Samples.Wrap($"<rect width=\"50\" height=\"50\" filter=\"url({Url("f.svg#f")})\"/>"),

        // --- contenido activo ---
        "script" => Samples.Wrap("<script>alert(1)</script><rect width=\"10\" height=\"10\"/>"),
        "event-handler" => Samples.Wrap("<rect width=\"10\" height=\"10\" onclick=\"alert(1)\"/>"),
        "onload-on-root" => Samples.Bytes("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 10 10\" onload=\"alert(1)\"><rect width=\"10\" height=\"10\"/></svg>"),
        "foreign-object" => Samples.Wrap("<foreignObject width=\"50\" height=\"50\"><div xmlns=\"http://www.w3.org/1999/xhtml\">hola</div></foreignObject>"),
        "animation-that-sets-an-href" => Samples.Wrap($"<image width=\"50\" height=\"50\"><set attributeName=\"href\" to=\"{Url("img.png")}\"/></image>"),
        "animate" => Samples.Wrap("<rect width=\"10\" height=\"10\"><animate attributeName=\"width\" from=\"10\" to=\"90\" dur=\"1s\"/></rect>"),

        // --- XML ---
        "dtd-entity" => Samples.Bytes("<?xml version=\"1.0\"?><!DOCTYPE svg [<!ENTITY c \"#00ff00\">]>"
                                      + "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 10 10\"><rect width=\"10\" height=\"10\" fill=\"&c;\"/></svg>"),
        "entity-bomb" => Samples.Bytes("<?xml version=\"1.0\"?><!DOCTYPE svg [<!ENTITY a \"aaaaaaaaaa\"><!ENTITY b \"&a;&a;&a;&a;&a;&a;&a;&a;&a;&a;\">"
                                       + "<!ENTITY c \"&b;&b;&b;&b;&b;&b;&b;&b;&b;&b;\"><!ENTITY d \"&c;&c;&c;&c;&c;&c;&c;&c;&c;&c;\">]>"
                                       + "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 10 10\"><title>&d;</title><rect width=\"10\" height=\"10\"/></svg>"),
        "external-entity" => Samples.Bytes($"<?xml version=\"1.0\"?><!DOCTYPE svg [<!ENTITY x SYSTEM \"{Url("x.txt")}\">]>"
                                           + "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 10 10\"><title>&x;</title><rect width=\"10\" height=\"10\"/></svg>"),
        "truncated" => Samples.Bytes("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 10 10\"><rect width=\"10\" height=\"10\""),

        // --- desproporcionados ---
        "use-bomb" => Samples.Wrap(Nested(10, 10, level => $"<use xlink:href=\"#l{level}\"/>")),
        "use-cycle" => Samples.Wrap("<g id=\"a\"><use xlink:href=\"#b\"/></g><g id=\"b\"><use xlink:href=\"#a\"/></g>"),
        "mask-bomb" => Samples.Wrap(NestedMasks(10, 10)),
        // Cadenas largas: coste lineal, pero un lector recursivo desborda la pila, y eso no hay catch que lo pare.
        "use-chain" => Samples.Wrap(UseChain(10_000)),
        "use-chain-defined-backwards" => Samples.Wrap(UseChain(10_000, backwards: true)),
        "gradient-chain" => Samples.Wrap(Chain(10_000, "<linearGradient id=\"g0\"><stop offset=\"0\" stop-color=\"#f00\"/></linearGradient>",
            i => $"<linearGradient id=\"g{i}\" xlink:href=\"#g{i - 1}\"/>", i => $"<rect width=\"100\" height=\"100\" fill=\"url(#g{i})\"/>")),
        "clip-path-chain" => Samples.Wrap(Chain(10_000, "<clipPath id=\"c0\"><rect width=\"100\" height=\"100\"/></clipPath>",
            i => $"<clipPath id=\"c{i}\"><rect width=\"100\" height=\"100\" clip-path=\"url(#c{i - 1})\"/></clipPath>",
            i => $"<rect width=\"100\" height=\"100\" clip-path=\"url(#c{i})\"/>")),
        "duplicate-id-bomb" => Samples.Wrap(DuplicateIdBomb(emptyFirst: true)),
        "duplicate-id-bomb-reversed" => Samples.Wrap(DuplicateIdBomb(emptyFirst: false)),
        "ids-that-differ-only-in-case" => Samples.Wrap(DuplicateIdBomb(emptyFirst: true).Replace("<g id=\"l", "<g id=\"L")
                                                       .Replace("<g id=\"L10\"/>", "<g id=\"l10\"/>")),
        "inherited-marker" => Samples.Wrap(HeavyMarker + $"<g marker-mid=\"url(#k)\"><polyline fill=\"none\" stroke=\"#000\" points=\"{ManyPoints(10_000)}\"/></g>"),
        "marker-inherited-through-use" => Samples.Wrap(HeavyMarker + $"<defs><polyline id=\"p\" fill=\"none\" stroke=\"#000\" points=\"{ManyPoints(10_000)}\"/></defs>"
                                                       + "<g marker-mid=\"url(#k)\"><use xlink:href=\"#p\"/></g>"),
        "marker-on-compact-path-data" => Samples.Wrap(HeavyMarker + "<path fill=\"none\" stroke=\"#000\" marker-mid=\"url(#k)\" d=\"M0 0"
                                                      + string.Concat(Enumerable.Repeat("h1", 10_000)) + "\"/>"),
        // Otras recursiones del lector, medidas: ~45 primitivas en un filtro o ~300 funciones CSS anidadas
        // desbordan una pila de 256 KB.
        "long-filter" => Samples.Wrap("<filter id=\"f\">" + string.Concat(Enumerable.Repeat("<feOffset dx=\"0\"/>", 60)) + "</filter><rect width=\"50\" height=\"50\" filter=\"url(#f)\"/>"),
        "symbol-chain" => Samples.Wrap(Chain(40, "<symbol id=\"s0\" viewBox=\"0 0 100 100\"><rect width=\"100\" height=\"100\"/></symbol>",
            i => $"<symbol id=\"s{i}\" viewBox=\"0 0 100 100\"><use xlink:href=\"#s{i - 1}\" width=\"100\" height=\"100\"/></symbol>",
            i => $"<use xlink:href=\"#s{i}\" width=\"100\" height=\"100\"/>")),
        "pattern-chain" => Samples.Wrap(Chain(40, "<pattern id=\"p0\" width=\"10\" height=\"10\" patternUnits=\"userSpaceOnUse\"><rect width=\"10\" height=\"10\"/></pattern>",
            i => $"<pattern id=\"p{i}\" width=\"10\" height=\"10\" patternUnits=\"userSpaceOnUse\"><rect width=\"10\" height=\"10\" fill=\"url(#p{i - 1})\"/></pattern>",
            i => $"<rect width=\"100\" height=\"100\" fill=\"url(#p{i})\"/>")),
        "css-nested-functions" => Samples.Wrap("<style>.a{stroke-width:" + string.Concat(Enumerable.Repeat("calc(", 400)) + "1" + new string(')', 400) + "}</style><rect class=\"a\" width=\"10\" height=\"10\"/>"),
        "css-nested-negations" => Samples.Wrap("<style>" + string.Concat(Enumerable.Repeat(":not(", 400)) + "a" + new string(')', 400) + "{fill:#00f}</style><rect width=\"10\" height=\"10\"/>"),
        "css-nested-rules" => Samples.Wrap("<style>" + string.Concat(Enumerable.Repeat("@media all{", 400)) + ".a{fill:#00f}" + new string('}', 400) + "</style><rect width=\"10\" height=\"10\"/>"),
        "css-long-selector" => Samples.Wrap("<style>" + string.Concat(Enumerable.Repeat("g ", 2000)) + "rect{fill:#00f}</style><rect width=\"10\" height=\"10\"/>"),
        "css-long-compound-selector" => Samples.Wrap("<style>" + string.Concat(Enumerable.Repeat(".a", 4000)) + "{fill:#00f}</style><rect width=\"10\" height=\"10\"/>"),
        "style-attribute-nested-functions" => Samples.Wrap("<rect width=\"10\" height=\"10\" style=\"stroke-width:" + string.Concat(Enumerable.Repeat("calc(", 400)) + "1" + new string(')', 400) + "\"/>"),
        // El motor CSS del lector, medido: 26 pseudo-clases encadenadas, un selector descendiente de 30
        // partes sobre 60 grupos o `rect~rect…` sobre 200 hermanos tardan más de 25 s; var() se expande
        // como una bomba de entidades; y cada regla se prueba contra cada elemento.
        "css-chained-pseudo-classes" => Samples.Wrap("<style>a" + string.Concat(Enumerable.Repeat(":first-child", 30)) + "{fill:#00f}</style><rect width=\"10\" height=\"10\"/>"),
        "css-deep-descendant-selector" => Samples.Wrap("<style>" + string.Concat(Enumerable.Repeat("g ", 30)) + "rect{fill:#00f}</style>" + Nest(60, "<rect width=\"10\" height=\"10\"/>")),
        "css-three-part-selector" => Samples.Wrap("<style>svg g rect{fill:#00f}</style><g><rect width=\"10\" height=\"10\"/></g>"),
        "css-sibling-selector" => Samples.Wrap("<style>rect~rect{fill:#00f}</style><rect width=\"10\" height=\"10\"/><rect width=\"10\" height=\"10\"/>"),
        "css-adjacent-selector" => Samples.Wrap("<style>rect+rect{fill:#00f}</style><rect width=\"10\" height=\"10\"/><rect width=\"10\" height=\"10\"/>"),
        "css-functional-selector" => Samples.Wrap("<style>:is(g g g g g g g g rect){fill:#00f}</style><rect width=\"10\" height=\"10\"/>"),
        "css-attribute-selector" => Samples.Wrap("<style>[d*=\"zz\"]{fill:#00f}</style><rect width=\"10\" height=\"10\"/>"),
        "css-variable-bomb" => Samples.Wrap("<style>.x{--v0:aaaaaaaaaa;" + string.Concat(Enumerable.Range(1, 14).Select(i => $"--v{i}:var(--v{i - 1}) var(--v{i - 1}) var(--v{i - 1}) var(--v{i - 1});"))
                                            + "font-family:var(--v14)}</style><rect class=\"x\" width=\"10\" height=\"10\"/>"),
        "style-attribute-variable" => Samples.Wrap("<rect width=\"10\" height=\"10\" style=\"--a:var(--a);fill:var(--a)\"/>"),
        "attribute-variable" => Samples.Wrap("<rect width=\"10\" height=\"10\" fill=\"var(--a)\"/>"),
        "css-rules-times-elements" => Samples.Wrap("<style>" + string.Concat(Enumerable.Range(0, 1000).Select(i => $".c{i}{{fill:#00f}}")) + "</style>"
                                                   + string.Concat(Enumerable.Repeat("<rect width=\"1\" height=\"1\"/>", 20_000))),
        "css-too-many-rules" => Samples.Wrap("<style>" + string.Concat(Enumerable.Repeat(".a{fill:#00f}", 6000)) + "</style><rect width=\"10\" height=\"10\"/>"),
        // Lo que la revisión no sabe resolver no se le pasa al lector.
        "dangling-reference" => Samples.Wrap("<use xlink:href=\"#nope\"/><rect width=\"10\" height=\"10\"/>"),
        "dangling-url" => Samples.Wrap("<rect width=\"10\" height=\"10\" fill=\"url(#nope)\"/>"),
        "dangling-css-url" => Samples.Wrap("<style>.a{fill:url(#nope)}</style><rect class=\"a\" width=\"10\" height=\"10\"/>"),
        "percent-encoded-reference" => Samples.Wrap("<rect id=\"l1\" width=\"10\" height=\"10\"/><rect id=\"l%31\" width=\"10\" height=\"10\"/><use xlink:href=\"#l%31\"/>"),
        "reference-with-odd-characters" => Samples.Wrap("<rect id=\"a b\" width=\"10\" height=\"10\"/><use xlink:href=\"#a b\"/>"),
        // Declaraciones CSS que la librería podría aplicar como atributos.
        "css-href-declaration" => Samples.Wrap("<style>#u{href:#r}</style><defs><rect id=\"r\" width=\"10\" height=\"10\"/></defs><use id=\"u\"/>"),
        "style-attribute-href" => Samples.Wrap("<defs><rect id=\"r\" width=\"10\" height=\"10\"/></defs><use style=\"href:#r\"/>"),
        "css-path-data" => Samples.Wrap("<style>path{d:path('M0 0h9v9z')}</style><path/>"),
        "css-points" => Samples.Wrap("<style>polyline{points:0,0 9,9}</style><polyline/>"),
        "css-width-declaration" => Samples.Wrap("<style>mask{width:10000000px}</style><mask id=\"m\"><rect width=\"10\" height=\"10\" fill=\"#fff\"/></mask><rect width=\"10\" height=\"10\" mask=\"url(#m)\"/>"),
        "style-attribute-width" => Samples.Wrap("<mask id=\"m\" style=\"width:10000000px\"><rect width=\"10\" height=\"10\" fill=\"#fff\"/></mask><rect width=\"10\" height=\"10\" mask=\"url(#m)\"/>"),
        // Una fuente SVG dibuja un trazo por cada letra del texto.
        "svg-font" => Samples.Wrap("<defs><font id=\"f\" horiz-adv-x=\"10\"><font-face font-family=\"x\" units-per-em=\"10\"/><glyph unicode=\"M\" d=\"M0 0h9v9z\"/></font></defs>"
                                   + "<text font-family=\"x\" y=\"50\">MMMM</text>"),
        // Illustrator, «Guardar como» con «Conservar capacidades de edición»: declara entidades en la DTD
        // para sus espacios de nombres. La DTD se ignora, así que no se pueden leer.
        "illustrator-with-entities" => Samples.Bytes("<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<!DOCTYPE svg PUBLIC \"-//W3C//DTD SVG 1.1//EN\" \"http://www.w3.org/Graphics/SVG/1.1/DTD/svg11.dtd\" [\n"
                                                    + "\t<!ENTITY ns_extend \"http://ns.adobe.com/Extensibility/1.0/\">\n\t<!ENTITY ns_ai \"http://ns.adobe.com/AdobeIllustrator/10.0/\">\n]>\n"
                                                    + "<svg version=\"1.1\" xmlns:x=\"&ns_extend;\" xmlns:i=\"&ns_ai;\" xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 100 100\"><rect width=\"100\" height=\"100\"/></svg>"),
        "css-reference-bomb" => Samples.Wrap("<style>.a{mask:url(#m)}</style><mask id=\"m\">"
                                             + string.Concat(Enumerable.Repeat("<rect width=\"1\" height=\"1\"/>", 400)) + "</mask>"
                                             + string.Concat(Enumerable.Repeat("<rect class=\"a\" width=\"1\" height=\"1\"/>", 400))),
        "too-many-elements" => Samples.Wrap(string.Concat(Enumerable.Repeat("<rect/>", 60_000))),
        "too-deep" => Samples.Wrap(string.Concat(Enumerable.Repeat("<g>", 200)) + "<rect width=\"1\" height=\"1\"/>" + string.Concat(Enumerable.Repeat("</g>", 200))),
        "too-many-filters" => Samples.Wrap("<filter id=\"f\"><feGaussianBlur stdDeviation=\"2\"/></filter>"
                                           + string.Concat(Enumerable.Repeat("<rect width=\"9\" height=\"9\" filter=\"url(#f)\"/>", 400))),
        "too-large" => Samples.Wrap("<!--" + new string('x', SvgImages.MaxBytes) + "--><rect width=\"10\" height=\"10\"/>"),

        // --- dimensiones ---
        "huge-width" => Samples.Bytes("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"1000000000\" height=\"1000000000\"><rect width=\"10\" height=\"10\"/></svg>"),
        "huge-view-box" => Samples.Bytes("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 1e9 1e9\"><rect width=\"10\" height=\"10\"/></svg>"),
        "huge-width-in-millimetres" => Samples.Bytes("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"20000mm\" height=\"10mm\"><rect width=\"10\" height=\"10\"/></svg>"),
        "huge-mask" => Samples.Wrap("<mask id=\"m\" width=\"10000000\" height=\"10000000\"><rect width=\"10\" height=\"10\" fill=\"#fff\"/></mask><rect width=\"10\" height=\"10\" mask=\"url(#m)\"/>"),
        "zero-size" => Samples.Bytes("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"0\" height=\"0\"><rect width=\"10\" height=\"10\"/></svg>"),
        "negative-view-box" => Samples.Bytes("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 -10 10\"><rect width=\"10\" height=\"10\"/></svg>"),
        "nan-width" => Samples.Bytes("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"NaN\" height=\"10\"><rect width=\"10\" height=\"10\"/></svg>"),

        // --- no admitido ---
        "turbulence-filter" => Samples.Wrap("<filter id=\"f\"><feTurbulence baseFrequency=\"0.9\" numOctaves=\"100\"/></filter><rect width=\"50\" height=\"50\" filter=\"url(#f)\"/>"),
        "morphology-filter" => Samples.Wrap("<filter id=\"f\"><feMorphology radius=\"100000\"/></filter><rect width=\"50\" height=\"50\" filter=\"url(#f)\"/>"),

        // --- no es SVG ---
        "html" => Samples.Bytes("<html><body><svg xmlns=\"http://www.w3.org/2000/svg\"/></body></html>"),
        "other-xml" => Samples.Bytes("<?xml version=\"1.0\"?><plist><dict/></plist>"),
        "text" => Samples.Bytes("esto no es una imagen"),
        "empty" => [],
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, null),
    };

    public static TheoryData<string, SvgImageIssue> RejectedCases => new()
    {
        { "image-http", SvgImageIssue.ExternalReference },
        { "image-href-http", SvgImageIssue.ExternalReference },
        { "image-https", SvgImageIssue.ExternalReference },
        { "image-protocol-relative", SvgImageIssue.ExternalReference },
        { "image-file", SvgImageIssue.ExternalReference },
        { "image-relative-path", SvgImageIssue.ExternalReference },
        { "image-svg-data-uri", SvgImageIssue.Unsupported },
        { "image-data-uri-that-is-not-an-image", SvgImageIssue.Unsupported },
        { "use-http", SvgImageIssue.ExternalReference },
        { "css-import", SvgImageIssue.ExternalReference },
        { "css-import-without-url", SvgImageIssue.ExternalReference },
        { "css-url", SvgImageIssue.ExternalReference },
        { "css-font-face", SvgImageIssue.ExternalReference },
        { "css-font-face-local", SvgImageIssue.Unsupported },
        { "css-font-face-uppercase", SvgImageIssue.Unsupported },
        { "fill-url", SvgImageIssue.ExternalReference },
        { "style-attribute-url", SvgImageIssue.ExternalReference },
        { "filter-url", SvgImageIssue.ExternalReference },
        { "css-import-split-by-cdata", SvgImageIssue.ExternalReference },
        { "css-url-split-by-a-comment", SvgImageIssue.ExternalReference },
        { "css-url-split-by-an-element", SvgImageIssue.ExternalReference },
        { "xml-base", SvgImageIssue.ExternalReference },
        { "css-escaped-url", SvgImageIssue.Unsupported },
        { "style-attribute-escaped-url", SvgImageIssue.Unsupported },
        { "image-in-another-namespace", SvgImageIssue.ExternalReference },
        { "script", SvgImageIssue.ActiveContent },
        { "event-handler", SvgImageIssue.ActiveContent },
        { "onload-on-root", SvgImageIssue.ActiveContent },
        { "foreign-object", SvgImageIssue.ActiveContent },
        { "animation-that-sets-an-href", SvgImageIssue.ActiveContent },
        { "animate", SvgImageIssue.ActiveContent },
        { "dtd-entity", SvgImageIssue.Malformed },
        { "entity-bomb", SvgImageIssue.Malformed },
        { "external-entity", SvgImageIssue.Malformed },
        { "truncated", SvgImageIssue.Malformed },
        { "use-bomb", SvgImageIssue.TooComplex },
        { "use-cycle", SvgImageIssue.TooComplex },
        { "mask-bomb", SvgImageIssue.TooComplex },
        { "css-reference-bomb", SvgImageIssue.TooComplex },
        { "use-chain", SvgImageIssue.TooComplex },
        { "use-chain-defined-backwards", SvgImageIssue.TooComplex },
        { "gradient-chain", SvgImageIssue.TooComplex },
        { "clip-path-chain", SvgImageIssue.TooComplex },
        { "duplicate-id-bomb", SvgImageIssue.TooComplex },
        { "duplicate-id-bomb-reversed", SvgImageIssue.TooComplex },
        { "ids-that-differ-only-in-case", SvgImageIssue.TooComplex },
        { "inherited-marker", SvgImageIssue.TooComplex },
        { "marker-inherited-through-use", SvgImageIssue.TooComplex },
        { "marker-on-compact-path-data", SvgImageIssue.TooComplex },
        { "long-filter", SvgImageIssue.TooComplex },
        { "symbol-chain", SvgImageIssue.TooComplex },
        { "pattern-chain", SvgImageIssue.TooComplex },
        { "css-nested-functions", SvgImageIssue.Unsupported },
        { "css-nested-negations", SvgImageIssue.Unsupported },
        { "css-nested-rules", SvgImageIssue.Unsupported },
        { "css-long-selector", SvgImageIssue.Unsupported },
        { "css-long-compound-selector", SvgImageIssue.Unsupported },
        { "style-attribute-nested-functions", SvgImageIssue.Unsupported },
        { "css-chained-pseudo-classes", SvgImageIssue.Unsupported },
        { "css-deep-descendant-selector", SvgImageIssue.Unsupported },
        { "css-three-part-selector", SvgImageIssue.Unsupported },
        { "css-sibling-selector", SvgImageIssue.Unsupported },
        { "css-adjacent-selector", SvgImageIssue.Unsupported },
        { "css-functional-selector", SvgImageIssue.Unsupported },
        { "css-attribute-selector", SvgImageIssue.Unsupported },
        { "css-variable-bomb", SvgImageIssue.Unsupported },
        { "style-attribute-variable", SvgImageIssue.Unsupported },
        { "attribute-variable", SvgImageIssue.Unsupported },
        { "css-rules-times-elements", SvgImageIssue.TooComplex },
        { "css-too-many-rules", SvgImageIssue.TooComplex },
        { "dangling-reference", SvgImageIssue.Unsupported },
        { "dangling-url", SvgImageIssue.Unsupported },
        { "dangling-css-url", SvgImageIssue.Unsupported },
        { "percent-encoded-reference", SvgImageIssue.Unsupported },
        { "reference-with-odd-characters", SvgImageIssue.Unsupported },
        { "css-href-declaration", SvgImageIssue.Unsupported },
        { "style-attribute-href", SvgImageIssue.Unsupported },
        { "css-path-data", SvgImageIssue.Unsupported },
        { "css-points", SvgImageIssue.Unsupported },
        { "css-width-declaration", SvgImageIssue.InvalidSize },
        { "style-attribute-width", SvgImageIssue.InvalidSize },
        { "svg-font", SvgImageIssue.Unsupported },
        { "illustrator-with-entities", SvgImageIssue.Malformed },
        { "too-many-elements", SvgImageIssue.TooComplex },
        { "too-deep", SvgImageIssue.TooComplex },
        { "too-many-filters", SvgImageIssue.TooComplex },
        { "too-large", SvgImageIssue.TooLarge },
        { "huge-width", SvgImageIssue.InvalidSize },
        { "huge-view-box", SvgImageIssue.InvalidSize },
        { "huge-width-in-millimetres", SvgImageIssue.InvalidSize },
        { "huge-mask", SvgImageIssue.InvalidSize },
        { "zero-size", SvgImageIssue.InvalidSize },
        { "negative-view-box", SvgImageIssue.InvalidSize },
        { "nan-width", SvgImageIssue.InvalidSize },
        { "turbulence-filter", SvgImageIssue.Unsupported },
        { "morphology-filter", SvgImageIssue.Unsupported },
        { "html", SvgImageIssue.NotSvg },
        { "other-xml", SvgImageIssue.NotSvg },
        { "text", SvgImageIssue.NotSvg },
        { "empty", SvgImageIssue.NotSvg },
    };

    [Theory]
    [MemberData(nameof(RejectedCases))]
    public void UnsafeSvg_IsRejected_SkippedInTheDocument_AndNeverFetchesAnything(string name, SvgImageIssue expected)
    {
        var svg = Rejected(name);
        var clock = Stopwatch.StartNew();

        var check = SvgImages.Check(svg);

        Assert.Equal(expected, check.Issue);
        Assert.False(check.IsValid);

        // En el documento la imagen se salta: ni lanza ni deja la página a medias.
        var list = new RlRenderList(PageSetup.Letter,
        [
            new RenderPage(1,
            [
                new DrawImageCommand(new Rect(36, 36, 144, 72), svg, "image/svg+xml"),
                new DrawRectangleCommand(new Rect(36, 200, 50, 50), Color.Black, null)
            ])
        ]);
        var pdf = Encoding.Latin1.GetString(new PdfRenderer().Render(list));
        var page = new SvgRenderer().Render(list)[0];

        Assert.StartsWith("%PDF-", pdf);
        Assert.DoesNotContain("/Subtype /Image", pdf);
        Assert.DoesNotContain("<image", page);
        Assert.Contains("<rect", page);
        Assert.Null(SkiaImages.Converter.ToPng(svg, "image/svg+xml", 600, 300));
        // Sin colgarse: una bomba de <use> de 2 KB tardaba más de 20 s en el lector (con margen para el CI).
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(15), $"Tardó {clock.Elapsed.TotalSeconds:F1} s");
        AssertNoRequests();
    }

    private byte[] Accepted(string name) => name switch
    {
        "illustrator-doctype" => Samples.Bytes($"<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<!-- Generator: Adobe Illustrator -->\n"
                                               + $"<!DOCTYPE svg PUBLIC \"-//W3C//DTD SVG 1.1//EN\" \"{Url("svg11.dtd")}\">\n"
                                               + "<svg version=\"1.1\" id=\"Layer_1\" xmlns=\"http://www.w3.org/2000/svg\" x=\"0px\" y=\"0px\" viewBox=\"0 0 100 100\" "
                                               + "style=\"enable-background:new 0 0 100 100;\" xml:space=\"preserve\"><style type=\"text/css\">.st0{fill:#FF0000;}</style>"
                                               + "<rect class=\"st0\" width=\"100\" height=\"100\"/></svg>"),
        "stylesheet-instruction" => Samples.Bytes($"<?xml version=\"1.0\"?><?xml-stylesheet type=\"text/css\" href=\"{Url("a.css")}\"?>"
                                                  + "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 100 100\"><rect width=\"100\" height=\"100\" fill=\"#f00\"/></svg>"),
        "byte-order-mark" => [0xEF, 0xBB, 0xBF, .. Samples.Wrap("<rect width=\"100\" height=\"100\" fill=\"#f00\"/>")],
        "embedded-png" => Samples.Wrap($"<image width=\"100\" height=\"100\" xlink:href=\"{Samples.RedPngDataUri()}\"/>"),
        "link-around-a-shape" => Samples.Wrap($"<a xlink:href=\"{Url("home")}\" target=\"_blank\"><rect width=\"100\" height=\"100\" fill=\"#f00\"/></a>"),
        "gradient-inheriting-another" => Samples.Wrap("<defs><linearGradient id=\"a\"><stop offset=\"0\" stop-color=\"#f00\"/><stop offset=\"1\" stop-color=\"#f00\"/></linearGradient>"
                                                     + "<linearGradient id=\"b\" xlink:href=\"#a\" x1=\"0\" x2=\"1\"/></defs><rect width=\"100\" height=\"100\" fill=\"url(#b)\"/>"),
        "css-class-with-a-gradient" => Samples.Wrap("<defs><linearGradient id=\"SVGID_1_\"><stop offset=\"0\" style=\"stop-color:#FF0000\"/><stop offset=\"1\" style=\"stop-color:#FF0000\"/></linearGradient>"
                                                   + "<style>.st0{fill:url(#SVGID_1_);}</style></defs>"
                                                   + string.Concat(Enumerable.Repeat("<rect class=\"st0\" width=\"100\" height=\"100\"/>", 300))),
        "style-attribute-with-a-local-url" => Samples.Wrap("<defs><linearGradient id=\"g\"><stop offset=\"0\" stop-color=\"#f00\"/></linearGradient></defs>"
                                                          + "<rect width=\"100\" height=\"100\" style=\"fill: url( '#g' ); stroke:none\"/>"),
        "mask-and-clip" => Samples.Wrap("<defs><mask id=\"m\"><rect width=\"100\" height=\"100\" fill=\"#fff\"/></mask><clipPath id=\"c\"><rect width=\"100\" height=\"100\"/></clipPath></defs>"
                                        + "<g mask=\"url(#m)\"><rect width=\"100\" height=\"100\" fill=\"#f00\" clip-path=\"url(#c)\"/></g>"),
        "pattern" => Samples.Wrap("<defs><pattern id=\"p\" width=\"10\" height=\"10\" patternUnits=\"userSpaceOnUse\"><rect width=\"10\" height=\"10\" fill=\"#f00\"/></pattern></defs>"
                                  + "<rect width=\"100\" height=\"100\" fill=\"url(#p)\"/>"),
        "drop-shadow-filter" => Samples.Wrap("<defs><filter id=\"f\" x=\"-20%\" y=\"-20%\" width=\"140%\" height=\"140%\"><feGaussianBlur in=\"SourceAlpha\" stdDeviation=\"2\"/>"
                                             + "<feOffset dx=\"1\" dy=\"1\" result=\"o\"/><feColorMatrix type=\"matrix\" values=\"0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 0.3 0\"/>"
                                             + "<feMerge><feMergeNode/><feMergeNode in=\"SourceGraphic\"/></feMerge></filter></defs>"
                                             + "<rect x=\"20\" y=\"20\" width=\"60\" height=\"60\" fill=\"#f00\" filter=\"url(#f)\"/>"),
        "a-hundred-uses" => Samples.Wrap("<defs><rect id=\"r\" width=\"100\" height=\"100\" fill=\"#f00\"/></defs>"
                                         + string.Concat(Enumerable.Repeat("<use xlink:href=\"#r\"/>", 100))),
        "inkscape" => Samples.Bytes("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"no\"?>\n"
                                    + "<svg xmlns:dc=\"http://purl.org/dc/elements/1.1/\" xmlns:cc=\"http://creativecommons.org/ns#\" xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\" "
                                    + "xmlns=\"http://www.w3.org/2000/svg\" xmlns:sodipodi=\"http://sodipodi.sourceforge.net/DTD/sodipodi-0.dtd\" "
                                    + "xmlns:inkscape=\"http://www.inkscape.org/namespaces/inkscape\" width=\"26.458mm\" height=\"26.458mm\" viewBox=\"0 0 100 100\" "
                                    + "sodipodi:docname=\"logo.svg\" inkscape:version=\"1.2\"><sodipodi:namedview pagecolor=\"#ffffff\" inkscape:zoom=\"1\"/>"
                                    + "<metadata><rdf:RDF><cc:Work rdf:about=\"\"><dc:format>image/svg+xml</dc:format>"
                                    + "<dc:type rdf:resource=\"http://purl.org/dc/dcmitype/StillImage\"/></cc:Work></rdf:RDF></metadata>"
                                    + "<g inkscape:label=\"Layer 1\" inkscape:groupmode=\"layer\"><rect width=\"100\" height=\"100\" style=\"fill:#ff0000;fill-opacity:1\"/></g></svg>"),
        // La cadena de referencias más larga que se admite, con el anidamiento habitual de un editor.
        "use-chain-within-the-limit" => Samples.Wrap(Nest(10, UseChain(8))),
        // Los selectores que escriben los editores y la gente: clase, id, elemento, un descendiente o
        // hijo, una pseudo-clase, listas con comas, y una regla @media (modo oscuro).
        "css-ordinary-selectors" => Samples.Wrap("<style type=\"text/css\">\n\t.st0{fill:#FF0000;}\n\t.st1, .st2 ,rect.st3{opacity:1}\n #box{stroke:none} svg .inner{fill:#f00} g > .child{fill:#f00}\n"
                                                 + " a:hover{opacity:.5} *{stroke-width:0}\n @media (prefers-color-scheme: dark){.st0{fill:#f00}}\n</style>"
                                                 + "<g><rect id=\"box\" class=\"st0 inner child\" width=\"100\" height=\"100\"/></g>"),
        "duplicate-ids" => Samples.Wrap("<defs><linearGradient id=\"a\"><stop offset=\"0\" stop-color=\"#f00\"/></linearGradient>"
                                        + "<linearGradient id=\"a\"><stop offset=\"0\" stop-color=\"#f00\"/></linearGradient></defs><rect width=\"100\" height=\"100\" fill=\"url(#a)\"/>"),
        "css-size-of-an-ordinary-shape" => Samples.Wrap("<style>.box{width:100px;height:100px;fill:#f00}</style><rect class=\"box\" width=\"100\" height=\"100\"/>"),
        "arrow-markers" => Samples.Wrap("<defs><marker id=\"k\" markerWidth=\"4\" markerHeight=\"4\" orient=\"auto\"><path d=\"M0 0L4 2L0 4z\"/></marker></defs>"
                                        + "<rect width=\"100\" height=\"100\" fill=\"#f00\"/><path d=\"M10 10 L90 10 L90 90\" fill=\"none\" stroke=\"#000\" marker-end=\"url(#k)\"/>"),
        "only-a-view-box" => Samples.Bytes("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 100 100\"><rect width=\"100\" height=\"100\" fill=\"#f00\"/></svg>"),
        "percent-size" => Samples.Bytes("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"100%\" height=\"100%\" viewBox=\"0 0 100 100\"><rect width=\"100\" height=\"100\" fill=\"#f00\"/></svg>"),
        "size-without-a-view-box" => Samples.Bytes("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"100\" height=\"100\"><rect width=\"100\" height=\"100\" fill=\"#f00\"/></svg>"),
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, null),
    };

    [Theory]
    [InlineData("illustrator-doctype")]
    [InlineData("stylesheet-instruction")]
    [InlineData("byte-order-mark")]
    [InlineData("embedded-png")]
    [InlineData("link-around-a-shape")]
    [InlineData("gradient-inheriting-another")]
    [InlineData("css-class-with-a-gradient")]
    [InlineData("style-attribute-with-a-local-url")]
    [InlineData("mask-and-clip")]
    [InlineData("pattern")]
    [InlineData("drop-shadow-filter")]
    [InlineData("a-hundred-uses")]
    [InlineData("inkscape")]
    [InlineData("use-chain-within-the-limit")]
    [InlineData("css-ordinary-selectors")]
    [InlineData("duplicate-ids")]
    [InlineData("css-size-of-an-ordinary-shape")]
    [InlineData("arrow-markers")]
    [InlineData("only-a-view-box")]
    [InlineData("percent-size")]
    [InlineData("size-without-a-view-box")]
    public void OrdinarySvg_IsAccepted_Drawn_AndNeverFetchesAnything(string name)
    {
        // Cada caso pinta de rojo el centro de un lienzo cuadrado.
        var svg = Accepted(name);

        var check = SvgImages.Check(svg);

        Assert.True(check.IsValid, $"{check.Issue}: {check.Detail}");
        Assert.Equal(1.0, check.Width / check.Height, 3);
        using var cache = new SkiaPaintCache();
        var image = cache.Image(svg, "image/svg+xml", 24, 24);
        Assert.NotNull(image);
        Assert.Equal((100, 100), (image.Width, image.Height));
        using var bitmap = SKBitmap.FromImage(image);
        var center = bitmap.GetPixel(50, 50);
        Assert.True(center is { Red: > 200, Green: < 60, Blue: < 60, Alpha: > 200 }, $"Centro: {center}");
        AssertNoRequests();
    }

    /// <summary>
    /// Documentos que pasan la revisión y exprimen el dibujo: pocos bytes que piden mucho trabajo. No se
    /// exige que salgan bien, solo que no cuelguen el render ni lo aborten.
    /// </summary>
    private static byte[] Heavy(string name) => name switch
    {
        "huge-blur" => Samples.Wrap("<filter id=\"f\"><feGaussianBlur stdDeviation=\"1000000000\"/></filter><rect width=\"50\" height=\"50\" filter=\"url(#f)\"/>"),
        "huge-filter-region" => Samples.Wrap("<filter id=\"f\" x=\"-15000\" y=\"-15000\" width=\"30000\" height=\"30000\"><feGaussianBlur stdDeviation=\"50\"/></filter>"
                                             + "<rect width=\"50\" height=\"50\" filter=\"url(#f)\"/>"),
        "huge-drop-shadow-offset" => Samples.Wrap("<filter id=\"f\"><feOffset dx=\"1e12\" dy=\"1e12\"/></filter><rect width=\"50\" height=\"50\" filter=\"url(#f)\"/>"),
        "tiny-dashes" => Samples.Wrap("<path d=\"M0 0 L1e6 1e6\" stroke=\"#000\" stroke-width=\"3\" stroke-dasharray=\"0.00001\"/>"),
        "tiny-pattern-tile" => Samples.Wrap("<pattern id=\"p\" width=\"0.0001\" height=\"0.0001\" patternUnits=\"userSpaceOnUse\"><rect width=\"1\" height=\"1\"/></pattern>"
                                            + "<rect width=\"100\" height=\"100\" fill=\"url(#p)\"/>"),
        "huge-pattern-tile" => Samples.Wrap("<pattern id=\"p\" width=\"30000\" height=\"30000\" patternUnits=\"userSpaceOnUse\"><rect width=\"30000\" height=\"30000\"/></pattern>"
                                            + "<rect width=\"100\" height=\"100\" fill=\"url(#p)\"/>"),
        "huge-mask-in-bounding-box-units" => Samples.Wrap("<mask id=\"m\" x=\"-30000\" y=\"-30000\" width=\"30000\" height=\"30000\"><rect width=\"100\" height=\"100\" fill=\"#fff\"/></mask>"
                                                          + "<rect width=\"100\" height=\"100\" mask=\"url(#m)\"/>"),
        "astronomic-coordinates" => Samples.Wrap("<g transform=\"scale(1e30)\"><circle cx=\"1e30\" cy=\"-1e30\" r=\"1e38\" stroke=\"#000\" stroke-width=\"1e30\"/></g>"),
        "long-path" => Samples.Wrap("<path fill=\"none\" stroke=\"#000\" d=\"M0 0" + string.Concat(Enumerable.Repeat(" L9 9 0 9", 150_000)) + "\"/>"),
        "long-text" => Samples.Wrap("<text x=\"0\" y=\"50\" font-family=\"Lato\" font-size=\"30000\">" + new string('M', 200_000) + "</text>"),
        "many-markers" => Samples.Wrap("<marker id=\"k\" markerWidth=\"4\" markerHeight=\"4\"><circle cx=\"2\" cy=\"2\" r=\"2\"/></marker>"
                                       + "<polyline fill=\"none\" stroke=\"#000\" marker-mid=\"url(#k)\" points=\"" + ManyPoints(2_500) + "\"/>"),
        // Justo por debajo del tope de reglas × elementos, con todas las reglas aplicando a todo.
        "css-rules-that-all-match" => Samples.Wrap("<style>" + string.Concat(Enumerable.Repeat("rect{fill:#f00}", 19)) + "</style>"
                                                   + string.Concat(Enumerable.Repeat("<rect width=\"1\" height=\"1\"/>", 20_000))),
        "css-descendant-rules-on-deep-content" => Samples.Wrap("<style>" + string.Concat(Enumerable.Range(0, 15).Select(i => $"g .c{i}{{fill:#00f}}")) + "</style>"
                                                               + Nest(60, string.Concat(Enumerable.Repeat("<rect class=\"x\" width=\"1\" height=\"1\"/>", 5_000)))),
        "many-gradient-stops" => Samples.Wrap("<linearGradient id=\"g\">" + string.Concat(Enumerable.Range(0, 40_000).Select(i => $"<stop offset=\"{i / 40000.0:0.#####}\" stop-color=\"#f00\"/>"))
                                              + "</linearGradient><rect width=\"100\" height=\"100\" fill=\"url(#g)\"/>"),
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, null),
    };

    [Theory]
    [InlineData("huge-blur")]
    [InlineData("huge-filter-region")]
    [InlineData("huge-drop-shadow-offset")]
    [InlineData("tiny-dashes")]
    [InlineData("tiny-pattern-tile")]
    [InlineData("huge-pattern-tile")]
    [InlineData("huge-mask-in-bounding-box-units")]
    [InlineData("astronomic-coordinates")]
    [InlineData("long-path")]
    [InlineData("long-text")]
    [InlineData("many-markers")]
    [InlineData("css-rules-that-all-match")]
    [InlineData("css-descendant-rules-on-deep-content")]
    [InlineData("many-gradient-stops")]
    public void HeavySvg_NeitherHangsNorAbortsTheDocument(string name)
    {
        var svg = Heavy(name);
        // Tienen que pasar la revisión: si no, la prueba no ejercita el lector.
        var check = SvgImages.Check(svg);
        Assert.True(check.IsValid, $"{check.Issue}: {check.Detail}");
        var list = new RlRenderList(PageSetup.Letter,
            [new RenderPage(1, [new DrawImageCommand(new Rect(36, 36, 500, 500), svg, "image/svg+xml")])]);
        var before = GC.GetTotalAllocatedBytes(precise: false);
        var clock = Stopwatch.StartNew();

        var pdf = new PdfRenderer().Render(list);

        clock.Stop();
        var allocated = GC.GetTotalAllocatedBytes(precise: false) - before;
        Assert.StartsWith("%PDF-", Encoding.Latin1.GetString(pdf, 0, 5));
        // Margen amplio: corre también en el CI, con menos núcleos. Lo que se descarta es un cuelgue.
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(30), $"Tardó {clock.Elapsed.TotalSeconds:F1} s");
        // Bytes asignados en total (no memoria viva): descarta lo que crece sin tope, como var() en CSS.
        Assert.True(allocated < 1024L * 1024 * 1024, $"Asignó {allocated / (1024 * 1024)} MB administrados");
    }

    private static string Nest(int levels, string body, string open = "<g>", string close = "</g>") =>
        string.Concat(Enumerable.Repeat(open, levels)) + body + string.Concat(Enumerable.Repeat(close, levels));

    private const string RedSquare = "<rect width=\"100\" height=\"100\" fill=\"#f00\"/>";

    /// <summary>Documento que pinta el centro de rojo, con <paramref name="n"/> niveles de la construcción recursiva.</summary>
    private static byte[] Deep(string kind, int n) => Samples.Wrap(kind switch
    {
        "nested-groups" => Nest(n, RedSquare),
        "nested-svg" => Nest(n, RedSquare, "<svg>", "</svg>"),
        "use-chain" => UseChain(n),
        "use-chain-inside-groups" => Nest(30, UseChain(n)),
        "symbol-chain" => Chain(n, "<symbol id=\"s0\" viewBox=\"0 0 100 100\">" + RedSquare + "</symbol>",
            i => $"<symbol id=\"s{i}\" viewBox=\"0 0 100 100\"><use xlink:href=\"#s{i - 1}\" width=\"100\" height=\"100\"/></symbol>",
            i => $"<use xlink:href=\"#s{i}\" width=\"100\" height=\"100\"/>"),
        "pattern-chain" => Chain(n, "<pattern id=\"p0\" width=\"10\" height=\"10\" patternUnits=\"userSpaceOnUse\"><rect width=\"10\" height=\"10\" fill=\"#f00\"/></pattern>",
            i => $"<pattern id=\"p{i}\" width=\"10\" height=\"10\" patternUnits=\"userSpaceOnUse\"><rect width=\"10\" height=\"10\" fill=\"url(#p{i - 1})\"/></pattern>",
            i => $"<rect width=\"100\" height=\"100\" fill=\"url(#p{i})\"/>"),
        "mask-chain" => Chain(n, "<mask id=\"m0\"><rect width=\"100\" height=\"100\" fill=\"#fff\"/></mask>",
            i => $"<mask id=\"m{i}\"><rect width=\"100\" height=\"100\" fill=\"#fff\" mask=\"url(#m{i - 1})\"/></mask>",
            i => $"<rect width=\"100\" height=\"100\" fill=\"#f00\" mask=\"url(#m{i})\"/>"),
        "clip-path-chain" => Chain(n, "<clipPath id=\"c0\"><rect width=\"100\" height=\"100\"/></clipPath>",
            i => $"<clipPath id=\"c{i}\"><rect width=\"100\" height=\"100\" clip-path=\"url(#c{i - 1})\"/></clipPath>",
            i => $"<rect width=\"100\" height=\"100\" fill=\"#f00\" clip-path=\"url(#c{i})\"/>"),
        "filter-primitives" => "<filter id=\"f\">" + string.Concat(Enumerable.Repeat("<feOffset dx=\"0\"/>", n)) + "</filter><rect width=\"100\" height=\"100\" fill=\"#f00\" filter=\"url(#f)\"/>",
        "filter-primitives-inside-groups" => "<filter id=\"f\">" + string.Concat(Enumerable.Repeat("<feOffset dx=\"0\"/>", n)) + "</filter>"
                                             + Nest(10, "<rect width=\"100\" height=\"100\" fill=\"#f00\" filter=\"url(#f)\"/>"),
        "filtered-use-chain" => "<filter id=\"f\">" + string.Concat(Enumerable.Repeat("<feOffset dx=\"0\"/>", 8)) + "</filter>"
                                + Chain(n, "<g id=\"l0\"><rect width=\"100\" height=\"100\" fill=\"#f00\" filter=\"url(#f)\"/></g>",
                                    i => $"<g id=\"l{i}\"><use xlink:href=\"#l{i - 1}\"/></g>", i => $"<use xlink:href=\"#l{i}\"/>"),
        "css-nested-functions" => "<style>.a{stroke-width:" + string.Concat(Enumerable.Repeat("calc(", n)) + "1" + new string(')', n) + "}</style><rect class=\"a\" width=\"100\" height=\"100\" fill=\"#f00\"/>",
        "css-descendant-selector" => "<style>" + string.Concat(Enumerable.Repeat("g ", n)) + "rect{stroke:none}</style>" + RedSquare,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    });

    [Theory]
    [InlineData("nested-groups", 50)]
    [InlineData("nested-svg", 50)]
    [InlineData("use-chain", 8)]
    [InlineData("use-chain-inside-groups", 5)]
    [InlineData("symbol-chain", 8)]
    [InlineData("pattern-chain", 8)]
    [InlineData("mask-chain", 8)]
    [InlineData("clip-path-chain", 8)]
    [InlineData("filter-primitives", 16)]
    [InlineData("filter-primitives-inside-groups", 14)]
    [InlineData("filtered-use-chain", 5)]
    [InlineData("css-nested-functions", 3)]
    [InlineData("css-descendant-selector", 1)]
    public void DeepestDocumentTheCheckAccepts_IsReadWithinASmallStack(string kind, int atLeast)
    {
        // El lector es recursivo y un desbordamiento de pila tumba el proceso entero (aquí, el de las
        // pruebas). Lo más profundo de cada construcción que pasa la revisión tiene que leerse en una
        // pila de 256 KB (medido: cabe en 160 KB); un hilo del pool tiene 1 MB en Windows y 1,5 MB en Linux.
        var levels = 0;
        for (var candidate = 300; candidate > 0 && levels == 0; candidate--)
            if (SvgImages.Check(Deep(kind, candidate)).IsValid) levels = candidate;
        // Los topes no deben dejar fuera lo que un editor produce de verdad.
        Assert.True(levels >= atLeast, $"Solo se admiten {levels} niveles");
        var deepest = Deep(kind, levels);

        byte[]? png = null;
        var thread = new Thread(() => png = SkiaImages.Converter.ToPng(deepest, "image/svg+xml", 400, 400), 256 * 1024);
        thread.Start();
        thread.Join();

        Assert.NotNull(png);
        using var bitmap = SKBitmap.Decode(png);
        Assert.Equal(new SKColor(255, 0, 0), bitmap.GetPixel(200, 200));
    }

    [Fact]
    public void Check_ValidSvg_ReportsItsIntrinsicSize()
    {
        var check = SvgImages.Check(Samples.Logo());

        Assert.Equal(new SvgImageCheck(SvgImageIssue.None, null, 200, 100), check);
    }

    [Fact]
    public void Check_NullData_Throws() => Assert.Throws<ArgumentNullException>(() => SvgImages.Check(null!));

    [Fact]
    public void Register_TurnsOffTheReaderOwnExternalLoading()
    {
        // Segunda barrera: por defecto la librería descarga <image>/<use> remotos y lee archivos locales.
        SvgImages.Register();
        SvgImages.Register();

        Assert.Equal(global::Svg.ExternalType.None, global::Svg.SvgDocument.ResolveExternalImages);
        Assert.Equal(global::Svg.ExternalType.None, global::Svg.SvgDocument.ResolveExternalElements);
        Assert.Equal(global::Svg.ExternalType.None, global::Svg.SvgDocument.ResolveExternalXmlEntites);
    }

    [Fact]
    public void Decoder_BytesThatAreNotSvg_AreLeftToTheOtherDecoders()
    {
        // Un PNG lo lee Skia: el decodificador de SVG ni se entera, y la imagen sale igual.
        using var bitmap = new SKBitmap(8, 8, SKColorType.Rgba8888, SKAlphaType.Opaque);
        bitmap.Erase(SKColors.Red);
        using var source = SKImage.FromBitmap(bitmap);
        using var encoded = source.Encode(SKEncodedImageFormat.Png, 100);
        using var cache = new SkiaPaintCache();

        var image = cache.Image(encoded.ToArray(), "image/svg+xml", 24, 24);

        Assert.Equal((8, 8), (image!.Width, image.Height));
    }
}
