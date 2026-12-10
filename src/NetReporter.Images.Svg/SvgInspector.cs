using System.Globalization;
using System.Text;
using System.Xml;
using SkiaSharp;

namespace NetReporter.Images.Svg;

/// <summary>
/// Primera pasada sobre un SVG que subió un usuario, con <see cref="XmlReader"/> y sin la librería
/// que lo dibuja: decide si es seguro entregárselo. Rechaza —no intenta reparar— lo que referencia
/// algo fuera del archivo, el contenido activo, las entidades de DTD y los documentos cuyo coste de
/// dibujo no está acotado por su tamaño (<c>&lt;use&gt;</c>, máscaras, patrones o marcadores en
/// cadena, filtros caros, dimensiones enormes).
/// <para>
/// Es la frontera de seguridad: la librería, por defecto, descarga <c>&lt;image&gt;</c> y
/// <c>&lt;use&gt;</c> remotos y lee archivos locales, y sus frenos son estáticos de todo el proceso
/// que otro código puede cambiar. No es un sandbox: acota los amplificadores conocidos, no garantiza
/// un tiempo máximo.
/// </para>
/// </summary>
internal static class SvgInspector
{
    private const string SvgNamespace = "http://www.w3.org/2000/svg";
    private const string XhtmlNamespace = "http://www.w3.org/1999/xhtml";

    /// <summary>Profundidad máxima de elementos anidados.</summary>
    internal const int MaxDepth = 64;

    /// <summary>Píxeles máximos, sumados, de las tramas incrustadas en <c>&lt;image&gt;</c> (64 MB decodificados).</summary>
    private const long MaxEmbeddedPixels = 4096L * 4096L;

    // Cada uso de un filtro o de una máscara pinta una capa aparte: cuenta como muchos elementos.
    private const int FilterWeight = 500;
    private const int MaskWeight = 100;
    private const int PatternWeight = 50;

    // --- Pila ---
    // El lector es recursivo y un desbordamiento de pila tumba el proceso: no hay catch que lo pare.
    // Medido con Svg.Skia 5.2.3 en una pila de 256 KB (la de un hilo de IIS de 32 bits; 1 MB o más en
    // el resto): aguanta ~165 elementos anidados (1,5 KB cada uno), ~33 <use>, símbolos o patrones
    // encadenados (~8 KB por salto), ~100 máscaras o recortes y ~45 primitivas en un mismo filtro
    // (5,6 KB cada una, y son hermanas, no anidadas). El camino más pesado que baja por hijos y
    // referencias se acota en unidades de «un elemento anidado», para quedar por debajo de ~128 KB.

    /// <summary>Peso máximo del camino más pesado que baja por hijos y referencias.</summary>
    internal const int MaxPathWeight = 80;

    /// <summary>Peso de seguir una referencia (<c>href="#id"</c>, <c>url(#id)</c>).</summary>
    private const int ReferenceWeight = 5;

    /// <summary>Peso de cada primitiva de un filtro: se evalúan en cadena.</summary>
    private const int FilterPrimitiveWeight = 4;

    /// <summary>Paréntesis y llaves anidados que se admiten en CSS: su lector también es recursivo (~300 niveles en 256 KB).</summary>
    private const int MaxCssNesting = 4;

    // --- CSS ---
    // El motor CSS del lector tiene costes que no dependen del tamaño de la hoja. Medido: un selector
    // descendiente de 30 partes sobre 60 grupos anidados, `rect~rect~…` sobre 200 hermanos o 26
    // pseudo-clases encadenadas tardan más de 25 s (retroceso exponencial); ~1400 combinadores
    // desbordan 256 KB de pila; var() se expande sin tope (4 usos por nivel, 12 niveles: 4,7 s); y cada
    // selector se prueba contra cada elemento (0,2–1,6 µs el par, ×5 con un descendiente).
    // Solo se admiten los selectores que escriben los editores: elemento, .clase, #id, sus
    // combinaciones, un descendiente o hijo, hasta dos «:» y listas con comas.

    /// <summary>Longitud máxima de un selector CSS (cada uno de los separados por comas).</summary>
    private const int MaxCssSelectorLength = 200;

    /// <summary>Selectores máximos entre todas las hojas de estilo.</summary>
    private const int MaxCssSelectors = 4000;

    /// <summary>
    /// Selectores × elementos máximos (los que llevan un combinador cuentan <see cref="CombinatorWeight"/>):
    /// alrededor de 1 s en el peor caso. Un logo de Illustrator ronda 30 clases × 300 elementos.
    /// </summary>
    private const long MaxCssMatches = 400_000;

    private const int CombinatorWeight = 5;

    private static readonly HashSet<string> ActiveElements = new(StringComparer.Ordinal)
    {
        "script", "foreignObject", "iframe", "object", "embed", "audio", "video", "canvas", "handler", "listener",
        // Animación: el estado inicial puede fijar un href, y este lector solo dibuja imágenes fijas.
        "animate", "animateColor", "animateMotion", "animateTransform", "set", "discard", "mpath",
    };

    // Fuentes SVG (un trazo por cada letra del texto), <tref> y recursos que ya nadie exporta.
    private static readonly HashSet<string> UnsupportedElements = new(StringComparer.Ordinal)
    {
        "font", "font-face", "font-face-src", "font-face-uri", "font-face-format", "font-face-name", "glyph", "missing-glyph",
        "hkern", "vkern", "altGlyph", "altGlyphDef", "altGlyphItem", "glyphRef", "tref", "cursor", "color-profile",
    };

    // Primitivas de filtro de coste proporcional a los píxeles. Quedan fuera las de coste no acotado
    // (feMorphology, feTurbulence, feConvolveMatrix, iluminación…) y feImage, que carga un recurso.
    private static readonly HashSet<string> AllowedFilterPrimitives = new(StringComparer.Ordinal)
    {
        "feGaussianBlur", "feOffset", "feColorMatrix", "feBlend", "feComposite", "feFlood", "feMerge", "feMergeNode",
        "feComponentTransfer", "feFuncR", "feFuncG", "feFuncB", "feFuncA", "feDropShadow",
    };

    // Elementos que crean su propio lienzo: un ancho o alto enorme ahí es memoria, no solo geometría.
    private static readonly HashSet<string> SizedElements = new(StringComparer.Ordinal)
    {
        "svg", "symbol", "pattern", "mask", "filter", "marker", "image",
    };

    private static readonly string[] RasterDataUriPrefixes =
    [
        "data:image/png;base64,", "data:image/jpeg;base64,", "data:image/jpg;base64,",
        "data:image/gif;base64,", "data:image/webp;base64,", "data:image/bmp;base64,",
    ];

    /// <summary>
    /// Ajustes del lector XML, los mismos para esta pasada y para la librería: la DTD se ignora (un
    /// DOCTYPE de Illustrator no impide leer, pero ninguna entidad se declara ni se resuelve), no hay
    /// resolutor de recursos y las instrucciones de proceso (<c>xml-stylesheet</c>) no pasan.
    /// </summary>
    public static XmlReaderSettings ReaderSettings() => new()
    {
        DtdProcessing = DtdProcessing.Ignore,
        XmlResolver = null,
        IgnoreComments = true,
        IgnoreProcessingInstructions = true,
        MaxCharactersInDocument = SvgImages.MaxBytes,
        MaxCharactersFromEntities = 1024,
        CloseInput = true,
    };

    /// <summary>True si los bytes pueden ser XML: empiezan por <c>&lt;</c> (tras BOM y espacios) o por un BOM UTF-16.</summary>
    public static bool LooksLikeMarkup(ReadOnlySpan<byte> data)
    {
        if (data.Length >= 2 && ((data[0] == 0xFF && data[1] == 0xFE) || (data[0] == 0xFE && data[1] == 0xFF))) return true;
        if (data.Length >= 3 && data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF) data = data[3..];
        foreach (var b in data)
        {
            if (b is (byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n') continue;
            return b == (byte)'<';
        }
        return false;
    }

    /// <summary>Revisa el documento sin dibujarlo. El tamaño del resultado queda en cero: lo da el lector.</summary>
    public static SvgImageCheck Inspect(byte[] data)
    {
        if (!LooksLikeMarkup(data)) return Reject(SvgImageIssue.NotSvg, null);
        if (data.Length > SvgImages.MaxBytes) return Reject(SvgImageIssue.TooLarge, null);

        var graph = new ReferenceGraph();
        var open = new int[MaxDepth + 1];
        var rootSeen = false;
        var styleDepth = -1;
        StringBuilder? css = null;
        long embeddedPixels = 0;

        try
        {
            using var reader = XmlReader.Create(new MemoryStream(data, writable: false), ReaderSettings());
            while (reader.Read())
            {
                switch (reader.NodeType)
                {
                    case XmlNodeType.Element:
                    {
                        var depth = reader.Depth;
                        var name = reader.LocalName;
                        if (!rootSeen)
                        {
                            if (name != "svg" || reader.NamespaceURI is not (SvgNamespace or "")) return Reject(SvgImageIssue.NotSvg, name);
                            rootSeen = true;
                        }
                        if (depth > MaxDepth) return Reject(SvgImageIssue.TooComplex, "depth");
                        if (graph.Count >= SvgImages.MaxElements) return Reject(SvgImageIssue.TooComplex, "elements");
                        if (reader.NamespaceURI == XhtmlNamespace) return Reject(SvgImageIssue.ActiveContent, name);
                        // Por nombre local, sea cual sea el espacio de nombres del elemento (metadatos de
                        // Inkscape, RDF…): no se depende de cómo los resuelva la librería.
                        if (ActiveElements.Contains(name)) return Reject(SvgImageIssue.ActiveContent, name);
                        if (UnsupportedElements.Contains(name)
                            || (name.StartsWith("fe", StringComparison.Ordinal) && name.Length > 2 && char.IsAsciiLetterUpper(name[2])
                                && !AllowedFilterPrimitives.Contains(name)))
                            return Reject(SvgImageIssue.Unsupported, name);

                        var node = graph.Add(depth > 0 ? open[depth - 1] : -1, name);
                        open[depth] = node;
                        var isEmpty = reader.IsEmptyElement;

                        if (reader.MoveToFirstAttribute())
                        {
                            do
                            {
                                var issue = InspectAttribute(reader, name, isRoot: depth == 0, graph, node, ref embeddedPixels);
                                if (issue is { } rejected) return rejected;
                            }
                            while (reader.MoveToNextAttribute());
                            reader.MoveToElement();
                        }

                        if (name == "style" && !isEmpty && styleDepth < 0) styleDepth = depth;
                        break;
                    }

                    case XmlNodeType.EndElement:
                        if (reader.Depth == styleDepth)
                        {
                            styleDepth = -1;
                            if (css is { Length: > 0 })
                            {
                                var issue = InspectCss(css.ToString(), graph.CssReferences, graph);
                                css.Clear();
                                if (issue is { } rejected) return rejected;
                            }
                        }
                        break;

                    case XmlNodeType.Text:
                    case XmlNodeType.CDATA:
                        // La hoja se revisa entera al cerrar <style>: partida con CDATA, comentarios o
                        // elementos, "@imp" + "ort" o "ur" + "l(" no se verían trozo a trozo.
                        if (styleDepth >= 0) (css ??= new StringBuilder()).Append(reader.Value);
                        break;

                    case XmlNodeType.EntityReference:
                        return Reject(SvgImageIssue.Malformed, "entity");
                }
            }
        }
        catch (XmlException)
        {
            // Una entidad sin declarar (la DTD se ignora) cae aquí, igual que el XML truncado. Illustrator
            // las declara para sus espacios de nombres al «Guardar como» conservando la edición.
            return Reject(SvgImageIssue.Malformed, data.AsSpan().IndexOf("<!ENTITY"u8) >= 0 ? "entity" : null);
        }

        if (!rootSeen) return Reject(SvgImageIssue.NotSvg, null);
        return graph.Evaluate() ?? new SvgImageCheck(SvgImageIssue.None, null, 0, 0);
    }

    private static SvgImageCheck Reject(SvgImageIssue issue, string? detail) => new(issue, detail, 0, 0);

    /// <summary>
    /// Revisa CSS: una hoja de <c>&lt;style&gt;</c> o un atributo <c>style</c>. La librería aplica las
    /// declaraciones como si fueran atributos, así que lo que se vigila en los atributos se vigila aquí.
    /// </summary>
    /// <param name="css">El texto CSS.</param>
    /// <param name="references">Dónde apuntar los <c>url(#id)</c> que aparezcan.</param>
    /// <param name="sheet">El grafo, para una hoja de estilos (cuenta sus selectores); null para un atributo <c>style</c>.</param>
    private static SvgImageCheck? InspectCss(string css, List<string> references, ReferenceGraph? sheet)
    {
        // Un escape de CSS (u\72l(…), @\69mport) esconde justo lo que se busca aquí.
        if (css.Contains('\\')) return Reject(SvgImageIssue.Unsupported, "css-escape");
        css = StripCssComments(css);
        // @import trae otra hoja de fuera; la de un logo no lo necesita.
        if (css.Contains("@import", StringComparison.OrdinalIgnoreCase)) return Reject(SvgImageIssue.ExternalReference, "@import");
        // Variables: var() se expande sin tope, y un logo impreso no tiene quien las defina.
        if (css.Contains("var(", StringComparison.OrdinalIgnoreCase)) return Reject(SvgImageIssue.Unsupported, "css-var");
        // href puesto desde CSS: un <use> que la revisión no vería.
        if (css.Contains("href", StringComparison.OrdinalIgnoreCase)) return Reject(SvgImageIssue.Unsupported, "css-href");
        if (CollectUrlReferences(css, references) is { } issue) return issue;
        // Una fuente declarada en la hoja: con url() ya se rechazó arriba; con local() pediría una fuente
        // del host que NetReporter no resuelve, y el texto saldría con otra letra sin avisar.
        if (css.Contains("@font-face", StringComparison.OrdinalIgnoreCase)) return Reject(SvgImageIssue.Unsupported, "css-font-face");

        var start = 0;
        int parentheses = 0, braces = 0;
        for (var i = 0; i <= css.Length; i++)
        {
            if (i < css.Length)
            {
                switch (css[i])
                {
                    case '(' when ++parentheses > MaxCssNesting:
                    case '{' when ++braces > MaxCssNesting:
                        return Reject(SvgImageIssue.Unsupported, "css-nesting");
                    case ')': parentheses = Math.Max(0, parentheses - 1); break;
                    case '}': braces = Math.Max(0, braces - 1); break;
                }
                if (css[i] is not ('{' or '}' or ';')) continue;
            }
            var declaration = css.AsSpan(start, i - start);
            start = i + 1;
            if (i < css.Length && css[i] == '{')
            {
                // Lo que precede a una llave es una lista de selectores, o el encabezado de una regla @
                // (que no se prueba contra los elementos).
                var prelude = declaration.Trim();
                if (prelude.IsEmpty || prelude[0] == '@') continue;
                foreach (var part in prelude.Split(','))
                {
                    var parts = SelectorParts(prelude[part]);
                    if (parts < 0) return Reject(SvgImageIssue.Unsupported, "css-selector");
                    sheet?.AddSelector(parts > 1 ? CombinatorWeight : 1);
                }
                continue;
            }
            var colon = declaration.IndexOf(':');
            if (colon <= 0) continue;
            var name = declaration[..colon].Trim();
            // Geometría desde CSS: vértices y lienzos que no se contarían.
            if (name.Equals("d", StringComparison.OrdinalIgnoreCase) || name.Equals("points", StringComparison.OrdinalIgnoreCase)
                || name.Equals("viewBox", StringComparison.OrdinalIgnoreCase))
                return Reject(SvgImageIssue.Unsupported, "css-geometry");
            if (name.Equals("width", StringComparison.OrdinalIgnoreCase) || name.Equals("height", StringComparison.OrdinalIgnoreCase))
            {
                var value = declaration[(colon + 1)..];
                var important = value.IndexOf('!');
                if (important >= 0) value = value[..important];
                if (TryParseLength(value, out var pixels) && (!double.IsFinite(pixels) || pixels > SvgImages.MaxDimension))
                    return Reject(SvgImageIssue.InvalidSize, "css-size");
            }
        }
        return null;
    }

    /// <summary>
    /// Partes de un selector (1 = sin combinador, 2 = un descendiente o hijo), o -1 si no es de los que
    /// se admiten: más de un combinador, hermanos (<c>~</c>, <c>+</c>), atributos (<c>[</c>), funciones
    /// (<c>:not(…)</c>, <c>:is(…)</c>), más de dos <c>:</c> o demasiado largo.
    /// </summary>
    private static int SelectorParts(ReadOnlySpan<char> selector)
    {
        selector = selector.Trim();
        if (selector.Length > MaxCssSelectorLength) return -1;
        int parts = 0, colons = 0;
        var inPart = false;
        foreach (var c in selector)
        {
            switch (c)
            {
                case '~' or '+' or '[' or ']' or '(' or ')':
                    return -1;
                case '>' or ' ' or '\t' or '\r' or '\n' or '\f':
                    inPart = false;
                    continue;
                case ':' when ++colons > 2:
                    return -1;
            }
            if (inPart) continue;
            inPart = true;
            if (++parts > 2) return -1;
        }
        return Math.Max(parts, 1);
    }

    private static string StripCssComments(string css)
    {
        var open = css.IndexOf("/*", StringComparison.Ordinal);
        if (open < 0) return css;
        var sb = new StringBuilder(css.Length);
        var position = 0;
        while (open >= 0)
        {
            sb.Append(css, position, open - position);
            var close = css.IndexOf("*/", open + 2, StringComparison.Ordinal);
            if (close < 0) return sb.ToString();
            position = close + 2;
            open = css.IndexOf("/*", position, StringComparison.Ordinal);
        }
        return sb.Append(css, position, css.Length - position).ToString();
    }

    private static SvgImageCheck? InspectAttribute(
        XmlReader reader, string element, bool isRoot, ReferenceGraph graph, int node, ref long embeddedPixels)
    {
        var name = reader.LocalName;
        var value = reader.Value;

        // onload, onclick…: en cualquier elemento y espacio de nombres.
        if (name.Length > 2 && name.StartsWith("on", StringComparison.OrdinalIgnoreCase) && reader.Prefix.Length == 0)
            return Reject(SvgImageIssue.ActiveContent, name);

        if (name == "id" && reader.Prefix.Length == 0)
        {
            graph.SetId(node, value);
            return null;
        }

        // xml:base cambiaría a qué documento apunta un "#id".
        if (name == "base" && reader.Prefix == "xml") return Reject(SvgImageIssue.ExternalReference, "xml:base");

        if (name == "href")
        {
            var target = value.Trim();
            // Un enlace <a> no carga nada: es navegación, y aquí solo se dibuja.
            if (target.Length == 0 || element == "a") return null;
            if (target[0] == '#')
            {
                if (!IsPlainFragment(target.AsSpan(1))) return Reject(SvgImageIssue.Unsupported, "reference");
                graph.AddReference(node, target[1..]);
                return null;
            }
            if (element == "image" && target.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                return InspectEmbeddedImage(target, ref embeddedPixels);
            return Reject(SvgImageIssue.ExternalReference, element);
        }

        // Los atributos de presentación no llevan prefijo (los de Inkscape sí, y ahí una ruta de
        // Windows es normal): en ellos una barra invertida solo puede ser un escape de CSS.
        if (reader.Prefix.Length == 0 && value.Contains('\\')) return Reject(SvgImageIssue.Unsupported, name);

        if (name == "style") return InspectCss(value, graph.ReferencesOf(node), null);
        if (reader.Prefix.Length == 0 && value.Contains("var(", StringComparison.OrdinalIgnoreCase)) return Reject(SvgImageIssue.Unsupported, "css-var");

        // fill="url(#g)", filter, clip-path, mask, marker-*…: solo referencias internas.
        if (value.Contains("url(", StringComparison.OrdinalIgnoreCase) && CollectUrlReferences(value, graph.ReferencesOf(node)) is { } issue)
            return issue;

        // Vértices, para los marcadores: se dibuja uno en cada uno. "h1h1h1…" son dos caracteres por vértice.
        if (name is "d" or "points")
            graph.AddVertices(node, value.Length / 2);

        if (name is "width" or "height" && (isRoot || SizedElements.Contains(element)))
        {
            if (!TryParseLength(value, out var pixels)) return null;
            if (!double.IsFinite(pixels) || pixels > SvgImages.MaxDimension || (isRoot && pixels <= 0))
                return Reject(SvgImageIssue.InvalidSize, name);
        }
        else if (name == "viewBox" && SizedElements.Contains(element))
        {
            if (!TryParseViewBox(value, out var x, out var y, out var width, out var height)
                || !(width > 0) || !(height > 0) || width > SvgImages.MaxDimension || height > SvgImages.MaxDimension
                || Math.Abs(x) > 1e6 || Math.Abs(y) > 1e6)
                return Reject(SvgImageIssue.InvalidSize, name);
        }
        return null;
    }

    /// <summary>
    /// Un <c>&lt;image&gt;</c> incrustado tiene que ser una trama de verdad y de tamaño razonable: un
    /// SVG dentro de otro se leería con los ajustes de la librería, no con los de aquí, y un PNG de
    /// pocos KB puede declarar decenas de miles de píxeles por lado.
    /// </summary>
    private static SvgImageCheck? InspectEmbeddedImage(string dataUri, ref long embeddedPixels)
    {
        var prefix = Array.Find(RasterDataUriPrefixes, p => dataUri.StartsWith(p, StringComparison.OrdinalIgnoreCase));
        if (prefix is null) return Reject(SvgImageIssue.Unsupported, "image");
        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(dataUri[prefix.Length..]);
        }
        catch (FormatException)
        {
            return Reject(SvgImageIssue.Unsupported, "image");
        }
        var info = bytes.Length > 0 ? SKBitmap.DecodeBounds(bytes) : SKImageInfo.Empty;
        if (info.Width <= 0 || info.Height <= 0) return Reject(SvgImageIssue.Unsupported, "image");
        embeddedPixels += (long)info.Width * info.Height;
        return embeddedPixels > MaxEmbeddedPixels ? Reject(SvgImageIssue.TooComplex, "image") : null;
    }

    /// <summary>
    /// Recoge los destinos de cada <c>url(…)</c> del texto. Rechaza el que no es una referencia interna
    /// (<c>#id</c>) y el que lo es pero con un id que la librería podría leer de otra manera.
    /// </summary>
    private static SvgImageCheck? CollectUrlReferences(string text, List<string> references)
    {
        var index = 0;
        while ((index = text.IndexOf("url(", index, StringComparison.OrdinalIgnoreCase)) >= 0)
        {
            index += 4;
            var close = text.IndexOf(')', index);
            var target = (close < 0 ? text.AsSpan(index) : text.AsSpan(index, close - index)).Trim().Trim("\"'").Trim();
            if (target.IsEmpty || target[0] != '#') return Reject(SvgImageIssue.ExternalReference, "url");
            if (!IsPlainFragment(target[1..])) return Reject(SvgImageIssue.Unsupported, "reference");
            references.Add(target[1..].ToString());
            if (close < 0) break;
            index = close;
        }
        return null;
    }

    /// <summary>
    /// Id que se resuelve igual aquí y en cualquier lector: letras y dígitos ASCII, <c>_ - . :</c>. Un
    /// <c>%31</c>, un espacio o un carácter que admita normalización podrían apuntar a otro elemento.
    /// </summary>
    private static bool IsPlainFragment(ReadOnlySpan<char> id)
    {
        if (id.IsEmpty) return false;
        foreach (var c in id)
            if (!char.IsAsciiLetterOrDigit(c) && c is not ('_' or '-' or '.' or ':')) return false;
        return true;
    }

    /// <summary>
    /// Longitud CSS absoluta en píxeles. False para lo que no fija un tamaño por sí solo: porcentajes,
    /// palabras clave (<c>auto</c>) y unidades que dependen del contexto.
    /// </summary>
    private static bool TryParseLength(ReadOnlySpan<char> value, out double pixels)
    {
        pixels = 0;
        var text = value.Trim();
        if (text.IsEmpty || text[^1] == '%') return false;
        var unitStart = text.Length;
        while (unitStart > 0 && char.IsAsciiLetter(text[unitStart - 1])) unitStart--;
        var unit = text[unitStart..];
        // "NaN", "Infinity" y "1e5" no llevan unidad: todo el texto es el número.
        if (!double.TryParse(text[..unitStart], NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
        {
            if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number)) return false;
            unit = default;
        }
        double factor;
        switch (unit)
        {
            case "" or "px": factor = 1; break;
            case "pt": factor = 96.0 / 72.0; break;
            case "pc": factor = 16; break;
            case "mm": factor = 96.0 / 25.4; break;
            case "cm": factor = 96.0 / 2.54; break;
            case "in": factor = 96; break;
            case "em" or "rem" or "ex" or "ch": factor = 16; break;
            default: return false;
        }
        pixels = number * factor;
        return true;
    }

    private static bool TryParseViewBox(string value, out double x, out double y, out double width, out double height)
    {
        x = y = width = height = 0;
        Span<Range> parts = stackalloc Range[5];
        var text = value.AsSpan();
        var count = text.SplitAny(parts, " ,\t\r\n", StringSplitOptions.RemoveEmptyEntries);
        return count == 4
               && Parse(text[parts[0]], out x) && Parse(text[parts[1]], out y)
               && Parse(text[parts[2]], out width) && Parse(text[parts[3]], out height);

        static bool Parse(ReadOnlySpan<char> s, out double number) =>
            double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out number) && double.IsFinite(number);
    }

    /// <summary>
    /// Árbol de elementos con sus referencias internas (<c>href="#id"</c>, <c>url(#id)</c>), para
    /// calcular cuántos elementos habría que dibujar una vez expandidas. Con diez niveles de diez
    /// <c>&lt;use&gt;</c> cada uno, 2 KB de SVG son diez mil millones de figuras.
    /// </summary>
    private sealed class ReferenceGraph
    {
        private const long Cap = SvgImages.MaxElements + 1L;

        private readonly List<Node> _nodes = [];
        // Sin distinguir mayúsculas y con todos los elementos de cada id: no se sabe cuál elige el
        // lector entre dos iguales, así que cuenta el más caro.
        private readonly Dictionary<string, List<int>> _ids = new(StringComparer.OrdinalIgnoreCase);

        private sealed class Node(string name)
        {
            public string Name { get; } = name;
            public int FirstChild = -1, LastChild = -1, NextSibling = -1;
            public List<string>? References;
            public int OwnVertices = 2;
            // Resultado de Visit, una vez por nodo:
            public bool Done, Visiting;
            public long Cost, Vertices;
            public int Height;
        }

        public int Count => _nodes.Count;

        /// <summary>Referencias <c>url(#id)</c> escritas en hojas de estilo: no se sabe a qué elementos aplican.</summary>
        public List<string> CssReferences { get; } = [];

        private int _selectors;
        private long _selectorWeight;

        /// <summary>Apunta un selector de una hoja de estilos: el lector lo prueba contra cada elemento.</summary>
        public void AddSelector(int weight)
        {
            _selectors++;
            _selectorWeight += weight;
        }

        public int Add(int parent, string name)
        {
            var index = _nodes.Count;
            _nodes.Add(new Node(name));
            if (parent >= 0)
            {
                var p = _nodes[parent];
                if (p.LastChild < 0) p.FirstChild = index;
                else _nodes[p.LastChild].NextSibling = index;
                p.LastChild = index;
            }
            return index;
        }

        public void SetId(int node, string id)
        {
            if (!_ids.TryGetValue(id, out var nodes)) _ids[id] = nodes = new List<int>(1);
            nodes.Add(node);
        }

        public List<string> ReferencesOf(int node) => _nodes[node].References ??= [];

        public void AddReference(int node, string id) => ReferencesOf(node).Add(id);

        public void AddVertices(int node, int vertices) => _nodes[node].OwnVertices = Math.Max(2, vertices);

        /// <summary>
        /// Null si el documento expandido cabe en los topes. Rechaza la referencia a un id que no
        /// existe (lo que no se sabe resolver no se le pasa al lector), los ciclos, las cadenas de
        /// referencias y los filtros demasiado largos, y el exceso de elementos.
        /// </summary>
        public SvgImageCheck? Evaluate()
        {
            if (_nodes.Count == 0) return null;
            if (_selectors > MaxCssSelectors || _selectorWeight * _nodes.Count > MaxCssMatches) return Reject(SvgImageIssue.TooComplex, "css");
            foreach (var node in _nodes)
            {
                if (node.References is not { } references) continue;
                foreach (var id in references)
                    if (!_ids.ContainsKey(id)) return Reject(SvgImageIssue.Unsupported, "reference");
            }
            foreach (var id in CssReferences)
                if (!_ids.ContainsKey(id)) return Reject(SvgImageIssue.Unsupported, "reference");

            if (!Visit(0, 0)) return Reject(SvgImageIssue.TooComplex, "references");
            var root = _nodes[0];
            var total = root.Cost;

            // Una regla CSS puede aplicar su url(#id) a cualquier elemento, a la profundidad que sea y
            // tantas veces como se dibuje: se supone que a todos.
            foreach (var id in CssReferences)
            {
                long cost = 0, markerCost = 0;
                foreach (var index in _ids[id])
                {
                    if (!Visit(index, root.Height - 1 + ReferenceWeight)) return Reject(SvgImageIssue.TooComplex, "references");
                    var target = _nodes[index];
                    if (target.Name == "marker") markerCost = Math.Max(markerCost, target.Cost);
                    else cost = Math.Max(cost, Weighted(target));
                }
                total += cost * root.Cost + markerCost * Math.Max(root.Vertices, root.Cost);
                if (total >= Cap) return Reject(SvgImageIssue.TooComplex, "references");
            }
            return null;
        }

        /// <summary>
        /// Calcula, una vez por nodo, lo que cuesta dibujarlo con sus referencias expandidas (elementos y
        /// vértices) y el peso del camino más pesado que baja de él. False en cuanto algo excede: un
        /// ciclo, un camino de más de <see cref="MaxPathWeight"/> o más de <see cref="Cap"/> elementos.
        /// <paramref name="depth"/> es el peso de lo que hay por encima en el camino actual; acota
        /// también la recursión de esta función.
        /// </summary>
        private bool Visit(int index, int depth)
        {
            var node = _nodes[index];
            if (node.Done) return depth + node.Height <= MaxPathWeight;
            if (node.Visiting || depth >= MaxPathWeight) return false;
            node.Visiting = true;

            long cost = 1, vertices = node.OwnVertices, markerCost = 0;
            // Peso de lo que cuelga del nodo, sin contarlo a él.
            int height = 0, children = 0;
            for (var child = node.FirstChild; child >= 0; child = _nodes[child].NextSibling)
            {
                if (!Visit(child, depth + 1)) return false;
                var c = _nodes[child];
                cost += c.Cost;
                vertices = Math.Min(Cap, vertices + c.Vertices);
                height = Math.Max(height, c.Height);
                children++;
                if (cost >= Cap) return false;
            }
            // Las primitivas de un filtro se evalúan en cadena: pesan todas, no solo la más honda.
            if (node.Name == "filter") height = Math.Max(height, (int)Math.Min(MaxPathWeight, (long)children * FilterPrimitiveWeight));

            if (node.References is { } references)
            {
                foreach (var id in references)
                {
                    long referenceCost = 0, referenceVertices = 0, referenceMarker = 0;
                    foreach (var targetIndex in _ids[id])
                    {
                        if (!Visit(targetIndex, depth + ReferenceWeight)) return false;
                        var target = _nodes[targetIndex];
                        height = Math.Max(height, ReferenceWeight - 1 + target.Height);
                        if (target.Name == "marker")
                        {
                            referenceMarker = Math.Max(referenceMarker, target.Cost);
                        }
                        else
                        {
                            referenceCost = Math.Max(referenceCost, Weighted(target));
                            referenceVertices = Math.Max(referenceVertices, target.Vertices);
                        }
                    }
                    cost += referenceCost;
                    vertices = Math.Min(Cap, vertices + referenceVertices);
                    markerCost = Math.Min(Cap, markerCost + referenceMarker);
                    if (cost >= Cap) return false;
                }
            }

            // Un marcador se dibuja en cada vértice de lo que hay debajo, también de lo heredado por <use>.
            cost += markerCost * vertices;
            if (cost >= Cap) return false;

            node.Cost = cost;
            node.Vertices = vertices;
            node.Height = height + 1;
            node.Visiting = false;
            node.Done = true;
            return depth + node.Height <= MaxPathWeight;
        }

        /// <summary>Coste de usar un elemento como destino de una referencia.</summary>
        private static long Weighted(Node target) => target.Name switch
        {
            // Un degradado no dibuja elementos: es una pintura.
            "linearGradient" or "radialGradient" or "stop" => 0,
            "filter" => target.Cost + FilterWeight,
            "mask" => target.Cost + MaskWeight,
            "pattern" => target.Cost + PatternWeight,
            _ => target.Cost,
        };
    }
}
