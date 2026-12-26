<div align="center">

[🇺🇸 English](README.md) · **🇪🇸 Español**

# 🧾 NetReporter

**Motor de reportes para .NET 10 con IR — un mismo template produce PDF, HTML, SVG, XLSX y tickets ESC/POS.**

[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?style=flat-square&logo=dotnet)](https://dotnet.microsoft.com/)
[![NuGet](https://img.shields.io/nuget/v/NetReporter?style=flat-square&logo=nuget&label=NuGet)](https://www.nuget.org/packages/NetReporter)
[![Tests](https://img.shields.io/badge/tests-935%20passing-22c55e?style=flat-square&logo=xunit)](#-tests)
[![License](https://img.shields.io/badge/license-MIT-22c55e?style=flat-square)](#-licencias)
[![Status](https://img.shields.io/badge/status-producción-22c55e?style=flat-square)](#-completado)

🎨 Designer visual · 🖥️ Visor web · 📄 PDF · 🌐 HTML · 🖼️ SVG · 📊 XLSX · 🧾 ESC/POS · 📦 Templates YAML · 📈 Gráficos · 🧮 Expresiones

</div>

---

## 🎬 Capturas

| 🎨 Designer — editas el YAML, ves la página | 🖥️ Visor — reportes dentro de tu app |
|---|---|
| [![NetReporter Designer: editor YAML, toolbox, preview SVG en vivo y el panel de propiedades de una tabla agrupada](docs/images/designer.jpg)](docs/images/designer.jpg) | [![Visor de NetReporter: la factura completa en su variante pastel, con miniaturas, zoom, impresión y descarga](docs/images/viewer.jpg)](docs/images/viewer.jpg) |
| **🧾 Ticket en rollo de 80 mm en el Designer** | **🖨️ Configuración de la impresora térmica en el visor** |
| [![Designer con el sample ticket-complete: página continua de 80 mm con logo, recuadro de cliente, QR y Code 128](docs/images/designer-ticket.jpg)](docs/images/designer-ticket.jpg) | [![Diálogo de impresora del visor: IP, puerto, papel, corte, copias, conversión a blanco y negro, gaveta](docs/images/viewer-escpos.jpg)](docs/images/viewer-escpos.jpg) |

> **Designer** (`tools/NetReporter.Designer`): editores YAML/datos a la izquierda, un toolbox del que arrastras o dibujas, y un preview SVG en vivo con la misma geometría que el PDF. Reglas, cuadrícula, guías inteligentes, multi-selección, copiar/pegar, deshacer/rehacer, zoom 25–400 % y export a PDF / HTML / XLSX / ESC/POS — todo sin recompilar.
> **Visor** (`NetReporter.Viewer`): una línea de ASP.NET Core (`app.MapNetReporterViewer(…)`) da a tus usuarios un visor paginado con miniaturas, zoom, impresión, descargas y un botón "imprimir ticket" para impresoras térmicas.

---

## 📚 Tabla de contenidos

1. [Novedades de la 1.13](#-novedades-de-la-113)
1. [Novedades de la 1.11](#-novedades-de-la-111)
1. [Novedades de la 1.10](#-novedades-de-la-110)
1. [Novedades de la 1.9](#-novedades-de-la-19)
1. [Novedades de la 1.8](#-novedades-de-la-18)
1. [Novedades de la 1.7](#-novedades-de-la-17)
2. [Novedades de la 1.6](#-novedades-de-la-16)
3. [Novedades de la 1.5](#-novedades-de-la-15)
4. [Novedades de la 1.4](#-novedades-de-la-14)
5. [Novedades de la 1.3](#-novedades-de-la-13)
6. [Novedades de la 1.2](#-novedades-de-la-12)
7. [Novedades de la 1.1](#-novedades-de-la-11)
8. [Filosofía y arquitectura](#-filosofía-y-arquitectura)
9. [Características](#-características)
10. [Pipeline visual](#-pipeline-visual)
11. [Stack tecnológico](#️-stack-tecnológico)
12. [Estructura del repo](#-estructura-del-repo)
13. [Quick start](#-quick-start)
13. [Native AOT y trimming](#-native-aot-y-trimming)
14. [Designer visual](#-designer-visual)
15. [Visor de reportes](#️-visor-de-reportes-netreporterviewer)
16. [Impresoras térmicas ESC/POS](#-impresoras-térmicas-escpos-netreporterescpos)
17. [Sintaxis del template YAML](#-sintaxis-del-template-yaml)
18. [Expresiones (DSL)](#-expresiones-dsl)
19. [Gráficos](#-gráficos)
20. [Renderers disponibles](#-renderers-disponibles)
21. [Tamaños de papel](#-tamaños-de-papel)
22. [Tests](#-tests)
23. [Limitaciones conocidas](#️-limitaciones-conocidas)
24. [Completado](#-completado)
25. [Roadmap](#️-roadmap)
26. [Licencias](#-licencias)

---

## 🆕 Novedades de la 1.13

**PDF reproducibles: la fecha del documento la pones tú, y se escribe en UTC.**

| Cambio | Detalle |
|---|---|
| `PdfRendererOptions.CreationDate` | El instante que va como fecha de creación y de modificación del PDF. Con la fecha propia del documento (la de emisión de una factura), el mismo documento da siempre los mismos bytes: sirve para guardar un hash, cachear o comparar |
| `PdfRendererOptions.TimeProvider` | El reloj de "ahora" cuando no hay `CreationDate` (`TimeProvider.System` por omisión); en tests, uno fijo |

### ⚠️ Cambios de comportamiento en la 1.13

1. **Las fechas del PDF se escriben en UTC (`+00'00'`).** SkiaSharp escribía la hora local con un desfase propio mal calculado: la hora local menos la UTC, sin dar la vuelta a medianoche ni contar minutos. Tokio a medianoche salía `-15'00'`; la hora de un día podía quedar en otro. Ahora el instante es el correcto y los bytes no dependen de la zona horaria del servidor. Se reescribe solo el desfase, con la misma longitud, así que la tabla de referencias del PDF sigue válida.

Los bytes de un mismo documento siguen dependiendo de la plataforma: Skia lee la misma fuente de forma distinta en macOS (CoreText) y en Linux (FreeType), y una letra que la fuente no trae se toma de una fuente del sistema. Para comparar PDF entre máquinas, compara el `RenderList` (textos y posiciones), no los bytes.

### ⚠️ Cambios de comportamiento en la 1.13.1

1. **El PDF dibuja juntos los textos de una tabla.** Los textos seguidos con la misma fuente, tamaño y color se escriben en un solo objeto de texto en lugar de uno por celda. Skia toma un lock de todo el proceso en cada texto que dibuja, así que los listados grandes frenaban a los demás documentos que se generaban a la vez. Un libro de ventas de 19,000 filas (contenedor Linux, 8 CPU) pasa de 3.4 a 9 reportes por segundo con 8 a la vez, y de 0.9 a 1.3 con uno solo; uno de 45 páginas ocupa 225 KB en lugar de 361. El orden de los textos en el archivo no cambia.
2. **El PDF recorta un texto solo cuando se sale de su caja**, la regla que ya seguía el SVG. El borde de un glifo que sobresale una fracción de punto de su avance (una cursiva, la «A» al inicio de una celda) ya no se corta. Los demás textos se ven igual.

`YamlDotNet` sube a 18.1.2, que corrige [GHSA-r5w3-c3gf-w53h](https://github.com/advisories/GHSA-r5w3-c3gf-w53h) (un documento YAML malicioso podía tumbar el proceso), y `Svg.Skia` a 6.0.0.

### ⚠️ Cambios de comportamiento en la 1.13.2

1. **El PDF pinta los fondos contiguos de las celdas de una fila como un solo rectángulo** cuando comparten color y alto, en vez de uno por columna. Ya no pueden aparecer las costuras finas que algunos visores llegan a mostrar entre las celdas de una fila alternada o de total; lo demás se ve igual y el orden de los textos en el archivo no cambia. Un libro de ventas de 38,825 filas y 13 columnas pasa de 7.0 a 6.0 MB y su PDF se escribe cerca de un 13 % más rápido. El SVG y el HTML no cambian, y `fullRowBackground` funciona como antes.

---

## 🆕 Novedades de la 1.11

**Native AOT y trimming** (todos los paquetes). Las aplicaciones publicadas con `PublishAot` o `PublishTrimmed` pueden usar NetReporter, incluidos los templates YAML y el visor. Ver [Native AOT y trimming](#-native-aot-y-trimming).

| Cambio | Detalle |
|---|---|
| YAML sin reflexión (`NetReporter.Templates`) | Los templates se leen y se reescriben con un contexto estático de YamlDotNet generado al compilar (`ReportYamlContext`) en lugar de reflexión. El mismo YAML de entrada da el mismo YAML de salida: la salida del rewriter es idéntica byte a byte en todas las plantillas de ejemplo y en los casos límite |
| JSON del visor sin reflexión (`NetReporter.Viewer`) | Los ajustes de impresora que manda el navegador se leen con la generación de código de System.Text.Json. Las mismas reglas que antes: nombres sin distinguir mayúsculas, y un cuerpo que no se puede leer significa "sin impresora del navegador" |
| `IsAotCompatible` en todos los paquetes | Los analizadores de trimming y AOT corren en cada compilación de las librerías, y cada ensamblado queda marcado como recortable |
| Tipo público nuevo `NetReporter.Templates.Schema.ReportYamlContext` | Infraestructura del serializador generado, oculta en IntelliSense; no necesitas usarlo |

AOT por sí mismo no cambia ninguna salida: es la misma con o sin AOT.

### ⚠️ Cambios de comportamiento en la 1.11

1. **PDF: las fuentes que traen bitmaps para tamaños chicos junto a sus contornos ahora se recortan.** Algunas fuentes de Microsoft incluyen bitmaps monocromos para tamaños chicos (tablas `EBDT`/`EBLC`) además de los contornos normales: Calibri, Cambria, Courier New (Regular), Lucida Console, MS Gothic, SimSun, y en macOS PT Sans. El recorte las trataba como fuentes de solo bitmaps y las embebía completas: en Windows, Calibri sumaba unos 1.6 MB a cada PDF que la usaba, y Courier New unos 800 KB. Ahora se recortan y se descartan los bitmaps, como ya pasaba con las tablas equivalentes de Apple (`bdat`/`bloc`); los visores de PDF dibujan los contornos. El texto se ve igual (mismos avances y contornos; las páginas se rasterizan idénticas) y los archivos pesan mucho menos: una página en Courier New Regular y Bold pasó de 426 KB a 48 KB. Una fuente que solo trae bitmaps (sin contornos para el texto usado) se sigue embebiendo completa.

### ⚠️ Cambios de comportamiento en la 1.11.1

1. **Una fuente que falta ya no cae en una tipografía de otra clase.** Cuando el host no tenía la familia pedida, ni su equivalente métrico, ni el genérico, se usaba la fuente por defecto del sistema, fuera cual fuera. Dos casos salían mal:
   - **Linux con `SkiaSharp.NativeAssets.Linux.NoDependencies` y fuentes en `/usr/share/fonts`** (por ejemplo `fonts-liberation`), sin `LiberationFonts.Register()`: ese native lee la carpeta sin fontconfig, así que nadie asocia Arial o `sans-serif` a Liberation Sans, y su fuente por defecto es Liberation Mono. **Todo texto en Helvetica, Arial o sans-serif salía en monoespaciada**, más ancho, con otros saltos de línea y sin ningún error. Ahora resuelven a Liberation Sans, Courier a Liberation Mono y Times a Liberation Serif: las mismas fuentes, y los mismos PDF, que en un host con fontconfig.
   - **macOS y Windows: una familia monoespaciada o serif que no está instalada** (`Consolas` o `Fira Mono` en un Mac, `monospace`, `serif`) salía en la sans por defecto (Helvetica en macOS, Segoe UI en Windows). Ahora recibe Courier New o Times New Roman.

   La resolución prueba además Liberation Sans/Mono/Serif como equivalentes métricos de Arial/Courier New/Times New Roman, y solo acepta pronto la fuente por defecto cuando es de la clase pedida. Una familia sans-serif que no está instalada sigue recibiendo la fuente por defecto, y las familias instaladas y los hosts con fontconfig resuelven igual que antes (todas las plantillas de ejemplo dan exactamente los mismos bytes en macOS y en Linux con fontconfig).

## 🆕 Novedades de la 1.10

**Celdas de tabla y encabezados de grupo que se envuelven** (`NetReporter.Core`, `NetReporter.Templates`).

```yaml
- type: table
  rows: "$.lineas"
  groupBy: "$.descripcion"
  groupHeader: { height: 11, content: "{{ #group }}", wordWrap: true }   # un nombre de producto largo ocupa dos renglones
  columns:
    - { header: "Descripción", binding: "$.descripcion", width: 120, wordWrap: true }
    - { header: "Importe",     binding: "$.importe",     width: 60,  align: right }
```

| Cambio | Detalle |
|---|---|
| `wordWrap` en una columna (`TableColumn<TRow>.WordWrap`) | El texto de la celda se parte por palabra (por carácter si una palabra no cabe en la celda) en vez de recortarse, y **la fila crece** hasta su celda envuelta más alta: relleno + renglones × alto de renglón, nunca menos que `rowHeight`. Fondos, reglas y separadores toman el alto crecido, las demás celdas quedan arriba de la fila, y una fila crecida que no cabe pasa entera a la página siguiente |
| `wordWrap` en un encabezado de grupo (`GroupHeader.WordWrap`) | Lo mismo para el encabezado: crece en vez de recortarse, y el keep-with-next cuenta su alto crecido |
| Apagado por omisión | Una celda o un encabezado que cabe en un renglón se dibuja **exactamente** igual que sin la opción (los mismos comandos): encenderla sólo cambia lo que antes se recortaba. XLSX es semántico y la ignora: la celda ya tiene el texto entero. Una plantilla con `wordWrap` leída por una versión anterior carga igual (las claves desconocidas se ignoran) y recorta como antes |

Sin cambios de comportamiento: sin `wordWrap` no se mueve nada.

## 🆕 Novedades de la 1.9

**Imágenes SVG, e imágenes que nunca abortan un documento** (`NetReporter.Images.Svg` — paquete nuevo, opt-in; `NetReporter.Svg`, `NetReporter.Xlsx`, `NetReporter.Viewer`).

```csharp
SvgImages.Register();                                    // paquete NetReporter.Images.Svg — una vez, al arrancar

byte[] xlsx = new XlsxRenderer().Render(report, new XlsxRenderOptions
{
    ImageConverter = SkiaImages.Converter                // SVG / ICO → PNG para el libro
});
```

| Cambio | Detalle |
|---|---|
| 📦 **`NetReporter.Images.Svg`** (paquete nuevo, opt-in) | Un elemento `image` cuyo origen es un SVG (el logo de la empresa, normalmente) se dibuja en **PDF, SVG por página (visor y Designer), ESC/POS y XLSX**; el HTML ya lo mostraba. El SVG se pasa a una trama **una vez por documento** —300 ppp de la caja del elemento, lado mayor hasta 2048 px— y todas las salidas usan esa trama: no queda como vector en el PDF. Se lee con [Svg.Skia](https://github.com/wieslawsoltes/Svg.Skia); el `<text>` usa las fuentes de `SkiaFonts` (también las registradas), así que funciona en hosts sin fuentes del sistema. No está en el meta-paquete `NetReporter`; sin `SvgImages.Register()` una imagen SVG se omite, como antes. `Register()` además apaga, **para todo el proceso**, la carga de archivos externos del propio lector (`Svg.SvgDocument.ResolveExternalImages` / `ResolveExternalElements` / `ResolveExternalXmlEntites` = `None`): afecta a una aplicación que use Svg.Skia o SVG.NET para otra cosa |
| 🛡️ **El SVG es entrada no confiable** | Antes de que el lector lo vea, el documento se revisa y se **rechaza —la imagen se omite, el documento sale completo—** si referencia algo fuera del archivo (`http`, `file`, una ruta relativa, `@import`, `@font-face`, otro SVG), si trae script, manejadores de eventos, animación o `foreignObject`, si usa entidades de DTD, o si es desproporcionado: más de 2 MB, más de 32 768 px, más de 50 000 elementos una vez expandidos `<use>`, patrones, máscaras, marcadores y filtros, cadenas de referencias o filtros tan largos que amenazan la pila, o CSS más allá de selectores simples (ver [Limitaciones conocidas](#️-limitaciones-conocidas)). `SvgImages.Check(bytes)` devuelve el motivo (`SvgImageIssue`), para que la aplicación valide el archivo **cuando el usuario lo sube** en vez de descubrir en el reporte que falta el logo |
| `SkiaImages`, `ISkiaImageDecoder` (`NetReporter.Svg`) | El punto de extensión que hay detrás: primero los códecs de Skia, y los decodificadores registrados solo para lo que Skia no lee. `SkiaImages.Converter` es el `IImageConverter` (a PNG) para el XLSX |
| `XlsxRenderOptions.ImageConverter` | Pasa a PNG las imágenes que ClosedXML no lee (SVG, ICO). El visor, el visor de escritorio y el Designer lo ponen solos; **el código que llama a `XlsxRenderer` directamente tiene que pasarlo** (`NetReporter.Xlsx` no depende de Skia) |
| Designer | El selector de imagen acepta `.svg`, y dice por qué cuando el SVG se rechaza |

### ⚠️ Cambios de comportamiento en la 1.9

1. **XLSX: una imagen que el libro no puede llevar ya no aborta la exportación.** ClosedXML lanza con los formatos que no conoce (SVG, ICO: *Unable to determine the format of the image*) y se perdía el libro entero. Ahora la imagen pasa por `ImageConverter` si lo hay y se omite si no; todo lo demás se exporta.
2. **XLSX respeta `fit`.** Las imágenes se estiraban a los límites del elemento. Con `fit: contain` (el valor por defecto) ahora conservan su proporción dentro de los límites, ancladas a la celda; `fit: fill` estira como antes.
3. **Visor: el endpoint de imágenes solo sirve tramas.** Una imagen que nadie puede decodificar ya no se referencia en la página ni se sirve (404), y ni las páginas ni el endpoint de imágenes llevan nunca un SVG como SVG: un archivo servido desde el origen de la aplicación y abierto directamente podría ejecutar script. Con `NetReporter.Images.Svg` registrado el endpoint sirve la trama PNG del SVG. La **exportación HTML** no cambia: incrusta los bytes originales, sin revisar, como `data:` URI dentro de `<img>`, donde los navegadores no ejecutan script ni cargan nada externo.
4. **Una ruta de archivo `.svg` o `.ico` recibe su propio tipo MIME** (`image/svg+xml`, `image/x-icon`) en lugar de `image/png`. El renderer HTML escribe ese tipo en el `data:` URI, así que un SVG cargado desde un archivo ahora también se ve en HTML.

## 🆕 Novedades de la 1.8

**Exportación CSV** (`NetReporter.Core`, `NetReporter.Viewer`; aditivo).

| Cambio | Detalle |
|---|---|
| `CsvRenderer` (`NetReporter.Core.Export`) | Exportación de datos de un reporte: su **primera tabla** (en el orden de las bandas, sin las bandas ocultas) como CSV — encabezados, una línea por fila con los valores crudos en formato invariante (`1234.5`, `2026-11-03 08:30:00`), las tablas agrupadas aplanadas y el `Summary` como última línea. UTF-8 con BOM, comillas según RFC 4180 y protección contra inyección de fórmulas (`=`, `@`, `+`/`-` no seguidos de un dígito llevan un `'` delante) |
| `ViewerFormats.Csv` | El menú de descargas del visor ofrece **CSV** (`…/export/csv`, `text/csv`) cuando el reporte tiene una tabla. `ViewerFormats.All` ahora lo incluye: los hosts que fijan `options.Formats` explícitamente no cambian; los que usan el valor por defecto ganan la opción. `options.CsvOptions` lo ajusta, y `OnExport` recibe `"csv"` como con cualquier otro formato |

**1.8.1:** el menú de descargas no mostraba nada cuando la barra de herramientas estaba en el borde derecho: la barra se desplaza en horizontal en pantallas estrechas (`overflow-x: auto`), y eso recortaba el menú que cuelga debajo. El menú ahora vive fuera de la barra y se abre alineado a la derecha bajo el botón de descarga.

**1.8.2:** en el visor, el texto recortado (una celda o un encabezado que desborda) desaparecía a partir de la página 2: cada página numeraba los ids de sus `clipPath` desde `c1` y, como todas las páginas viven en el mismo documento, `url(#c1)` resolvía al recorte de la página 1. Los ids ahora llevan el número de página (`p2c1`).

## 🆕 Novedades de la 1.7

**Ganchos del visor para aplicaciones con varios clientes** (`NetReporter.Viewer`, solo suma: el código existente se comporta igual).

| Cambio | Detalle |
|---|---|
| Parámetros de ruta en el prefijo | `app.MapNetReporterViewer("/c/{tenant}/viewer", …)`: cada URL que entrega el visor (página, script, apertura, páginas, imágenes, exportaciones) lleva los valores de esta petición, y un documento abierto bajo un cliente no se sirve bajo otro |
| `options.DocumentOwner` | Clave del usuario dueño del documento (por defecto `User.Identity.Name`). Usa un id estable cuando los nombres visibles se pueden repetir |
| `ReportRequest.Formats` | El resolvedor acota los formatos de descarga de un reporte; el menú y el endpoint de exportación lo respetan (nunca más que `options.Formats`) |
| `ReportRequest.State` + `options.OnExport` | El resolvedor adjunta cualquier objeto al abrir; `OnExport` lo recibe con el formato, el tamaño y si fue descarga o el PDF para imprimir. Para la auditoría: si el gancho lanza, no se envía nada (500). No se llama en `POST …/print` (ESC/POS) |
| `options.LanguageResolver`, `options.HeadHtmlResolver` | Idioma por petición (la preferencia del usuario) y marcado extra en el `<head>` (una hoja de tema) del visor de página completa |

### ⚠️ Cambios de comportamiento en la 1.6.3

1. **Los códigos QR con texto fuera de ASCII se codifican en UTF-8, con marca ECI.** Antes ZXing los escribía en ISO-8859-1 sin decirlo: un lector que adivina la codificación (muchos teléfonos lo hacen) mostraba `Ferreter�a` por `Ferretería`, y lo que Latin-1 no tiene (`€`, `日本`) ni se podía codificar. El QR de ese texto tiene ahora otros módulos (y puede ser una versión más grande). Un texto sólo ASCII no lleva marca: su QR es el mismo de antes, módulo por módulo.

## 🆕 Novedades de la 1.6

**Control de huérfanos en tablas.** Una tabla que pagina por fila ya no empieza con solo su encabezado — y, dentro de una banda de detalle, el título de la sección que va arriba — al pie de una página con todas las filas en la siguiente.

| Cambio | Detalle |
|---|---|
| 📄 **`minRowsBeforeBreak`** (tabla, `2` por defecto) | El encabezado y esa cantidad de filas (más los primeros encabezados de grupo) deben caber donde empieza la tabla; si no, la tabla empieza en la página siguiente. En una banda de detalle, los elementos arriba de la primera tabla (su título) se mueven con ella |
| 🧾 **Las tablas cortas no se parten** | Una tabla con `minRowsBeforeBreak` filas o menos se mantiene junto con su `summary`, así que una tabla de dos líneas nunca deja su total en la página siguiente |
| 🖱️ **Designer** | Campo **Filas mínimas antes del salto** en el drawer de la tabla (ver [Designer visual](#-designer-visual)) |
| 🧪 **Sample** | `orphan-control.yaml` (cartera vencida por zona), que también se renderiza con el control apagado como `orphan-control-off.pdf` para comparar |

El chequeo corre una vez por banda de detalle y por tabla, nunca por fila: el tiempo de layout y las asignaciones no cambian (benchmarks de una tabla de 50 000 filas y de 2 000 secciones, dentro del ruido). Ver [Sintaxis del template YAML](#-sintaxis-del-template-yaml).

### ⚠️ Cambios de comportamiento en la 1.6

1. **Las tablas aplican control de huérfanos por defecto** (`minRowsBeforeBreak: 2`; salió primero en la 1.5.3). Una sección cuyo título y encabezado de tabla quedaban solos al pie de una página ahora empieza en la siguiente, y una tabla de dos filas o menos se mueve entera con su `summary`, así que los saltos de página — y a veces la cantidad de páginas — pueden cambiar. No afecta a las tablas que empiezan al tope de una página, a las tablas lado a lado (`suppressAdvance`) ni a las páginas continuas de rollo. Con `minRowsBeforeBreak: 0` (o `MinRowsBeforeBreak = 0` en C#) se conserva la paginación anterior.
2. `ITableLayoutHints` ganó `MinRowsBeforeBreak` y `StartHeight`. `TableElement<TRow>` los implementa; una implementación propia de esa interfaz debe agregarlos.
3. **Desde la 1.6.1, los charts verticales con muchas categorías (`bar`, `line`, `area`) bajan un poco sus etiquetas de categoría.** Cuando una etiqueta es más ancha que su slot (muchas categorías, p. ej. 90 fechas diarias), la primera se extiende a la izquierda del eje de valores, bajo la etiqueta del tick inferior ("0"), y se pisaban por cerca de un punto — más con fuentes de interlineado más alto, como Helvetica en macOS. En ese caso la fila de categorías empieza ahora media línea debajo del eje en vez de a 3 pt, y el área del gráfico queda unos 3 pt más baja. Los charts cuya primera etiqueta no llega a la columna de ticks se ven exactamente igual que en la 1.6.0.

---

## 🆕 Novedades de la 1.5

**Gráficos con un look moderno.** Tres opciones nuevas para gráficos — apagadas por defecto, así que los templates existentes se ven exactamente igual que antes:

| Cambio | Detalle |
|---|---|
| 🟦 **Barras redondeadas** (`barRadius`) | `bar` / `horizontalBar` redondean el extremo libre de cada barra (solo el segmento exterior si están apiladas), limitado a la mitad del grosor de la barra |
| 🔲 **Tarjeta del gráfico redondeada** (`cornerRadius`) | El `fill` / `borderLine` del gráfico tiene esquinas redondeadas, para combinar con tarjetas KPI redondeadas |
| 🎨 **Colores suaves** (`colorScheme: soft`) | Paleta de tonos medios suaves (claros pero no deslavados) para las series sin color explícito, con etiquetas oscuras dentro de las porciones y de las barras apiladas |
| 🖱️ **Designer** | Nuevo bloque **Apariencia** en el panel del gráfico: colores intensos/suaves, radio de barras, color de fondo (se puede quitar) y su radio. Las series nuevas ya no fijan el color de la paleta en el YAML, así que cambiar de esquema las recolorea |

Son comandos de dibujo normales con un radio, así que el costo de render no cambia y PDF, SVG, HTML y ESC/POS se ven igual. El sample `sales-dashboard` usa las tres. Ver [Gráficos](#-gráficos).

### ⚠️ Cambios de comportamiento en la 1.5

1. **Desde la 1.5.1 `colorScheme: soft` usa colores más vivos.** Los pasteles de la 1.5.0 se veían deslavados impresos; `ChartElement.SoftPalette` ahora son tonos medios suaves (`#5B9BEA`, `#F5A25D`, `#4CC495`, `#F07B7B`, `#9B87E8`, `#4FBFD6`, `#EC7FB5`, `#A6CF5A`), todos con contraste ≥ 4.5:1 contra las etiquetas oscuras interiores. Los gráficos con `colorScheme: soft` sin `palette:` ni `color:` explícito cambian de color; para conservar los anteriores, fíjalos en `palette:`. Los gráficos con el esquema por defecto no cambian.

---

## 🆕 Novedades de la 1.4

**Un visor de reportes para tu aplicación, y un escritor de SVG que escala.**

| Cambio | Detalle |
|---|---|
| 🖥️ **`NetReporter.Viewer`** (paquete nuevo, opt-in) | `app.MapNetReporterViewer("/reports", …)` sirve un visor paginado y con zoom para los usuarios finales de una app ASP.NET Core: navegación de páginas, miniaturas, impresión, descarga en PDF/XLSX/HTML. Las páginas son SVG escritos bajo demanda e incrustados por el web component `<netreporter-viewer>` (sin CDN), así que el texto se puede seleccionar y buscar; las imágenes van por URL, así que un logo en todas las páginas se descarga una vez. Ver [Visor de reportes](#️-visor-de-reportes-netreporterviewer) |
| ⚡ **SVG escrito directamente** | `SvgRenderer` ya no dibuja a través del canvas SVG de Skia, que reconstruía la tabla glifo→Unicode de toda la fuente en cada texto (coste proporcional al número de glifos, bajo un lock global) y recodificaba cada imagen en PNG en cada página. Un documento de 18 páginas y 600 filas pasó de 96 ms a 9.7 ms en Linux (358 → 10 ms en macOS), y 8 hilos renderizan 1 060 docs/s en vez de 12.6. Misma geometría que el PDF (`PageGeometry` se comparte con el pintor del PDF; un test compara cada posición de glifo con el canvas de Skia) |
| 🧾 **Rollo de papel + ESC/POS** (paquete nuevo `NetReporter.EscPos`, opt-in) | `PageSetup.Roll80` / `Roll58` / `Roll(ancho)` (`page.size: roll80`) son páginas continuas: sin saltos de página, el layout devuelve una página cuya altura es la del contenido. `EscPosRenderer` la rasteriza con el pintor del PDF y emite bloques `GS v 0` con alimentación, corte y gaveta (2.2 ms por ticket); `EscPosTcpPrinter` los manda por TCP 9100 y lee el estado de la impresora (`DLE EOT`). El Designer exporta `.escpos`; el Visor ofrece la descarga y un botón "imprimir ticket" que consulta la impresora antes. Todo se configura en tiempo de ejecución. Ver [Impresoras térmicas ESC/POS](#-impresoras-térmicas-escpos-netreporterescpos) |
| 🎨 **Designer** | Inserta elementos arrastrando una herramienta a cualquier punto de la hoja (márgenes y huecos caen en la banda más cercana) o haciendo clic en la herramienta y luego clic/dibujando en la hoja; el drawer de propiedades es una columna junto a la hoja en vez de taparla; editor redimensionable/plegable, editores CodeMirror con líneas de error y enlace elemento ↔ YAML, navegador de páginas, vista limpia, zoom alrededor del cursor, reglas, cuadrícula, guías inteligentes y selector ES/EN. Ver [Designer visual](#-designer-visual) |

### ⚠️ Cambios de comportamiento en la 1.4

1. **Cambió el marcado del SVG** (el dibujo no). Las páginas empiezan con `<svg xmlns=… width height viewBox>` (sin declaración XML), el texto es `<text xml:space="preserve" x="x₁ x₂ …" y="línea base">` con una x por carácter, `font-family` lista la familia pedida, la que realmente se usó y la genérica (`"Helvetica, 'Liberation Sans', sans-serif"`) para que el navegador elija la mejor que tenga, las imágenes incrustan sus bytes **originales** (sin recodificar a PNG), solo se emite `clipPath` cuando un texto se sale de su caja, y los números llevan tres decimales. Lo que parseara la salida anterior de Skia (ids `cl_N`, `<?xml`, posiciones separadas por comas) debe actualizarse; el preview del Designer y el visor ya lo hacen.
2. Un trazo de grosor 0 se dibuja de 0.5 pt en SVG (Skia dibujaba una línea de un píxel).
3. **Desde la 1.4.3 los paquetes dependen entre sí con versión exacta** (`NetReporter.Pdf` 1.4.3 exige `NetReporter.Core` `[1.4.3]`, antes `>= 1.4.3`). Referenciar dos paquetes `NetReporter.*` con versiones distintas ahora es un error de restore (NU1107/NU1608) en vez de una mezcla silenciosa; actualízalos todos juntos.

---

## 🆕 Novedades de la 1.3

**Servidores sin fuentes del sistema.** Con el native `SkiaSharp.NativeAssets.Linux.NoDependencies` (sin fontconfig), o
en un contenedor sin fuentes instaladas, Skia no ve ninguna fuente: hasta la 1.2 el PDF salía **sin texto y sin ningún
error**, y cada texto tomaba un camino lento carácter por carácter que serializaba los renders concurrentes. Ahora la
aplicación puede cargar las fuentes ella misma:

```csharp
// Al arrancar, antes del primer render
LiberationFonts.Register();                              // paquete NetReporter.Fonts.Liberation
// y/o fuentes propias
SkiaFonts.RegisterFontDirectory("/opt/miapp/fuentes");   // todos los .ttf/.otf/.ttc
SkiaFonts.RegisterFont("/opt/miapp/fuentes/Marca-Bold.ttf");
SkiaFonts.RegisterFont(stream, family: "Marca");         // alias opcional para usar en fontFamily
```

| Cambio | Detalle |
|---|---|
| 🔤 **`SkiaFonts.RegisterFont` / `RegisterFontDirectory`** | Cargan fuentes desde un archivo, un stream, un `byte[]` o un directorio sin pasar por el administrador de fuentes del sistema. Una familia registrada gana sobre una del sistema con el mismo nombre, y las registradas también cubren los genéricos (`sans-serif` / `serif` / `monospace`) y el respaldo por carácter antes que las del sistema. Registrar al arrancar: un documento que se esté generando mientras se registra una fuente puede medir con una y pintar con otra |
| 📦 **`NetReporter.Fonts.Liberation`** (paquete nuevo, opt-in) | Liberation Sans, Serif y Mono 2.1.5 en sus cuatro estilos, embebidas en el ensamblado (SIL OFL 1.1, ~4.4 MB). Compatibles en métricas con Arial/Helvetica, Times New Roman y Courier New, así que los saltos de línea coinciden con Windows/macOS. `LiberationFonts.Register()` es idempotente. No forma parte del meta-paquete `NetReporter` |
| ⛔ **Cancelación** | `LayoutEngine.Layout(report, cancellationToken)`, `PdfRenderer.Render(list, cancellationToken)`, `SvgRenderer.Render(list, cancellationToken)` y `HtmlRenderer.Render(list, options, cancellationToken)` lanzan `OperationCanceledException` en cuanto se cancela el token (se revisa por banda de detalle, por fila de tabla y por página). Pasa `HttpContext.RequestAborted` para que un cliente que se rinde libere su lugar. Las sobrecargas existentes no cambian |

### ⚠️ Cambios de comportamiento en la 1.3

1. **Sin ninguna fuente utilizable → `InvalidOperationException`** desde `SkiaFonts.Resolve` (y por lo tanto desde `SkiaTextMeasurer`, `SvgRenderer` y `PdfRenderer`), en vez de un PDF sin texto. Solo ocurre cuando ni las fuentes registradas ni el sistema dan una fuente con glifos; el mensaje explica cómo resolverlo.
2. **Linux con fontconfig pero solo `fonts-liberation` instalada** (sin DejaVu): ahí fontconfig no resuelve ni los genéricos ni una fuente por defecto, así que cualquier `fontFamily` que no fuera Helvetica/Arial/Courier/Times (o sus nombres Liberation) recibía una fuente vacía, es decir, **sin texto**. Ahora la resolución cae a una familia instalada del mismo tipo (`sans-serif` / `serif` / `monospace`) y, si no hay, a cualquier familia instalada. Los hosts donde el texto ya salía no cambian.
3. Con fuentes registradas, una familia que el host no tiene resuelve a una registrada del mismo genérico antes que al genérico del sistema (p. ej. "Helvetica" en un host con fontconfig y DejaVu va a Liberation Sans en vez de DejaVu Sans una vez llamado `LiberationFonts.Register()`). Si no registras fuentes, nada cambia.

---

## 🆕 Novedades de la 1.2

**El renderer PDF ya no depende de QuestPDF: generar PDFs no requiere ninguna licencia de terceros.** `PdfRenderer`
escribe el documento con el backend PDF propio de SkiaSharp (`SKDocument`) y dibuja cada página con `SkiaPagePainter`,
el mismo pintor del renderer SVG. La API pública no cambia: `new PdfRenderer().Render(layout)`.

| Cambio | Detalle |
|---|---|
| 📉 **Fuentes recortadas** | Cada fuente se embebe solo con los glifos que usa el documento. Los nativos de SkiaSharp en NuGet no pueden recortar (embeben ~200 KB por variante), así que NetReporter incluye su propio recortador TrueType. Una factura típica pesa 35–70 KB |
| 🔤 **Fuentes de respaldo** | Un carácter que no existe en la fuente pedida (p. ej. `▸` en Helvetica) se mide y se dibuja con una fuente del sistema que sí lo tiene, en lugar de desaparecer |
| 🐧 **Fuentes en Linux** | La resolución de fuentes conserva negrita/cursiva para familias que el host no tiene, y el texto se mide con métricas lineales (sin hinting) |
| ⚡ **Render en paralelo** (1.2.4) | Renderizar varios documentos a la vez era *más lento* que de uno en uno: medir y colocar cada texto tomaba el lock global del strike cache de Skia. Ahora los avances de los glifos salen de una tabla compartida por el proceso (`GlyphAdvances`), el texto se dibuja como glifos ya posicionados, y las fuentes, imágenes decodificadas y pinturas se cachean por documento (`SkiaPaintCache`). La salida es idéntica byte a byte. En un contenedor Linux con 14 vCPU, 4 renders concurrentes pasaron de 105 a 293 documentos/s y 8 de 64 a 348 (en un Mac de 10 núcleos: 66 → 235 y 56 → 179); un render solo también es un 25–50 % más rápido |

### ⚠️ Cambios de comportamiento en la 1.2

La salida PDF cambia. Revisa esto antes de actualizar un despliegue en producción:

1. **Quita `QuestPDF.Settings.License = …` de tu código.** `NetReporter.Pdf` ya no referencia QuestPDF, así que esa línea deja de compilar salvo que tu proyecto referencie QuestPDF por su cuenta.
2. **El texto del PDF usa la fuente con la que midió el layout.** Hasta la 1.1, QuestPDF volvía a interpretar el SVG de cada página y dibujaba el texto con su Lato incluida, posicionada con las métricas de la fuente medida: espaciado irregular ("Dis tribuidora") y semibold en lugar de negrita. Ahora el PDF muestra el `fontFamily` real (Helvetica, Arial…), así que cambian la forma y el peso de las letras.
3. **Los caracteres que no existen en una fuente usan una fuente de respaldo del sistema** en el PDF, el SVG y `SkiaTextMeasurer`. Antes desaparecían del PDF; ahora ocupan espacio, así que un texto que los contenga puede partirse distinto.
4. **Linux: las fuentes conservan el peso pedido y se miden con métricas lineales.** Una familia que el host no tiene (Helvetica, Courier y Times no suelen existir en Linux) se resolvía a la fuente por defecto *en regular*, con avances redondeados a puntos enteros (~5 % más ancho a 7 pt). Ahora se prueba: la familia exacta → su equivalente métrico (Helvetica → Arial, Courier → Courier New, Times → Times New Roman) → el genérico `sans-serif` / `serif` / `monospace` → la familia por defecto, siempre con el peso/inclinación pedidos. **Instala `fonts-liberation` en los hosts Linux**: es compatible en métricas con Arial/Helvetica, Courier New y Times New Roman y da los mismos saltos de línea que macOS/Windows. Solo con DejaVu (la fuente por defecto de fontconfig) el texto es más ancho y puede partirse o recortarse distinto.
5. Metadata del PDF: `Producer` y `Creator` son `NetReporter`.
6. **(1.2.4) Una imagen que aparece en varias páginas se embebe una sola vez en el PDF**, no una por página. Skia deduplica las imágenes por instancia de `SKImage`, y el painter volvía a decodificar los bytes en cada página. Lo que se ve es idéntico; el archivo se reduce muchísimo cuando un encabezado de página lleva un logo (un listado de 323 páginas con un PNG de 465 KB en el encabezado pasó de 264 MB a 1,7 MB).

---

## 🆕 Novedades de la 1.1

La versión **1.1.0** entrega todo el roadmap de la 1.0:

| Feature | Dónde |
|---|---|
| 🧮 **DSL de expresiones** — `{{ $.cantidad * $.precio : N2 }}`, `if()`, `sum($.lineas[*].total)`, ternarios, más de 40 funciones | [Expresiones](#-expresiones-dsl) |
| 🗂️ **Grupos multinivel** — `groups:` con encabezado/pie propio por nivel, fila `summary:` de total general, agregados `min`/`max` | [Tablas agrupadas](#tablas-agrupadas-multinivel) |
| 🔒 **KeepTogether en DetailBand** — un bloque de detalle pasa entero a la página siguiente en vez de partirse | [Propiedades de banda](#propiedades-de-banda) |
| 📈 **Gráficos** — `bar`, `horizontalBar`, `line`, `area`, `pie`, `donut`, totalmente vectoriales en PDF/SVG/HTML | [Gráficos](#-gráficos) |
| 🖱️ **Multi-selección + copiar/pegar en el Designer** — Shift+clic, selección por marco, Ctrl+A, mover/nudge en grupo, alinear, Ctrl+C/X/V/D | [Designer visual](#-designer-visual) |
| 🖼️ **Pickers del Designer** para imágenes (subir → embebida), barcodes y gráficos, más sugerencias de bindings desde `data.json` | [Designer visual](#-designer-visual) |
| 👁️ **Condiciones `visible:`** en elementos y bandas, **`style:` dinámico** por elemento | [Expresiones](#-expresiones-dsl) |

Cuatro plantillas nuevas muestran cada feature: `sales-dashboard`, `nested-groups`, `account-statement` y `contracts-keep-together`.

![Sample de dashboard de ventas — KPIs calculados con expresiones y cinco tipos de gráfico](docs/images/sales-dashboard.png)

### ⚠️ Cambios de comportamiento en la 1.1

Los templates existentes siguen funcionando, pero algunas correcciones cambian la salida. Revísalas antes de actualizar un template en producción:

1. **Ahora se respetan `wordWrap:` / `autoHeight:` en elementos de texto.** La 1.0 los ignoraba en silencio en el YAML (el texto siempre hacía wrap y nunca crecía), así que un texto con `autoHeight: true` puede ocupar ahora más líneas.
2. **El `bounds.y` de una tabla es un desplazamiento** desde la posición actual del flujo (el tope de la banda o la tabla anterior). La 1.0 lo ignoraba — y arrastrar una tabla verticalmente en el Designer cambiaba el YAML sin mover el preview. Los templates con `y: 0` no cambian.
3. **Los page headers se arman después de paginar**, igual que los page footers: `{{ pageNumber }}` / `{{ totalPages }}` también se resuelven en el encabezado de página, y `{{ pageNumber }}` en el cuerpo da la página real (la 1.0 imprimía `0`).
4. **Las bandas Detail sin tablas nunca se parten**: si no caben, pasan a la página siguiente (la 1.0 las dibujaba encima del page footer).
5. **Un encabezado de grupo nunca queda huérfano** al pie de la página: se mueve junto con su primera fila.
6. **`{{ $.path:formato }}` usa la `culture:` del reporte** (la 1.0 usaba la cultura de la máquina).
7. **Los acentos de las mayúsculas (Á, Í, Ó, Ñ…) ya no se recortan** por el clip de texto del SVG/PDF — la 1.0 imprimía "MARÍA" como "MARIA".
8. **`title:` resuelve template strings** (`"Ventas {{ $.anio }}"`), igual que `fileName:`.
9. **Designer:** redimensionar un elemento o editar X/Y en el drawer de propiedades ahora escribe bounds relativos a la banda; la 1.0 escribía coordenadas de página y el elemento saltaba el ancho del margen.
10. Los errores de template strings lanzan `DslSyntaxException`, que deriva de `FormatException` (los `catch (FormatException)` existentes siguen funcionando) e indica la posición del error.

---

## 💡 Filosofía y arquitectura

NetReporter separa el reporte en cuatro capas con interfaces claras. **El template no sabe del formato de salida**: se describe una vez, se renderiza N veces.

```
┌────────────────────────────────────┐
│  📝 Template (YAML / API C#)       │  Definición declarativa
└────────────────────────────────────┘
                ▼
┌────────────────────────────────────┐
│  🧠 IR (ReportDefinition)          │  Modelo en memoria
└────────────────────────────────────┘
                ▼
┌────────────────────────────────────┐
│  📐 LayoutEngine                   │  Measure + arrange + paginación
└────────────────────────────────────┘
                ▼
┌────────────────────────────────────┐
│  📋 RenderList                     │  Comandos de dibujo absolutos
│  · DrawTextCommand                 │  (un solo IR para todos los outputs)
│  · DrawLineCommand                 │
│  · DrawRectangleCommand            │
│  · DrawImageCommand                │
│  · DrawPathCommand  (gráficos)     │
└────────────────────────────────────┘
                ▼
   ┌───────────┬───────────┬──────────┐
   ▼           ▼           ▼           ▼
 ┌─────┐   ┌──────┐   ┌──────┐   ┌─────────┐
 │ 📄  │   │  🌐  │   │  🖼️  │   │  📊     │
 │ PDF │   │ HTML │   │ SVG  │   │ XLSX *  │
 └─────┘   └──────┘   └──────┘   └─────────┘

 * XLSX es semántico: consume ReportDefinition directo (texto → celdas,
   tablas → rangos Excel reales con filtros/sort), saltándose el RenderList.
```

**Principios no negociables:**

| Principio | Implementación |
|---|---|
| 🚫 **Sin reflection** en hot paths | Data binding con `Func<TRow,TValue>` tipados; expresiones con `Func<IEvaluationContext,T>`; las tablas despachan su tipo de fila con un visitor (`ITableVisitor<T>`) |
| 🎨 **Sin CSS / Tailwind para reportes** | Styling nativo con `StyleSheet` + `StyleRef` (struct zero-alloc) y herencia con `BasedOn` |
| 🧪 **Una sola geometría para SVG y PDF** | `SkiaPagePainter` dibuja el PDF sobre `SKDocument` (backend PDF de Skia); `SvgPageWriter` escribe el SVG directamente desde la misma `PageGeometry` y las mismas tablas de fuentes, glifo a glifo. Sin librerías PDF de terceros |
| 🔄 **Mismo IR, múltiples outputs** | El `RenderList` se calcula una vez y N renderers lo consumen |
| 📦 **Templates editables sin recompilar** | YAML + JSON enlazados con JSON Path — y, desde la 1.1, también la lógica (DSL de expresiones compilado una vez a delegates) |

---

## ✨ Características

### Engine
- ⚡ **Pipeline IR** — un template, múltiples salidas
- 📐 **Layout engine** con paginación, repetición de headers de tabla, bandas (Report/Page Header/Footer + Detail)
- 📝 **Word wrap real** + auto-height — el texto se rompe naturalmente, las bandas crecen para acomodar el contenido
- 🔒 **KeepTogether** — los bloques atómicos no se parten entre páginas, **incluidas las bandas Detail con tablas** (medidas con un layout en seco)
- 📄 **Control de huérfanos** — una tabla nunca empieza con su encabezado (y el título de la sección) solo al pie de una página: deben caber `minRowsBeforeBreak` filas, y las tablas cortas se mantienen enteras con su total
- 🗂️ **Tablas agrupadas multinivel** — `groups:` (región → categoría → …), encabezado/pie por nivel, total general `summary:`, `sum`/`count`/`avg`/`min`/`max`
- 📈 **Gráficos** — barras, barras horizontales, líneas, área, pastel y dona, dibujados como primitivas vectoriales
- 🧮 **DSL de expresiones** — aritmética, comparaciones, ternarios, `if()`, funciones de texto/números/fechas/agregados; se compila una vez y se evalúa como cadena de delegates
- 👁️ **Visibilidad condicional** (`visible:`) en elementos y bandas, **estilos dinámicos** (`style: "{{ … }}"`)
- 🖼️ **Imágenes embebidas** (PNG/JPEG/GIF/WebP/ICO; SVG con el paquete opt-in `NetReporter.Images.Svg`) — source por path, data URI o template; una imagen faltante o ilegible se omite en lugar de hacer fallar el reporte
- ▦ **Barcodes y QR vectoriales** — QR / Code 128 / Code 39 / EAN-13 (vía ZXing, opt-in)
- 🎨 **StyleSheet con herencia** — cadena `BasedOn` con detección de ciclos y caché, más temas con nombre que se pasan al enlazar
- 🔢 **Cultura por reporte** — formato de números/fechas localizado (probado con `es-HN`)
- 📋 **Tablas tipadas** — `TableElement<TRow>` con columnas tipadas, alineación, formato y estilo por columna, y columnas calculadas (`binding: "= $.cantidad * $.precio"`)
- 🗂️ **Estilos de tabla** — borde exterior con esquinas redondeadas ("tarjeta"), regla bajo el header, separadores de fila, estilos por tipo de fila (sección / subtotal / total), fondos de fila completa, tablas lado a lado
- ⬜ **Rectángulos redondeados** — `cornerRadius` con control por esquina (`top`, `bottom`, `topLeft`, …) para apilar bandas como una sola tarjeta
- 🚀 **Native AOT y trimming** — todos los paquetes son `IsAotCompatible`; el YAML y el JSON del visor usan generación de código ([detalles](#-native-aot-y-trimming))

### Templates YAML
- 📝 **Schema declarativo** — page, styles, bands, elements
- 🔗 **JSON Path bindings** — `$.cliente.nombre`, `$.lineas[*]`, `$.lineas[*].total` (proyección), `$$.raiz` (la raíz del documento desde dentro de una tabla)
- 🪝 **Template strings** — `{{ pageNumber }}`, `{{ totalPages }}`, `{{ $.titulo }}`, `{{ $.total:N2 }}`, `{{ #group }}`, `{{ #count }}`, y cualquier expresión: `{{ $.total * 1.15 : N2 }}`
- 📁 **FileName y title con templates** — `fileName: "factura-{{ $.numero }}"` resuelto al exportar
- 🎯 **Multi-formato** — Letter, Legal, A3-A6, B4-B5, Tabloid, custom, y rollos continuos de 80/58 mm para impresoras POS (impresos como ESC/POS con `NetReporter.EscPos`)

### Designer visual web
- 🖱️ **Drag-and-drop** sobre el preview SVG (mover y crear elementos) — toolbox con Text, Line, Rect, Table, **Image, Barcode, Chart**
- 🧺 **Multi-selección** — Shift/Cmd+clic, selección por marco (rubber band), Ctrl+A; mover, nudge, alinear (izquierda/centro/derecha/arriba/medio/abajo), duplicar y borrar en grupo
- 📋 **Copiar / cortar / pegar** — Ctrl+C / X / V, también entre templates (el portapapeles persiste en `localStorage`)
- 🖼️ **Pickers** — subir una imagen (embebida como data URI), formato/valor/colores del barcode, tipo/filas/categoría/editor de series del gráfico, condición `visible:`
- 💡 **Sugerencias de bindings** — paths descubiertos en `data.json` (arrays para `rows`, campos de fila para columnas/categorías/series)
- 🎯 **Resize handles** (8 direcciones) con snap a 5pt con Shift
- ⌨️ **Keyboard nudge** — flechas mueven 1pt, Shift+flechas 10pt
- 🔍 **Zoom in/out** — 25%–400% por pasos, ajustar al ancho, persistido entre recargas
- 📋 **CRUD completo** sobre elementos, bandas y columnas de tabla
- 💾 **Save/Load** templates a `~/.netreporter/templates/`
- 📦 **14 samples builtin** + **importar archivo** desde disco
- ↶ **Undo/Redo** (50 niveles, Ctrl+Z / Ctrl+Shift+Z)
- 📥 **Export a PDF, HTML y XLSX** con un click

### Renderers
- 📄 **PDF** vía el backend PDF de SkiaSharp, con fuentes embebidas recortadas (Letter, A4, Legal, custom)
- 🌐 **HTML** paginado con `@page` CSS — imprimible nativo, gráficos como SVG inline, barra de zoom flotante opcional
- 🖼️ **SVG** vectorial — uno por página
- 📊 **XLSX** semántico vía ClosedXML — texto → celdas, tablas → Excel Tables nativas (filtros, sort, banded rows), tablas agrupadas → outline de Excel, gráficos → tablas de datos

---

## 🔄 Pipeline visual

### Flujo de uso end-to-end

```mermaid
flowchart LR
    A[📝 Editar template<br/>en designer o IDE] --> B[💾 report.yaml<br/>+ data.json]
    B --> C[YamlReportLoader.Bind]
    C --> D[ReportDefinition<br/>IR]
    D --> E[LayoutEngine]
    E --> F[RenderList<br/>comandos absolutos]
    F --> G1[PdfRenderer]
    F --> G2[HtmlRenderer]
    F --> G3[SvgRenderer]
    D --> G4[XlsxRenderer<br/>semántico, sin Layout]
    G1 --> H1[📄 factura.pdf]
    G2 --> H2[🌐 factura.html]
    G3 --> H3[🖼️ pages.svg]
    G4 --> H4[📊 factura.xlsx]
```

### Flujo de edición en el designer

```mermaid
flowchart TB
    A[Click en preview] -->|selecciona| B[Drawer<br/>Propiedades]
    A -->|Shift+clic / marco| S[Multi-selección]
    A -->|drag| C["Mover elemento(s)"]
    A -->|resize handle| D[Cambiar bounds]
    A -->|Del| E[Eliminar]
    A -->|Ctrl+C / Ctrl+V| P[Copiar / Pegar]

    G[Toolbox] -->|arrastrar a la hoja, o clic + dibujar| H[Crear elemento]

    B -->|edit campo| I[POST /Home/Update]
    C -->|drop| J[POST /Home/MoveMany]
    S -->|alinear| J
    D -->|drop| I
    E --> K[POST /Home/DeleteMany]
    P --> L[POST /Home/Copy + /Home/Paste]
    H --> M[POST /Home/Add]

    I --> N[YamlReportRewriter]
    J --> N
    K --> N
    L --> N
    M --> N
    N --> O[YAML actualizado]
    O --> Q[LayoutEngine + SvgRenderer]
    Q --> R[Preview re-render]
```

---

## 🛠️ Stack tecnológico

| Capa | Tecnología | Notas |
|---|---|---|
| Runtime | **.NET 10** | `LangVersion: latest`, `Nullable: enable`, `TreatWarningsAsErrors: true` |
| Layout & IR | C# puro | Sin dependencias externas |
| Expresiones | C# puro | Lexer propio + parser de descenso recursivo → cadena de delegates (sin Roslyn, sin `eval`) |
| YAML parser | **YamlDotNet** 18.1 | CamelCase naming, ignore unmatched, default values handling |
| PDF backend | **SkiaSharp** `SKDocument` | Backend PDF de Skia + recortador TrueType propio de NetReporter; sin librerías PDF de terceros |
| 2D drawing | **SkiaSharp** 4.154 | Backend PDF, resolución de fuentes, avances de glifos y decodificación de imágenes; binarios nativos de Linux vía `SkiaSharp.NativeAssets.Linux` |
| Web UI | **ASP.NET Core MVC** (.NET 10) | Designer interactivo |
| Frontend interactivo | **Alpine.js** 3.14 (CDN) | State + reactivity sin build pipeline |
| Network reactividad | **HTMX** 2.0 (CDN) | Live preview con debounce |
| CSS | **Tailwind CSS** (CDN play) | Utility-first |
| Barcodes (opt-in) | **ZXing.Net** 0.16.11 | Apache 2.0 · QR / Code128 / Code39 / EAN-13 |
| XLSX backend | **ClosedXML** 0.105 | MIT · OpenXML, Excel Tables nativas |
| Tests | **xUnit** 2.9 | 597 tests en 9 proyectos |
| JSON | `System.Text.Json` (BCL) | Sin Newtonsoft |

---

## 📁 Estructura del repo

```
NetReporter/
├── 📦 src/
│   ├── NetReporter.Core/        🧠 IR, Primitives, Styles, Layout (+ ChartLayout), RenderList
│   ├── NetReporter.Templates/   📝 YAML loader/rewriter, JSON Path, template strings, DSL de expresiones
│   ├── NetReporter.Pdf/         📄 PdfRenderer (SKDocument) + recortador de fuentes TrueType
│   ├── NetReporter.Svg/         🖼️ SvgRenderer + SvgPageWriter (escritor SVG propio), SkiaPagePainter (PDF), PageGeometry (compartida), SkiaFonts, SkiaTextMeasurer
│   ├── NetReporter.Html/        🌐 HtmlRenderer (HTML/CSS paginado)
│   ├── NetReporter.Xlsx/        📊 XlsxRenderer semántico (ClosedXML, Excel Tables nativas)
│   ├── NetReporter.Barcodes/    ▦ Generador de barcode/QR vía ZXing (opt-in)
│   ├── NetReporter.Viewer/      🖥️ MapNetReporterViewer + web component <netreporter-viewer> (opt-in)
│   ├── NetReporter.Images.Svg/  🛡️ Imágenes SVG: SvgImages.Register() + revisión de seguridad de archivos no confiables (Svg.Skia, opt-in)
│   └── NetReporter/             📦 Meta-package que referencia todos los anteriores
│
├── 🧪 tests/
│   ├── NetReporter.Core.Tests/        Primitives, estilos, word wrap, auto-height, KeepTogether (report + detail), tablas agrupadas/anidadas/multipágina, estilos de tabla, gráficos, visibilidad
│   ├── NetReporter.Templates.Tests/   JSON Path, template strings, DSL de expresiones, loader YAML (schema 1.1), rewriter (simple + multi-elemento + clipboard), file names
│   ├── NetReporter.Html.Tests/        HtmlRendererTests
│   ├── NetReporter.Svg.Tests/         SvgPageWriterTests (geometría vs canvas de Skia), SvgRendererTests, SkiaFontsTests, GlyphAdvancesTests
│   ├── NetReporter.Pdf.Tests/         PdfRendererTests, TrueTypeSubsetterTests
│   ├── NetReporter.Xlsx.Tests/        XlsxRendererTests
│   ├── NetReporter.Barcodes.Tests/    ZXingBarcodeGeneratorTests
│   ├── NetReporter.Viewer.Tests/      Endpoints, documentos por usuario, exportaciones, formatos, caché del script
│   ├── NetReporter.Images.Svg.Tests/  SVG en todas las salidas, documentos rechazados / admitidos / pesados, límites de pila, endpoint del visor
│   └── TestAssets/Fonts/              Lato-Regular.ttf (SIL OFL) para que los tests de fuentes no dependan del sistema
│
├── 🛠️ tools/
│   └── NetReporter.Designer/    🎨 ASP.NET Core MVC + Alpine + HTMX + Tailwind
│
└── 🎯 samples/
    ├── InvoiceSample/           Factura con API C# (sin YAML)
    ├── ViewerSample/            ERP mínimo que aloja NetReporter.Viewer (página completa + embebido)
    └── TemplateSample/          Demo con YAML (15 templates exportados por Program.cs)
        ├── report.yaml                   Reporte de clientes
        ├── invoice-laser.yaml            📄 Factura Letter (laser)
        ├── invoice-paperoll.yaml         🧾 Recibo 80mm (rollo continuo, POS térmico)
        ├── ticket-complete.yaml          🧾 Ticket 80mm con logo, QR, Code 128 y texto legal
        ├── wrap-demo.yaml                Word-wrap + auto-height
        ├── grouped-invoice.yaml          groupBy + subtotales sum/count/avg
        ├── invoice-with-qr.yaml          Logo + QR del CAI
        ├── barcodes-demo.yaml            Los 4 formatos de barcode
        ├── keep-together-demo.yaml       Demo de KeepTogether con page-break
        ├── invoice-complete.yaml         🚀 Flagship — todas las features Fase 1-4
        ├── sales-dashboard.yaml          📈 1.1 — KPIs con expresiones + 5 tipos de gráfico
        ├── nested-groups.yaml            🗂️ 1.1 — grupos región → categoría + total general
        ├── account-statement.yaml        🧮 1.1 — expresiones, visible, estilos dinámicos
        ├── contracts-keep-together.yaml  🔒 1.1 — KeepTogether en bandas Detail
        ├── invoice-complete-pastel.yaml  Variante con paleta pastel del flagship (solo Designer)
        └── invoice-with-qr-embedded.yaml Copia de invoice-with-qr para el Designer (logo como data URI)
```

---

## 🚀 Quick start

### Requisitos

- ✅ .NET 10 SDK (probado con `10.0.103`)
- ✅ macOS / Linux / Windows
- 🐧 En Linux, SkiaSharp necesita `libfontconfig1` en el host, y `fonts-liberation` mantiene las métricas de los templates en Helvetica/Arial/Courier/Times (`apt-get install libfontconfig1 fonts-liberation`). Sin fontconfig (`SkiaSharp.NativeAssets.Linux.NoDependencies`) o sin fuentes instaladas, referencia `NetReporter.Fonts.Liberation` y llama `LiberationFonts.Register()` al arrancar, o registra tus propias fuentes con `SkiaFonts.RegisterFontDirectory` ([1.3](#-novedades-de-la-13))

### Instalar desde NuGet

```bash
dotnet add package NetReporter   # meta-package: Core + Templates + todos los renderers + Barcodes
```

O referenciar solo las piezas que necesites:

| Paquete | Contenido |
|---|---|
| `NetReporter.Core` | IR, estilos, layout engine, gráficos, RenderList |
| `NetReporter.Templates` | Templates YAML, bindings JSON Path, template strings, DSL de expresiones |
| `NetReporter.Pdf` | Renderer PDF (backend PDF de SkiaSharp, fuentes recortadas) |
| `NetReporter.Svg` | Renderer SVG (SkiaSharp) |
| `NetReporter.Html` | Renderer HTML/CSS paginado |
| `NetReporter.Xlsx` | Renderer XLSX semántico (ClosedXML) |
| `NetReporter.Barcodes` | QR / Code 128 / Code 39 / EAN-13 (ZXing.Net) |
| `NetReporter.Fonts.Liberation` | Liberation Sans/Serif/Mono embebidas, para hosts sin fuentes del sistema (no está en el meta-paquete) |
| `NetReporter.Viewer` | Visor de reportes para apps ASP.NET Core: visor paginado, miniaturas, impresión, descargas (no está en el meta-paquete) |
| `NetReporter.Images.Svg` | Imágenes SVG (logos) en PDF / SVG / ESC/POS / XLSX, con revisión de seguridad para archivos no confiables — Svg.Skia (no está en el meta-paquete) |

Todos los paquetes comparten una misma versión y, desde la 1.4.3, dependen entre sí con esa versión **exacta** (`[1.4.3]`), así que NuGet se niega a mezclar versiones en vez de resolver, por ejemplo, `NetReporter.Viewer` 1.4.3 con `NetReporter.Core` 1.5.0. Actualiza todos los paquetes `NetReporter.*` juntos. Cada push a `main` publica una nueva versión **patch** mediante
[`.github/workflows/publish.yml`](.github/workflows/publish.yml); incluye `[minor]` o `[major]` en el mensaje
del commit para subir esa parte en su lugar. Cada release queda etiquetado como `vX.Y.Z` en GitHub. (La release
1.1.0 = el primer push después de `v1.0.3` cuyo mensaje de commit contenga `[minor]`.)

### Compilar desde el código fuente

```bash
git clone https://github.com/mchinchilla/NetReporter.git
cd NetReporter
dotnet build
```

### Render desde código (API C#)

```csharp
using NetReporter.Core.Bands;
using NetReporter.Core.Definition;
using NetReporter.Core.Elements;
using NetReporter.Core.Expressions;
using NetReporter.Core.Layout;
using NetReporter.Core.Primitives;
using NetReporter.Core.Styles;
using NetReporter.Pdf;

var styles = new StyleSheetBuilder()
    .Add("Default", s => s.FontFamily("Helvetica").FontSize(12))
    .Add("Title",   s => s.BasedOn("Default").FontSize(24).Bold())
    .Build();

var page = PageSetup.Letter.WithMargins(new Thickness(Units.Cm(2)));

var report = new ReportDefinition
{
    Name = "Hola",
    Page = page,
    Styles = styles,
    Bands = new Band[]
    {
        new ReportHeaderBand
        {
            Height = 60,
            Elements = new ReportElement[]
            {
                new TextElement
                {
                    Bounds = new Rect(0, 0, page.ContentWidth, 30),
                    Content = Expr.Str("Hola NetReporter"),
                    Style = new StyleRef("Title")
                }
            }
        }
    }
};

var pdf = new PdfRenderer().Render(new LayoutEngine().Layout(report));
File.WriteAllBytes("hola.pdf", pdf);
```

### Render desde template YAML

```csharp
using NetReporter.Core.Layout;
using NetReporter.Pdf;
using NetReporter.Templates;

var template = YamlReportLoader.Load("invoice-laser.yaml");
var json = File.ReadAllText("invoice-data.json");
var report = template.Bind(json);

var layout = new LayoutEngine().Layout(report);
File.WriteAllBytes("factura.pdf", new PdfRenderer().Render(layout));
File.WriteAllText("factura.html", new NetReporter.Html.HtmlRenderer().Render(layout));

// XLSX es semántico: consume el ReportDefinition directo (no el layout)
File.WriteAllBytes("factura.xlsx", new NetReporter.Xlsx.XlsxRenderer().Render(report));
```

### Correr los samples

```bash
# Sample con C# imperativo
dotnet run --project samples/InvoiceSample
# → samples/InvoiceSample/bin/Debug/net10.0/factura.pdf

# Sample con YAML — emite PDF + XLSX por cada template (15 templates, más orphan-control con el control apagado)
dotnet run --project samples/TemplateSample
# → samples/TemplateSample/bin/Debug/net10.0/*.pdf y *.xlsx

# Designer visual (navegador)
dotnet run --project tools/NetReporter.Designer
# → http://localhost:5296

# Visor de reportes (navegador)
dotnet run --project samples/ViewerSample
# → http://localhost:5297
```

---

## ⚡ Native AOT y trimming

Desde la 1.11 todos los paquetes están marcados `IsAotCompatible`, así que una aplicación que usa NetReporter se puede publicar con Native AOT (o solo recortada):

```xml
<PropertyGroup>
  <PublishAot>true</PublishAot>
</PropertyGroup>
```

```bash
dotnet publish -c Release -r linux-x64     # o linux-arm64, osx-arm64, …
```

No hay nada más que configurar: los templates YAML, los datos JSON, el DSL de expresiones, todos los renderers, los códigos de barras, las imágenes SVG y los endpoints del visor no necesitan `rd.xml`, `DynamicDependency` ni raíces del trimmer. El YAML y el JSON del visor pasan por generación de código; el resto nunca usó reflexión.

Lo que hay que tener en cuenta:

- **Despliega la carpeta de publicación completa**, no solo el ejecutable. La librería nativa de SkiaSharp (`libSkiaSharp.so` / `.dylib` / `.dll`) se copia a su lado, y también `libHarfBuzzSharp` cuando usas `NetReporter.Images.Svg`. En Linux el servidor sigue necesitando `libfontconfig1` (y `fonts-liberation`), igual que sin AOT.
- **XLSX**: ClosedXML, la librería detrás de `NetReporter.Xlsx`, emite un aviso de trimming propio al publicar (`IL2104`, que viene de un `IL2090` en `DescribedEnumParser`). La exportación a XLSX funcionó en todas las pruebas con Native AOT de abajo, pero el aviso está dentro de ClosedXML y NetReporter no lo puede quitar. Si no exportas XLSX, referencia los paquetes sueltos en lugar del meta-paquete `NetReporter`, que lo incluye.
- **Tus propios tipos**: si tu aplicación deserializa su propio JSON o YAML, usa generación de código también ahí (`JsonSerializerContext`, el contexto estático de YamlDotNet).

**Cómo se verificó.** Publicaciones con Native AOT en macOS arm64, Linux arm64 y x64 (Ubuntu 24.04, `fonts-liberation`) y Windows 11 arm64 y x64 (x64 emulado sobre arm64; MSVC de Visual Studio 2026), comparadas con el mismo código corriendo en el JIT:

| Prueba | Resultado |
|---|---|
| Todas las plantillas de ejemplo → PDF, XLSX, SVG, HTML y ESC/POS, más el rewriter de YAML | Se generan; la salida del rewriter es idéntica a la del JIT |
| 274 salidas del rewriter: mover, copiar/pegar, duplicar, agregar/borrar, YAML y portapapeles inválidos | Idénticas byte a byte a las del JIT, mensajes de error incluidos |
| Visor: abrir, páginas, imágenes, todas las exportaciones, imprimir / estado de impresora / cajón con ajustes de impresora válidos y malformados | Las mismas respuestas que en el JIT |
| Tests de imágenes SVG (168: revisión de seguridad, salidas, visor) | Pasan todos |
| Pila usada para leer el SVG más profundo que acepta la revisión | Como mucho 104 KB con AOT (112 KB con el JIT, Windows x64), muy por dentro de los 256 KB con los que se prueban los límites |

En Windows, Native AOT necesita el linker de MSVC y el Windows SDK (la carga de trabajo *Desarrollo para el escritorio con C++* de Visual Studio), como cualquier aplicación Native AOT.

---

## 🎨 Designer visual

![Designer con el sample invoice-complete cargado y la tabla agrupada seleccionada](docs/images/designer.jpg)

### Lanzar

```bash
dotnet run --project tools/NetReporter.Designer
```

Abre `http://localhost:5296`.

### Layout

El designer es una app web de tres paneles (visible en la captura de arriba; el panel de propiedades se abre como una cuarta columna cuando hay algo seleccionado):

- **Izquierda** — editor con tabs para `report.yaml` y `data.json`. Las ediciones hacen debounce y re-renderizan el preview. Arrastra el divisor para cambiar su ancho (se recuerda) u ocúltalo con `⇤` / `Ctrl+B`. Ambos paneles son editores de código (CodeMirror: números de línea, resaltado de sintaxis, plegado, búsqueda con `Ctrl/⌘+F`, `Alt+G` para ir a una línea). Seleccionar un elemento resalta su bloque en el YAML; poner el cursor dentro de un bloque marca ese elemento en el preview; doble clic en un elemento salta a su YAML. Los errores de parseo marcan la línea culpable en `report.yaml` o `data.json` y el panel de error enlaza a ella.
- **Centro** — el **Toolbox** (`Text` / `Line` / `Rect` / `Table` / `Image` / `Code` / `Chart`) y la lista de **Bandas** con controles para reordenar/eliminar. Dos formas de insertar: **arrastra** una herramienta a la hoja (un fantasma muestra el tamaño del elemento; si sueltas en un margen, entre bandas o en el espacio vacío de la hoja cae en la banda más cercana), o **haz clic** en la herramienta y luego **clic** en la hoja para el tamaño por defecto o **arrastra para dibujar** sus límites (una línea más alta que ancha queda vertical; `Esc` cancela). Mientras insertas, la hoja muestra el nombre de cada banda.
- **Derecha** — **preview SVG** en vivo de la página renderizada, con controles de zoom (`−` / `+` / `1:1` / `↔`) y paginación. Click en cualquier elemento para seleccionarlo; el drawer de propiedades se abre como una columna a la derecha de la hoja (nunca la tapa). Con varios elementos seleccionados, el drawer cambia a **selección múltiple** (lista, alinear, copiar, duplicar, borrar). La cabecera dice qué está seleccionado en palabras (`Texto · en Encabezado de reporte · nº 3`); la ruta YAML va en su tooltip.

La barra superior expone las acciones globales (y el selector de **idioma**: español / inglés; sigue el `Accept-Language` del navegador hasta que eliges uno, que se recuerda en una cookie; todos los textos de la interfaz viven en `tools/NetReporter.Designer/Resources/DesignerStrings*.resx` — para añadir un idioma, agrega un `DesignerStrings.<cultura>.resx` y lista la cultura en `Program.cs`; solo cambia el idioma de la interfaz: los números de los formularios y del YAML siempre usan `.` como separador decimal): selector de template, **Importar**, **Save** / **Save as** / **Delete**, **Undo** / **Redo**, y export con un click a **PDF** / **HTML** / **XLSX**.

### Drawer de propiedades por elemento

| Elemento | Editable en el drawer |
|---|---|
| Todos | Bounds (pt relativos a la banda), **Visible si…** (expresión) |
| `text` | Estilo, contenido (template strings + expresiones) |
| `line` | Color, grosor |
| `rectangle` | Estilo, fill, radio de esquinas |
| `table` | Path de filas, alturas de header/fila, header mode, **filas mínimas antes del salto** (control de huérfanos), estilos de header/fila/alterna, editor de columnas inline (el binding acepta `= expr`) |
| `image` | **Elegir imagen…** (subir → data URI embebido, advierte arriba de 2 MB), source por path o template, ajuste |
| `barcode` | Formato (QR / Code 128 / Code 39 / EAN-13), valor (texto o template), colores de primer plano/fondo |
| `chart` | Estilo, tipo, leyenda, título, path de filas, categoría, valores/porcentaje/apilado, formato de valores, **apariencia** (colores intensos / suaves, radio de barras, color y radio del fondo), **editor de series** (nombre, color, binding del valor) |

Los campos de path sugieren bindings descubiertos en `data.json`: paths de arrays para `rows`, y los campos de la primera fila para columnas, categorías y series.

#### Tabla: filas mínimas antes del salto

El campo **Filas mínimas antes del salto** del drawer de la tabla edita [`minRowsBeforeBreak`](#-sintaxis-del-template-yaml), el control de huérfanos de la tabla: cuántas filas deben caber bajo el encabezado en la página donde empieza la tabla. Si no caben, la tabla — y, en una banda de detalle, el título de la sección que va arriba — empieza en la página siguiente, así que el preview muestra el cambio mientras escribes.

| Valor | Efecto | YAML |
|---|---|---|
| `2` (por defecto) | Deben caber el encabezado y 2 filas; una tabla con ≤ 2 filas se mantiene entera con su `summary` | Se quita la clave (una tabla sin ella ya usa 2) |
| `3`, `4`, … | Más estricto: deben caber más filas para que la tabla pueda empezar al pie de una página | `minRowsBeforeBreak: 3` |
| `0` | Apagado: el encabezado puede quedar solo al pie de una página (paginación anterior a la 1.6) | `minRowsBeforeBreak: 0` |

Los valores negativos se rechazan. Una tabla sin la clave muestra `2`; un `0` explícito se conserva como `0`.

### Atajos de teclado

| Acción | Shortcut |
|---|---|
| Mover elemento | Click + drag |
| Mover con snap | Shift + drag (paso de la cuadrícula) · Alt + drag desactiva las guías inteligentes |
| Reglas / cuadrícula / vista limpia | `R` / `G` / `V` |
| Página anterior / siguiente | `RePág` / `AvPág` |
| Redimensionar | Drag de handle (8 direcciones) |
| Agregar / quitar de la selección | `Shift` / `Cmd` / `Ctrl` + clic |
| Selección por marco | Arrastrar sobre un área vacía de la página (Shift suma a la selección) |
| Seleccionar todo | `Ctrl+A` / `Cmd+A` |
| Limpiar selección | `Esc` |
| Nudge 1pt | `← ↑ → ↓` (mueve toda la selección) |
| Nudge 10pt | `Shift + ← ↑ → ↓` |
| Eliminar | `Del` o `Backspace` |
| Duplicar | `Ctrl+D` / `Cmd+D` |
| Copiar / Cortar / Pegar | `Ctrl+C` / `Ctrl+X` / `Ctrl+V` (pega en la banda del elemento seleccionado, o vuelve a las bandas originales) |
| Undo | `Ctrl+Z` / `Cmd+Z` |
| Redo | `Ctrl+Shift+Z` / `Ctrl+Y` |
| Zoom in | `Ctrl/Cmd + +` (o `=`) |
| Zoom out | `Ctrl/Cmd + -` |
| Zoom 100% | `Ctrl/Cmd + 0` |
| Guardar plantilla | `Ctrl/Cmd + S` |
| Mostrar / ocultar el editor YAML | `Ctrl/Cmd + B` (o `⇤` / `⇥`); arrastra el divisor para cambiar su ancho, doble clic para restablecerlo |
| Lista de atajos | `?` (o el botón `?` del encabezado) |

### Samples builtin (dropdown 📦 Samples)

| Sample | Demuestra |
|---|---|
| `clientes` | Reporte tabular básico con header, tabla, page footer |
| `invoice-laser` | Factura completa Letter con bloque de totales |
| `invoice-paperoll` | Recibo continuo 80mm (`roll80`, impresora térmica POS), monoespaciado |
| `ticket-complete` | Ticket continuo 80mm con logo, caja de cliente, QR del CAI, Code 128 del número y texto legal con ajuste de línea — el escaparate de ESC/POS |
| `wrap-demo` | Word wrap real + auto-height de bandas |
| `grouped-invoice` | `groupBy` con headers por grupo y subtotales `Sum`/`Count`/`Avg` |
| `invoice-with-qr` | Logo PNG embebido + QR vectorial del CAI |
| `barcodes-demo` | Los 4 formatos de barcode soportados (QR / Code128 / Code39 / EAN-13) en una sola página |
| `keep-together` | `keepTogether` forzando page break limpio en un bloque "Términos & firmas" |
| `invoice-complete` | 🚀 **Flagship** — todas las features Fase 1-4 combinadas: logo, word-wrap, autoHeight, tabla agrupada, QR, barcode, KeepTogether, cultura es-HN, fileName con template (el de la captura de arriba) |
| `invoice-complete-pastel` | La misma factura flagship con una paleta pastel clara (header de tabla claro, filas de grupo y cajas con tinte) |
| `sales-dashboard` | 📈 Tarjetas KPI calculadas con expresiones (verde/rojo con estilo dinámico), gráficos de barras agrupadas, líneas, dona, pastel y barras horizontales con colores suaves y barras y tarjetas redondeadas, tabla mensual con columnas calculadas y resumen |
| `nested-groups` | 🗂️ Grupos de dos niveles (región → categoría) con `group(0)`, pies con `min`/`max`/`avg` y un total general `summary` que abarca dos páginas |
| `account-statement` | 🧮 Expresiones por todas partes: `upper`, `padLeft`, formatos de fecha, ternarios, columnas `= expr`, bloques de aviso/promoción con `visible:`, color de saldo dinámico |
| `contracts-keep-together` | 🔒 Una banda Detail por cliente (tarjeta + tabla) con `keepTogether: true`: los bloques pasan enteros a la página siguiente |

### Flujo típico

1. **Abrir un sample** → `📦 Samples / invoice-with-qr`.
2. **Editar** datos de prueba en el tab `data.json`.
3. **Drag** un texto, **resize** una tabla, **agregar columnas** desde el drawer, **clic en la herramienta Gráfico y dibujarlo** en la hoja, y elegir sus filas/series.
4. **Save as…** con un nombre propio → se guarda en `~/.netreporter/templates/`.
5. **⭳ Exportar ▾** → PDF, HTML, XLSX o ticket ESC/POS, descargados con el `fileName` del template (e.g. `factura-000-001.pdf`). El mismo menú tiene **Imprimir ticket en …** y **Configurar impresora…**: un diálogo con IP, puerto, papel (auto / 80 mm / 58 mm), corte, líneas de alimentación, copias, gaveta y conversión a blanco y negro (umbral o difusión), con un botón **Probar conexión** que lee el estado de la impresora; **Abrir gaveta** la abre sin imprimir. Como el Visor, el Designer solo habla con impresoras de IP privada de la red local. Los ajustes viven en el navegador (`localStorage`), nunca en el código; la descarga ESC/POS los usa también, y al imprimir se consulta el estado antes y se avisa "sin papel", "tapa abierta" o "no se pudo conectar" en vez de fallar en silencio.

### Importar archivos del disco

`↥ Importar` abre un file picker que acepta `.yaml`, `.yml`, `.json`. Selección múltiple (yaml + json a la vez). Detecta automáticamente cuál es cuál por extensión.

### Controles de zoom

La barra del preview tiene botones `−` / `+` / `1:1` / `↔`. Los pasos son `25 · 50 · 75 · 100 · 125 · 150 · 200 · 300 · 400 %`. El botón `↔` ajusta el ancho de página al área disponible del preview. El nivel elegido se persiste en `localStorage`, así que recargar el designer lo mantiene. Las coordenadas de drag/resize se compensan por el zoom actual — mover un elemento al 200% sigue moviéndolo pt-a-pt en el YAML.

`Ctrl/⌘ + rueda` (o pinch del trackpad) hace zoom alrededor del cursor, y `⤢` ajusta la página completa. Los reportes de varias páginas tienen navegador de páginas (`‹ n de N ›`, también `RePág` / `AvPág`); las páginas fuera de la vista no se pintan (`content-visibility: auto`), así que los reportes largos siguen fluidos. La **vista limpia** (`👁` o `V`) oculta los marcos de edición, la cuadrícula y las reglas para ver el reporte tal como se imprime; al salir vuelven tus preferencias de cuadrícula y reglas.

**Reglas, cuadrícula y guías inteligentes.** Las reglas (`📏` / `R`) miden desde el origen del contenido — el mismo origen que `bounds.x` en el YAML — en pt, mm, cm o in (clic en la esquina para cambiar), sombrean los márgenes y la selección actual, y siguen al cursor. La cuadrícula (`#` / `G`) usa el paso elegido a su lado (5 / 10 / 20 pt o 1 cm), que también es el paso del ajuste con `Shift`. Al arrastrar, las guías inteligentes (`⌖`) enganchan bordes y centros de la selección a otros elementos, a los márgenes y al centro de la página; mantén `Alt` para arrastrar libremente.

> Nota de implementación: el preview se escala con `transform: scale(var(--zoom))`, no con la propiedad CSS `zoom`. `zoom` mete el contenido escalado en el cálculo de layout de flexbox, haciendo que el panel del preview invada el editor YAML / toolbox. Los flex items del chain del preview llevan `min-w-0` para que el `overflow-auto` del contenedor sí recorte el contenido escalado en vez de dejarlo crecer al panel.

---

## 🖥️ Visor de reportes (`NetReporter.Viewer`)

Un visor para los usuarios finales de una aplicación ASP.NET Core (un ERP, un back office): paginado, con zoom,
miniaturas, impresión y descarga en PDF / Excel / HTML. Sin CDN ni framework de front-end: el web component
`<netreporter-viewer>` es un único script embebido en el paquete.

| Visor a página completa | Embebido en el layout de la propia app |
|---|---|
| [![Visor a página completa: el sample invoice-complete-pastel con miniaturas, navegación, zoom, impresión y descarga](docs/images/viewer.jpg)](docs/images/viewer.jpg) | [![El componente <netreporter-viewer> dentro de una página de un ERP, mostrando el dashboard de ventas de dos páginas](docs/images/viewer-embedded.jpg)](docs/images/viewer-embedded.jpg) |

```bash
dotnet add package NetReporter.Viewer
```

```csharp
// Program.cs — la aplicación decide cómo un id + query string se convierte en un reporte enlazado
app.MapNetReporterViewer("/reports", async (request, ct) =>
{
    var factura = await db.Facturas.FindAsync([int.Parse(request["id"]!)], ct);
    if (factura is null) return null;                              // → 404
    return plantillaFactura.Bind(JsonSerializer.Serialize(factura));
}, options =>
{
    options.Formats = ViewerFormats.Pdf | ViewerFormats.Xlsx;      // lo que ofrece el menú de descarga
    options.Language = "es";                                       // "es" | "en"
})
.RequireAuthorization();                                           // aplica cualquier convención de endpoints
```

`/reports/factura?id=42` ya es un visor de página completa. Para ponerlo dentro de tu propio layout, usa el componente:

```html
<script type="module" src="/reports/_viewer/viewer.js"></script>
<netreporter-viewer src="/reports/factura/open?id=42" lang="es"></netreporter-viewer>
```

| Endpoint | Para qué |
|---|---|
| `GET {prefix}/{reportId}?…` | Visor de página completa |
| `GET {prefix}/{reportId}/open?…` | Resuelve y diagrama el reporte **una vez**; devuelve título, nº de páginas, tamaño y URLs (JSON) |
| `GET {prefix}/_doc/{token}/pages/{n}` | Página `n` en SVG, renderizada en la primera petición |
| `GET {prefix}/_doc/{token}/export/{pdf\|xlsx\|html\|escpos}` | Descarga (`?inline=1` para mostrar; se usa al imprimir). `escpos` solo con `options.EscPos` |
| `POST {prefix}/_doc/{token}/print` | Manda el documento como ESC/POS a la impresora del navegador (cuerpo JSON, solo con `AllowClientSettings`) o a la que `options.EscPos.Printer` resuelve: `{"ok": true, "bytes", "copies", "paperNearEnd"}`, o `{"error": "no-printer" \| "printer-not-allowed" \| "paper-end" \| "cover-open" \| "offline" \| "error" \| "unreachable" \| "failed"}` |
| `POST {prefix}/_doc/{token}/drawer` | Abre la gaveta sin imprimir, con la misma resolución de impresora que `print` |
| `POST {prefix}/_doc/{token}/printer-status` | Estado (`DLE EOT`) de la impresora del cuerpo JSON, para el "Probar conexión" del diálogo (solo con `AllowClientSettings`) |
| `GET {prefix}/_viewer/viewer.js` | El web component (ETag + caché) |

- **Un layout por apertura.** Páginas, impresión y descargas reutilizan el mismo `RenderList`: lo que se imprime es
  lo que se vio. Los documentos viven en memoria bajo un token imposible de adivinar (`DocumentLifetime`, deslizante,
  10 min por defecto; `MaxCachedDocuments`, 100 por defecto) y quedan ligados al usuario que los abrió; si uno
  expira, el visor lo reabre de forma transparente.
- **Páginas bajo demanda.** Solo se piden y se mantienen en el DOM las páginas cercanas a la vista; un reporte de 300 páginas no descarga 300 SVG. Las páginas son SVG incrustado: el texto se puede seleccionar, copiar y buscar con Ctrl+F.
- **Imágenes por URL.** Cada imagen distinta del documento se sirve una vez en `…/_doc/{token}/images/{n}` y las páginas la referencian; una factura con un logo de 400 KB en cada página transfiere el logo una vez, no una por página.
- **Tickets térmicos.** `options.EscPos = new ViewerEscPosOptions()` añade la descarga `.escpos`; `.UseTcpPrinter("192.168.1.50")` (o un delegado `Printer` que elija la impresora por usuario/sucursal/caja) añade un botón **Imprimir ticket** que hace `POST` a `…/print`. Antes de enviar, el servidor pregunta el estado a la impresora (`DLE EOT`) y responde `409` con `paper-end`, `cover-open`, `offline` o `error`, que el componente muestra traducido; los fallos de conexión son `502 unreachable`. Un clic manda un ticket (el botón se deshabilita mientras dura la petición); si la impresora avisa que el papel está por acabarse, el aviso de éxito lo dice. Un botón **Abrir gaveta** hace `POST` a `…/drawer`. El componente emite `nr-printed` (`{bytes, copies, paperNearEnd, printer}`), `nr-drawer-opened` y `nr-print-error` (`{action: "print" | "drawer", status, error, printer}`) para que el ERP registre lo que pasó en caja. `Renderer` lleva las `EscPosRendererOptions` (58/80 mm, corte, gaveta, copias…).
- **Impresora elegida en la caja.** Con `AllowClientSettings = true` el componente muestra el diálogo **⚙ Configurar impresora**, el mismo del Designer: IP, puerto, papel (auto / 80 / 58 mm), corte, avance, gaveta y conversión a blanco y negro, con **Probar conexión** (`POST …/printer-status`). Los ajustes viven en el `localStorage` de ese navegador y viajan con cada impresión, así cada terminal POS imprime en su propia impresora sin configuración en el servidor. Como esto hace que el servidor abra una conexión TCP a una dirección elegida por el navegador, está **apagado por defecto** y `IsPrinterAllowed(host, puerto)` filtra los destinos: la política por defecto acepta solo direcciones IP literales privadas, de loopback o link-local (`403 printer-not-allowed` en otro caso); pon tu propio predicado para nombres de host o subredes concretas. Sin impresora en el navegador se usa el `Printer` del servidor.
- **Interfaz:** primera/anterior/siguiente/última, ir a página, miniaturas, zoom 25–400 % (ajustar al ancho, página
  completa, Ctrl/⌘ + rueda o pinch del trackpad anclado al cursor), Inicio/Fin y ←/→, imprimir (Ctrl/⌘+P), menú
  de descarga, barra adaptable a pantallas angostas. Se tematiza con `--nr-bg`, `--nr-toolbar-bg`,
  `--nr-toolbar-fg`, `--nr-accent`.
- **API del componente:** atributos `src`, `lang`, `zoom` (`page-width` | `page-fit` | número), `thumbnails`
  (`open` | `closed`), `set-title`; eventos `nr-load`, `nr-error`, `nr-pagechange`; métodos `reload()`,
  `goToPage(n)`, `setZoom(z)`, `print()`, `download(format)`.
- **Idiomas.** Español e inglés vienen con el componente. Manda el atributo `lang`; si no, el `lang` del ancestro
  más cercano, luego `<html lang>` y luego el idioma del navegador. El visor de página completa negocia su idioma
  desde `Accept-Language` entre `options.SupportedLanguages` (por defecto `es`, `en`; el primero es el de respaldo)
  salvo que `options.Language` fije uno. Para añadir un idioma, registra sus textos antes de que el componente se
  conecte — `NetReporterViewer.registerLanguage('pt', { ...NetReporterViewer.englishStrings, page: 'Página', … })` o,
  en el visor de página completa, `options.HeadHtml = "<script>globalThis.NetReporterViewerI18n = { pt: { … } }</script>"`
  más `options.SupportedLanguages.Add("pt")`. Las claves que falten caen al inglés.
- **Aplicaciones con varios clientes (1.7).** El prefijo admite parámetros de ruta (`/c/{tenant}/viewer`); `DocumentOwner` asocia los documentos a un id de usuario estable; el resolvedor puede acotar `request.Formats` y adjuntar `request.State`, que `OnExport` recibe en cada descarga o impresión del PDF (si el gancho lanza, el archivo no sale; el `print` ESC/POS no lo llama); `LanguageResolver` y `HeadHtmlResolver` ajustan el visor de página completa por petición. Los documentos viven en la memoria del proceso que los abrió: con varias instancias, usa afinidad de sesión: una página o exportación que llega a otra instancia responde 404.
- Los errores devuelven `{ "error": "not-found" | "render-failed" }`; el mensaje de la excepción solo se incluye con
  `IncludeErrorDetails = true` (desarrollo).
- Las páginas SVG dibujan el texto con las fuentes **del navegador**, pero cada glifo va colocado donde lo midió el
  servidor, así que líneas y columnas quedan donde las pone el PDF. Instala las fuentes del reporte en los equipos
  cliente o usa el PDF (fuentes embebidas) cuando importe la forma exacta de los glifos.
- No está en el meta-paquete `NetReporter` (trae ASP.NET Core). Demo: `dotnet run --project samples/ViewerSample` → `http://localhost:5297` (el reporte `ticket-completo` muestra los botones ESC/POS y el diálogo ⚙ de impresora de abajo).

![Diálogo de impresora del visor sobre un ticket de 80 mm: IP, puerto, papel, corte, avance, copias, conversión a blanco y negro y gaveta](docs/images/viewer-escpos.jpg)

---

## 🧾 Impresoras térmicas ESC/POS (`NetReporter.EscPos`)

Imprime tickets directamente en una impresora térmica de 58/80 mm. El reporte maquetado se rasteriza con el **mismo pintor que el PDF**, así que fuentes, códigos QR, códigos de barras, logos y líneas salen exactamente como en el PDF o en el preview del Designer, y se envía como bloques raster `GS v 0` seguidos de la alimentación, el corte y (opcionalmente) la apertura de la gaveta. `EscPosTcpPrinter` manda los bytes por TCP (puerto 9100); implementa `IEscPosTransport` para USB, serie o un spooler. Combínalo con una página continua ([`Roll80` / `Roll58`](#rollo-de-papel-impresoras-térmicas-pos)) para que un ticket largo sea una sola tira cortada al final.

![El sample ticket-complete en el Designer: página continua de 80 mm con logo, recuadro de cliente, tabla de artículos, QR del CAI y Code 128](docs/images/designer-ticket.jpg)

```csharp
using NetReporter.EscPos;

var layout = new LayoutEngine(SkiaTextMeasurer.Instance, ZXingBarcodeGenerator.Instance).Layout(report); // PageSetup.Roll80

var renderer = new EscPosRenderer(EscPosRendererOptions.ForRoll80());   // ForRoll58(), o new EscPosRendererOptions { … }
byte[] escPos = renderer.Render(layout, cancellationToken);              // también Render(layout, stream, ct)

var printer = new EscPosTcpPrinter(new EscPosTcpPrinterOptions
{
    Host = "192.168.1.50",
    Port = 9100,
    ConnectTimeout = TimeSpan.FromSeconds(3),
    SendTimeout = TimeSpan.FromSeconds(20),
});
await printer.SendAsync(escPos, cancellationToken);          // o: await printer.PrintAsync(layout, renderer, ct)
```

Todo es una opción que fijas en tiempo de ejecución (y puedes cambiar entre impresiones; se revalidan en cada render):

| Opción | Por defecto | Significado |
|---|---|---|
| `DotsPerLine` | 576 | Puntos imprimibles por fila: 576 en 80 mm, 384 en 58 mm (múltiplo de 8) |
| `Dpi` | 203.2 | Resolución del cabezal (8 puntos/mm); algunas impresoras son de 180 dpi |
| `PageFit` | `Auto` | `Crop` = 1:1 y centrado (los márgenes de los presets de rollo caen justo en la franja no imprimible); `Scale` = ajusta el ancho de la página; `Auto` recorta si el contenido cabe y si no escala |
| `Dithering` / `Threshold` | `Threshold` / 160 | El umbral fijo mantiene el texto nítido; `FloydSteinberg` (usa ~128) conserva los grises de logos y fotos |
| `BandRows` | 256 | Filas por bloque `GS v 0` (bloques pequeños para el búfer de impresoras económicas; máximo 2303) |
| `Initialize`, `Prologue`, `Epilogue` | `true`, –, – | `ESC @` primero; tus bytes tras él (página de códigos, densidad…) y tras el último corte |
| `FeedLinesBeforeCut`, `Cut`, `CutAfterEachPage` | 3, `Partial`, `true` | Alimentación antes de `GS V`; `None` / `Partial` / `Full`; los documentos de varias páginas cortan por página o una vez al final |
| `OpenCashDrawer`, `CashDrawerPin` | `false`, 0 | Pulso `ESC p` en el pin 2 (0) o el pin 5 (1) antes de imprimir |
| `Copies` | 1 | Copias del documento (1–10), cada una con su alimentación y corte; la gaveta se abre una vez. Las páginas se rasterizan una vez y los bytes se repiten |
| TCP: `Host`, `Port`, `ConnectTimeout`, `SendTimeout`, `StatusTimeout`, `NoDelay` | –, 9100, 5 s, 30 s, 2 s, `true` | Conexiones rechazadas y timeouts salen como `EscPosPrinterException` (con host y puerto); la cancelación como `OperationCanceledException` |

`EscPosControl` construye comandos sueltos (`OpenDrawer(pin)`, `Feed`, `Cut`, `Initialize`) y `transport.OpenDrawerAsync()` abre la gaveta sin imprimir (cambio, devoluciones). `EscPosPrinterPolicy.IsPrivateAddress(host, puerto)` es el filtro de direcciones que el Visor y el Designer aplican a las impresoras elegidas por el cliente: solo IP literales privadas, de loopback o link-local.

`EscPosTcpPrinter.QueryStatusAsync()` pregunta a la impresora `DLE EOT 1/2/4` y devuelve un `EscPosPrinterStatus` (`Online`, `CoverOpen`, `PaperEnd`, `PaperNearEnd`, `Error`, `ReadyToPrint` y un `Code` estable: `ready` / `offline` / `cover-open` / `paper-end` / `error`), para que el POS diga "sin papel" en vez de mandar un ticket que nunca sale. Lanza `EscPosPrinterException` si la impresora (o su adaptador de red) no responde en `StatusTimeout`. Verificado con una impresora real Epson-compatible de 80 mm: el ticket salió idéntico al PDF y la consulta de estado respondió en línea / tapa cerrada / papel OK.

El ticket de ejemplo (`invoice-paperoll.yaml`, 80 mm, 297 pt de alto) se renderiza en **2.2 ms** en un hilo y a **2 500 tickets/s** con 8 hilos (60 KB de raster), a la par del PDF del mismo layout; `dotnet run --project samples/TemplateSample` lo escribe como `invoice-paperoll.escpos`. Las fuentes se resuelven por el mismo `SkiaFonts` que el resto de renderers, así que un host sin fuentes falla con un error claro en vez de imprimir papel en blanco (registra `LiberationFonts` o las tuyas). Este paquete apunta a ESC/POS compatible Epson; las impresoras Star en Star Line Mode hablan otro juego de comandos.

## 📝 Sintaxis del template YAML

### Esqueleto mínimo

```yaml
name: MiReporte
title: "Reporte {{ $.titulo }}"
fileName: "reporte-{{ $.id }}"      # opcional, soporta template strings

page:
  size: Letter                       # Letter | Legal | A3-A6 | B4-B5 | Tabloid | custom
  orientation: Portrait              # Portrait | Landscape
  margins:                           # all | horizontal + vertical | left/top/right/bottom
    horizontal: 1.5cm
    vertical: 1.8cm

culture: es-HN                       # cultura para formato de números/fechas

styles:                              # o `theme: <nombre>` — ver "Estilos y temas" abajo
  Default:
    fontFamily: Helvetica
    fontSize: 10
    foreground: "#0F172A"
  Title:
    basedOn: Default
    fontSize: 18
    bold: true

bands:
  - kind: ReportHeader               # ReportHeader | PageHeader | Detail | PageFooter | ReportFooter
    height: 60
    elements:
      - type: text                   # text | line | rectangle | table | image | barcode | chart
        bounds: { x: 0, y: 0, width: 500, height: 24 }
        content: "{{ $.titulo }}"
        style: Title
```

### Elementos disponibles

| Tipo | Campos clave |
|---|---|
| `text` | `content` (template), `style`, `wordWrap`, `autoHeight` |
| `line` | `orientation` (horizontal/vertical), `color`, `thickness` |
| `rectangle` | `fill`, `borderLine: { thickness, color }`, `cornerRadius`, `roundedCorners` |
| `table` | `rows` (JSON Path), `columns[]`, `headerStyle`, `rowStyle`, `alternateRowStyle`, `headerHeight`, `rowHeight`, `headerMode`, `groupBy`, `groupHeader`, `groupFooter`, `groups`, `summary`, `headerRule`, `rowSeparator`, `rowStyleBinding`, `rowStyleMap`, `fullRowBackground`, `outerBorder`, `cornerRadius`, `suppressAdvance`, `minRowsBeforeBreak` |
| `image` | `source` (path local, `data:image/png;base64,...` o template como `{{ $.logo }}`), `fit` (contain/fill). PNG/JPEG/GIF/WebP/ICO; SVG con `NetReporter.Images.Svg` |
| `barcode` | `value` (template), `format` (qr/code128/code39/ean13), `barcodeForeground`, `barcodeBackground` |
| `chart` | `chartType`, `rows`, `category`, `series[]`, `title`, `legend`, `showValues`, `showPercent`, `stacked`, `valueFormat`, `axisMin`/`axisMax`, `palette`, `innerRadius`, `lineWidth`, `showGrid`, `showMarkers`, `fill`, `borderLine` — ver [Gráficos](#-gráficos) |

Todos los elementos aceptan además `bounds: { x, y, width, height }`, un `style` opcional (un nombre, o un template que devuelve un nombre — ver [estilos dinámicos](#estilos-dinamicos)) y una condición `visible:` opcional.

### Estilos y temas

| Propiedad de estilo | Valores |
|---|---|
| `basedOn` | Nombre del estilo padre (cadena de herencia, máx. 16 niveles, ciclos rechazados) |
| `fontFamily`, `fontSize` | Nombre de fuente, tamaño en pt |
| `bold`, `italic` | `true` / `false` |
| `foreground`, `background` | Color hex (`"#0F172A"`) |
| `align` / `vAlign` | `left` · `center` · `right` · `justify` / `top` · `center` · `bottom` |
| `padding` | Misma forma que los márgenes de página (`all`, `horizontal`/`vertical`, o por lado) |
| `border` | `all`, `horizontalEdges`, o `top`/`bottom`/`left`/`right`, cada uno `{ thickness, color }` |
| `format` | Format string de .NET aplicado a los valores (`N2`, `C`, `yyyy-MM-dd`, …) |

En lugar de `styles` inline, un template puede referenciar un tema compartido con `theme: Corporativo`. Los temas son `StyleSheet`s que se pasan al enlazar — un nombre de tema desconocido lanza excepción:

```csharp
var report = template.Bind(json, new Dictionary<string, StyleSheet> { ["Corporativo"] = estilosCorporativos });
```

Si un template no tiene ni `styles` ni `theme`, se usa `StyleSheet.Minimal`.

### Propiedades de banda

| Propiedad | Efecto |
|---|---|
| `height` | Altura mínima reservada (pt) |
| `autoHeight: true` | La banda crece para acomodar su contenido (max con `height`) |
| `keepTogether: true` | Si la banda no cabe en la página actual, page break antes de emitirla. La altura se **mide con un layout en seco** (texto con auto-height y tablas incluidos), así que también funciona en **bandas Detail con tablas**. Una banda más alta que una página completa se emite normal (sin página vacía). |
| `visible` | Condición (expresión); si es falsa la banda se omite. Las condiciones de page header/footer pueden usar `pageNumber` / `totalPages`. |
| `printOnFirstPage` / `printOnLastPage` | Page header/footer: en `false` se omite en la primera / última página |

Las bandas Detail **sin** tablas nunca se parten: sus elementos se posicionan relativos al tope de la banda, así que una banda que no cabe pasa entera a la página siguiente, con o sin `keepTogether`.

```yaml
- kind: Detail
  height: 0
  autoHeight: true
  keepTogether: true              # toda la tarjeta (encabezado + tabla + total) se mueve como un bloque
  elements:
    - { type: rectangle, bounds: { x: 0, y: 0, width: 527, height: 30 }, fill: "#4338CA", cornerRadius: 8, roundedCorners: top }
    - { type: text, bounds: { x: 10, y: 9, width: 360, height: 14 }, content: "{{ $.clientes[0].nombre }}" }
    - type: table
      bounds: { x: 0, y: 30, width: 527, height: 0 }   # y = desplazamiento bajo el encabezado de la tarjeta
      rows: "$.clientes[0].servicios"
      columns: [...]
```

### Tabla con columnas

```yaml
- type: table
  bounds: { x: 0, y: 0, width: 527, height: 0 }
  rows: "$.lineas"
  headerStyle: TableHeader
  rowStyle: TableRow
  alternateRowStyle: TableRowAlt
  headerMode: RepeatOnPageBreak       # PrintOnce | RepeatOnPageBreak
  headerHeight: 22
  rowHeight: 18
  columns:
    - { header: "Código",      binding: "$.codigo",                  width: 70,  align: left }
    - { header: "Descripción", binding: "$.descripcion",             width: 197, align: left }
    - { header: "Cant.",       binding: "$.cantidad",                width: 50,  align: right }
    - { header: "Precio",      binding: "$.precio",                  width: 75,  format: "N2", align: right }
    - { header: "Total",       binding: "= $.cantidad * $.precio",   width: 75,  format: "N2", align: right, style: Mono }
    - { header: "ISV",         binding: "= $.cantidad * $.precio * $$.tasaIsv", width: 60, format: "N2", align: right }
```

El `style` opcional de una columna se combina sobre el estilo de fila (p. ej. una fuente monoespaciada para códigos o montos). Con `wordWrap: true` una columna envuelve su texto y la fila crece para que quepa, en vez de recortarlo (también en `groupHeader`). Un `binding` que empieza con `=` es una [expresión](#-expresiones-dsl) evaluada por fila: `$` es la fila, `$$` es la raíz de los datos.

La tabla empieza en la posición actual del flujo más `bounds.y` — úsalo para dejar espacio a un título arriba de la tabla dentro de la misma banda.

### Estilos de tabla

```yaml
- type: table
  rows: "$.cuentas"
  headerRule:   { thickness: 1,    color: "#0F172A" }   # una sola regla de ancho completo bajo el header, sin cajas por celda
  rowSeparator: { thickness: 0.25, color: "#CBD5E1" }   # línea fina bajo cada fila de datos ("libro rayado")
  outerBorder:  { thickness: 0.5,  color: "#94A3B8" }   # borde alrededor de toda la tabla (por segmento de página)
  cornerRadius: 6                                       # redondea el borde exterior como "tarjeta"

  rowStyleBinding: "$.tipo"                             # filas tipadas: elige un estilo por fila… (también "= expr")
  rowStyleMap:                                          # …de este mapa (claves desconocidas usan rowStyle)
    seccion:  SectionRow
    subtotal: SubtotalRow
    total:    TotalRow
  fullRowBackground: true                               # pinta el fondo de filas con estilo de borde a borde (sin costuras)

  suppressAdvance: true                                 # no mueve el cursor de la banda: la siguiente tabla empieza en la misma Y
  minRowsBeforeBreak: 2                                 # control de huérfanos: filas que deben caber bajo el encabezado (2 por defecto, 0 = apagado)
  columns: [...]
```

`suppressAdvance` permite tablas lado a lado (p. ej. un balance en forma de T): da a cada tabla su propio `bounds.x`/`width`. El auto-height de la banda sigue creciendo para contenerla, pero una tabla con `suppressAdvance` debe caber en una página — no maneja la paginación.

`minRowsBeforeBreak` es el control de huérfanos de las tablas que paginan por fila. Si el encabezado y esa cantidad de filas (más los primeros encabezados de grupo) no caben en lo que queda de la página, la tabla empieza en la siguiente en lugar de dejar el encabezado solo al pie. Dentro de una banda de detalle, los elementos que van arriba de la primera tabla, como el título de la sección, se mueven con ella. Una tabla con esa cantidad de filas o menos se mantiene entera junto con su `summary`. Una tabla que ya empieza al tope de una página nunca se mueve. El valor por defecto es 2; con `0` vuelve el comportamiento anterior. `samples/TemplateSample/orphan-control.yaml` muestra ambos casos y también se renderiza con el control apagado (`orphan-control-off.pdf`) para comparar.

### Rectángulos redondeados

```yaml
- type: rectangle
  bounds: { x: 0, y: 0, width: 527, height: 40 }
  fill: "#F1F5F9"
  borderLine: { thickness: 0.5, color: "#CBD5E1" }
  cornerRadius: 8
  roundedCorners: top            # all (default) | none | top | bottom | left | right
                                 # o una lista por comas: topLeft, topRight, bottomRight, bottomLeft
```

Redondear solo las esquinas `top` de una banda y las `bottom` de la siguiente hace que las bandas apiladas se lean como una sola tarjeta. Las esquinas redondeadas se dibujan en PDF, SVG y HTML.

### Imágenes y barcodes

```yaml
# Imagen embebida — path local o data URI inline
- type: image
  bounds: { x: 0, y: 0, width: 120, height: 60 }
  source: "logo.png"                            # o: data:image/png;base64,... ("logo.svg" necesita NetReporter.Images.Svg)
  fit: contain                                  # contain | fill

# QR vectorial (también: code128, code39, ean13)
- type: barcode
  bounds: { x: 0, y: 0, width: 90, height: 90 }
  value: "{{ $.cai }}"                          # template string evaluado
  format: qr
  barcodeForeground: "#0F172A"
  barcodeBackground: "#FFFFFF"
```

El `source` de una imagen también puede ser un template string (`"{{ $.logo }}"`). Si resuelve a vacío, a un archivo inexistente o a un data URI malformado, el elemento se omite en lugar de hacer fallar el reporte — útil para logos white-label opcionales.

Los barcodes se emiten como N `DrawRectangleCommand`s (uno por módulo oscuro) — totalmente **vectoriales**, escalan perfecto en PDF/SVG/HTML a cualquier zoom. Requiere referencia a `NetReporter.Barcodes` y pasar `ZXingBarcodeGenerator.Instance` al constructor del `LayoutEngine`:

```csharp
var layout = new LayoutEngine(SkiaTextMeasurer.Instance, ZXingBarcodeGenerator.Instance)
                 .Layout(report);
```

El Designer ya lo cablea — los barcodes funcionan out-of-the-box en preview/export.

### Tablas agrupadas (multinivel)

`groups:` agrupa filas consecutivas nivel por nivel (índice 0 = el más externo). Cada nivel tiene su propio encabezado y pie; `summary:` agrega una fila de total general después de todos los grupos:

```yaml
- type: table
  rows: "$.ventas"                                   # las filas deben venir ordenadas por región y luego categoría
  columns:
    - { header: "Producto", binding: "$.producto",              width: 207 }
    - { header: "Unidades", binding: "$.unidades",              width: 70, format: "N0", align: right }
    - { header: "Precio",   binding: "$.precio",                width: 80, format: "N2", align: right }
    - { header: "Total",    binding: "= $.unidades * $.precio", width: 95, format: "N2", align: right }
    - { header: "Margen",   binding: "$.margen",                width: 75, format: "N1", align: right }

  groups:
    - by: "$.region"                                 # JSON Path o "= expr"
      header: { height: 20, style: RegionHeader, content: "Región {{ #group }} · {{ #count }} productos" }
      footer:
        height: 18
        style: RegionFooter
        cells:                                       # paralelas a las columnas por índice
          - { content: "Total {{ #group }}" }
          - { aggregate: sum, format: "N0", align: right }
          - null                                     # vacía
          - { aggregate: sum, format: "N2", align: right }
          - { aggregate: avg, format: "N1", align: right }
    - by: "$.categoria"
      header: { height: 17, style: CategoryHeader, content: "{{ group(0) }} › {{ #group }} ({{ #count }})" }
      footer:
        height: 16
        cells: [ { content: "Subtotal {{ #group }}" }, { aggregate: sum }, { aggregate: min, format: "N2" }, { aggregate: sum, format: "N2" }, { aggregate: max } ]

  summary:                                           # total general sobre TODAS las filas (estilo por defecto: TableSummary)
    height: 22
    cells: [ { content: "TOTAL GENERAL · {{ #count }} líneas" }, { aggregate: sum, format: "N0" }, null, { aggregate: sum, format: "N2" } ]
```

- Agregadores: `sum` · `count` · `avg` · `min` · `max`. Cada celda del pie agrega el **binding de la columna en su mismo índice** (incluidas las columnas calculadas `= expr`) sobre las filas de su propio grupo. Conversión numérica segura desde `int`/`long`/`decimal`/`double`/`float`/strings parseables.
- En encabezados y pies: `{{ #group }}` = clave del nivel actual, `{{ #count }}` = filas del grupo, `{{ group(0) }}` = clave del nivel externo (`group(1)`, … para los más profundos). En `summary`, `#count` es el total de filas.
- El encabezado de grupo se mantiene con su primera fila (nunca queda huérfano al pie de la página); el header de la tabla se repite en cada página. La tabla misma solo empieza donde caben su encabezado y sus primeras filas (`minRowsBeforeBreak`, ver arriba).
- En XLSX, las filas de detalle de cada grupo se agrupan en el **outline** de Excel (colapsables).
- El atajo de un nivel de la 1.0 sigue funcionando: `groupBy` + `groupHeader` + `groupFooter`.

> **Limitación:** las filas deben venir pre-ordenadas por las claves de grupo — los grupos son tramos consecutivos, no hay sort interno.

### Template strings

| Placeholder | Resuelve a |
|---|---|
| `{{ pageNumber }}` | Número de página actual |
| `{{ totalPages }}` | Total de páginas |
| `{{ rowIndex }}` | Índice de fila (en contexto de tabla) |
| `{{ $.path.to.field }}` | Valor del JSON Path |
| `{{ $.path.to.field:N2 }}` | Valor del JSON Path con un format string de .NET (números y fechas) |
| `{{ #group }}` | Clave del grupo actual (en contexto de group header/footer) |
| `{{ #count }}` | Cantidad de filas en el grupo actual |
| `{{ cualquier expresión : formato }}` | Resultado de una [expresión](#-expresiones-dsl), con formato opcional |

### Unidades

`pt`, `mm`, `cm`, `in` — el parser las reconoce: `1.5cm`, `15mm`, `1in`, `42pt`.

---

## 🧮 Expresiones (DSL)

Desde la 1.1 los templates pueden llevar lógica, no solo datos. Una expresión se parsea **una vez** al cargar el template (texto → árbol sintáctico → cadena de delegates) y luego se evalúa por página/fila sin volver a tocar el texto — sin reflection, sin Roslyn, sin código arbitrario: es un lenguaje cerrado. Los errores de sintaxis fallan al cargar, con la posición exacta (`DslSyntaxException`).

### Dónde se permiten expresiones

| Lugar | Ejemplo |
|---|---|
| Cualquier template string | `content: "Total: {{ sum($.lineas[*].total) * 1.15 : N2 }}"` |
| Binding de columna / grupo / categoría / serie (prefijo `=`) | `binding: "= $.cantidad * $.precio"` |
| `rowStyleBinding` | `rowStyleBinding: "= $.saldo < 0 ? 'negativo' : 'ok'"` |
| `visible:` en elementos y bandas (desnuda o en `{{ }}`) | `visible: "$.descuento > 0"` |
| `style:` dinámico (devuelve un nombre de estilo) | `style: "{{ $.saldo > 0 ? 'Deuda' : 'AlDia' }}"` |

### Sintaxis

| Tipo | Sintaxis |
|---|---|
| Literales | `12`, `3.5`, `'texto'` o `"texto"`, `true`, `false`, `null` |
| Paths | `$.cliente.nombre`, `$.lineas[0].total`, `$.lineas[-1].total` (el último), `$.lineas[*].total` (lista), `$$.empresa` (siempre la raíz de datos — útil dentro de tablas) |
| Contexto | `pageNumber`, `totalPages`, `rowIndex`, `rowNumber` (base 1), `#group`, `#count`, `#level` |
| Aritmética | `+ - * / %` (aritmética decimal; `+` concatena si un lado es texto; división entre cero → `null`) |
| Comparación | `== != < <= > >=` (números, fechas y texto; comparar con `null` da falso) |
| Lógica | `&&` / `and`, `\|\|` / `or`, `!` / `not`, `??` (coalescencia de null), `cond ? a : b` |
| Sufijo de formato | `{{ expr : N2 }}` — el último `:` de nivel superior (que no sea de un ternario) inicia un format string de .NET |

### Funciones

| Grupo | Funciones |
|---|---|
| Lógica | `if(cond, a, b)` (perezosa — solo evalúa la rama elegida), `iif`, `coalesce(a, b, …)`, `isNull(x)`, `isEmpty(x)` |
| Texto | `upper`, `lower`, `trim`, `len`, `substr(s, inicio[, largo])`, `left(s, n)`, `right(s, n)`, `replace(s, a, b)`, `contains(s, x)`, `startsWith`, `endsWith`, `concat(…)`, `padLeft(s, n[, c])`, `padRight`, `join(lista[, sep])` |
| Números | `round(x[, decimales])`, `floor`, `ceil`, `abs`, `min(…)`, `max(…)`, `number(x)` |
| Agregados | `sum(lista)`, `avg(lista)`, `count(lista)`, `min(lista)`, `max(lista)` — las listas vienen de paths con `[*]` |
| Fechas | `date(x[, formato])`, `now()`, `today()`, `year(d)`, `month(d)`, `day(d)`, `addDays(d, n)`, `addMonths(d, n)` |
| Formato | `format(x, 'N2')`, `text(x)` |
| Grupos | `group(n)` — clave del nivel de grupo *n* (0 = el más externo) |

```yaml
content: "{{ upper($.cliente.nombre) }} · cuenta {{ padLeft($.cliente.numero, 10, '0') }}"
content: "{{ $.saldo > 0 ? 'Pago mínimo L ' + format(max($.saldo * 0.05, 250), 'N2') : 'Sin saldo pendiente' }}"
content: "Fecha límite: {{ format(addDays($.corte, 20), 'dd/MM/yyyy') }}"
content: "{{ count($.clientes[*].servicios[*]) }} servicios"       # los wildcards anidados se aplanan
```

Los valores se tipan como `decimal` (números), `string`, `bool`, `DateTime`, listas o `null`; los strings que parecen números o fechas ISO se convierten al comparar o formatear, así que `format($.fecha, 'dd/MM')` funciona con fechas JSON. El formato usa la `culture:` del reporte.

<a id="estilos-dinamicos"></a>**Estilos dinámicos:** un `style:` que contiene `{{ }}` se evalúa al renderizar y debe devolver un nombre de estilo. Si el resultado está vacío o el estilo no existe, el elemento cae a `Default`.

**Visibilidad condicional:** `visible:` en un elemento o banda lo oculta cuando la expresión es falsa (`null`, `false`, `0`, `""`, lista vacía). Los elementos ocultos no ocupan espacio en bandas con auto-height.

Desde C# el mismo motor está disponible directo:

```csharp
var expr = DslExpression.Parse("$.cantidad * $.precio * (1 - $$.descuento / 100)");
object? valor = expr.Evaluate(context, fila, raiz);                       // decimal
var binding = BindingFactory.Create("= $.cantidad * $.precio", raiz);     // IDataBinding<JsonElement, object?>
```

---

## 📈 Gráficos

![Gráficos del sample sales-dashboard: colores suaves, barras redondeadas y tarjetas con esquinas redondeadas](docs/images/sales-dashboard.png)

Un elemento `chart` lee sus filas con un JSON Path, toma una categoría por fila y un valor por serie:

```yaml
- type: chart
  chartType: bar                  # bar | horizontalBar | line | area | pie | donut
  bounds: { x: 0, y: 0, width: 527, height: 176 }
  style: ChartText                # fuente de etiquetas, ejes y leyenda
  rows: "$.meses"
  category: "$.mes"               # path o "= expr"
  title: "Ventas mensuales {{ $.anio }}"
  categoryLabel: "Mes"            # cabecera de la columna de categorías en XLSX (omitido = Category)
  legend: top                     # none | top | bottom | right (omitido = automático)
  valueFormat: "N0"
  showValues: false               # etiquetas de valor en barras / puntos / porciones
  stacked: false                  # bar, horizontalBar, area
  fill: "#FFFFFF"                 # fondo del gráfico (opcional)
  borderLine: { thickness: 0.5, color: "#E2E8F0" }
  cornerRadius: 8                 # fondo / borde redondeado (opcional)
  barRadius: 3                    # bar, horizontalBar: extremo libre de cada barra redondeado (opcional)
  colorScheme: soft               # default | soft (opcional)
  series:
    - { name: "{{ $.anio }}",     value: "= $.ventas / 1000" }   # sin color: lo da el esquema
    - { name: "{{ $.anio - 1 }}", value: "= $.anterior / 1000", color: "#CBD5E1" }
```

| Tipo | Notas |
|---|---|
| `bar` | Barras verticales; varias series se agrupan lado a lado, o se apilan con `stacked: true` |
| `horizontalBar` | Categorías en el eje Y — ideal para etiquetas largas (regiones, productos) |
| `line` | Una polilínea por serie con marcadores (`showMarkers`, `lineWidth`); un valor `null` corta la línea |
| `area` | Área rellena bajo cada línea (semitransparente), apilable |
| `pie` / `donut` | Usa la primera serie; una porción por categoría; `showPercent: true` rotula las porciones con porcentajes; `innerRadius` (0–0.9) define el hueco de la dona, que muestra el total con `showValues` |

En XLSX un gráfico se exporta como su tabla de datos: una columna para las categorías y una por serie. Las columnas de las series llevan el nombre de cada serie; la de las categorías lleva `categoryLabel` (un template string, como `title`) o `Category` si se omite. Ponlo en las plantillas que no estén en inglés.

**Look moderno (opcional).** Tres opciones dan a un gráfico un estilo más suave y actual. Todas están apagadas por defecto, así que los templates existentes se ven exactamente igual que antes:

| Opción | Efecto |
|---|---|
| `cornerRadius` | Redondea el fondo y el borde del gráfico (`fill` / `borderLine`), por ejemplo para que combine con tarjetas KPI redondeadas |
| `barRadius` | `bar` / `horizontalBar`: redondea el extremo libre de cada barra — arriba en una barra positiva, abajo en una negativa, a la derecha en una horizontal. En barras apiladas solo se redondea el segmento exterior. El radio se limita a la mitad del grosor de la barra y a su largo |
| `colorScheme: soft` | Paleta de tonos medios suaves (`ChartElement.SoftPalette`) para las series — o porciones — sin color explícito, con etiquetas oscuras dentro de las porciones de pie/donut y de las barras apiladas (el blanco no se lee sobre colores claros). Un `palette:` explícito o el `color:` de una serie siguen mandando |

Son comandos de dibujo normales con un radio (los mismos rectángulos redondeados de los elementos `rectangle`), así que no tienen un costo medible y se ven igual en PDF, SVG, HTML y ESC/POS. Desde C#: `CornerRadius`, `BarRadius` y `ColorScheme = ChartColorScheme.Soft` en `ChartElement`. En el Designer están en el panel del gráfico, bajo **Apariencia**.

Otras opciones: `axisMin` / `axisMax` (por defecto el eje siempre incluye el cero y usa ticks "redondos"), `palette: ["#…", …]` (colores por serie — o por categoría en pie/donut), `showGrid`. Las etiquetas de categoría que no caben se espacian automáticamente para no encimarse, y las etiquetas de valor se mantienen dentro de la caja del gráfico.

El motor convierte los gráficos en primitivas vectoriales (`DrawRectangleCommand`, `DrawLineCommand`, `DrawTextCommand` y el nuevo `DrawPathCommand`), así que se ven idénticos en PDF, SVG y HTML. El renderer XLSX, al ser semántico, exporta cada gráfico como su **tabla de datos** (categoría + una columna por serie, como Excel Table nativa) para que puedas graficarla en Excel.

Desde C#:

```csharp
var (categorias, series) = ChartElement.From(ventas, v => v.Mes,
    ("2025", v => (double?)v.Total), ("Meta", v => (double?)v.Meta));

var chart = new ChartElement
{
    Bounds = new Rect(0, 0, 500, 200),
    Kind = ChartKind.Line,
    Categories = categorias,
    Series = series,
    Title = "Ventas vs meta"
};
```

---

## 🎨 Renderers disponibles

### 📄 PDF — `NetReporter.Pdf`

Genera PDF vectorial con el backend PDF de **SkiaSharp** (`SKDocument`) y dibuja cada página con el mismo `SkiaPagePainter` del renderer SVG. El texto es seleccionable, el archivo se imprime con calidad nativa y las fuentes se embeben recortadas a los glifos usados. No requiere licencias de terceros.

```csharp
byte[] pdf = new PdfRenderer().Render(renderList);

// Válvula de escape: embeber las fuentes completas (se ve igual, ~200 KB más por variante)
byte[] full = new PdfRenderer(new PdfRendererOptions { SubsetFonts = false }).Render(renderList);

// Servidores que generan muchos documentos pequeños a la vez: un recorte por fuente para todo el proceso
byte[] fast = new PdfRenderer(new PdfRendererOptions { ShareFontSubsets = true }).Render(renderList);
```

`ShareFontSubsets` mantiene, por fuente, un único recorte con todos los glifos que el proceso ha usado hasta ahora, en vez de recortar y crear una tipografía nueva por documento. Los primeros documentos lo hacen crecer (cada uno de esos cuesta lo mismo que hoy); después deja de cambiar, desaparece el costo fijo por documento y el cache de glifos de Skia se mantiene caliente entre documentos, que es lo que importa cuando muchos hilos generan facturas a la vez. A cambio, el PDF embebe los glifos que haya usado cualquier documento anterior (sigue siendo un recorte pequeño, no la fuente de ~200 KB) y sus bytes dependen de lo que el proceso haya renderizado antes. Desactivado por defecto.

Se recortan las fuentes TrueType (`.ttf` / `.ttc`), también las que traen bitmaps para tamaños chicos junto a sus contornos (Calibri, Courier New; los bitmaps se descartan); las CFF (`.otf`), variables o a color, las de solo bitmaps y las que por licencia no permiten recorte, se embeben completas. Una imagen que aparece en varias páginas (un logo en el encabezado) se embebe una sola vez.

Renderizar desde varios hilos a la vez es seguro y escala: las fuentes, las imágenes decodificadas y las pinturas se cachean por documento (`SkiaPaintCache`), los avances de los glifos salen de una tabla compartida por el proceso (`GlyphAdvances`) y el texto se dibuja como glifos ya posicionados, así que ni medir ni colocar texto pasa por el lock global del strike cache de Skia.

### 🌐 HTML — `NetReporter.Html`

Emite HTML self-contained con CSS `@page` para impresión y CSS de pantalla con sombras y márgenes entre páginas. Los paths de los gráficos se escriben como elementos `<svg>` inline.

```csharp
string html = new HtmlRenderer().Render(renderList, new HtmlRenderOptions
{
    Title = "Factura",
    ShowScreenChrome = true,  // sombra/margen entre páginas en pantalla
    FullDocument = true,      // false → solo el markup de las páginas (fragmento para embeber)
    ShowZoomControls = false, // barra de zoom flotante (abajo a la derecha), nivel persistido en localStorage
    InitialZoom = 1.0         // zoom de la primera carga cuando ShowZoomControls = true
});
```

- 📱 Imprimible nativamente con Ctrl+P respetando el tamaño de página (la barra de zoom se oculta al imprimir)
- 🚀 Cero dependencias externas (solo `System.Net.WebUtility`)
- 🎨 CSS inline, fácil de embeber en cualquier página

### 🖼️ SVG — `NetReporter.Svg`

Una cadena SVG por página, escrita directamente desde el `RenderList` con la misma geometría y fuentes que el PDF (`PageGeometry`, `SkiaFonts`, `GlyphAdvances`): cada glifo lleva su posición x, así que el navegador conserva la maquetación aunque sustituya la fuente, y `font-family` nombra la familia pedida, la usada realmente y la genérica. Las imágenes incrustan sus bytes originales. No interviene ningún canvas de Skia: cada texto cuesta microsegundos y el render escala linealmente entre hilos. Lo usan el preview del designer y el visor.

```csharp
IReadOnlyList<string> svgs = new SvgRenderer().Render(renderList);
```

### 📊 XLSX — `NetReporter.Xlsx`

Renderer **semántico**: consume el `ReportDefinition` directo (sin `LayoutEngine`, sin `RenderList`). Los `TextElement`s se vuelven celdas, los `TableElement<TRow>` se vuelven rangos Excel reales (filtrables, ordenables, banded). Los elementos decorativos (Line / Rectangle / Barcode) se omiten intencionalmente — no tienen equivalente en una hoja de cálculo.

```csharp
byte[] xlsx = new XlsxRenderer().Render(report, new XlsxRenderOptions
{
    WorksheetName = "Factura",     // default: ReportDefinition.Name (truncado a 31 chars)
    EmitNativeTables = true,       // tablas → Excel Tables (filtros + sort + banded rows)
    FreezeTableHeaders = false,    // freeze pane debajo del header de cada tabla
    ImageConverter = SkiaImages.Converter   // SVG / ICO → PNG (NetReporter.Svg); sin él esas imágenes se omiten
});
```

- 📊 Tablas emitidas como **Excel Tables nativas** con filtros, sort y banded rows
- 🗂️ Tablas agrupadas: encabezados/pies de grupo como filas, filas de detalle en el **outline** de Excel (colapsables), fila `summary` al final
- 📈 Gráficos exportados como su tabla de datos (categoría + columnas por serie)
- 🎨 Estilos por celda (font, color, alineación) preservados desde el `StyleSheet`, incluidos los estilos dinámicos y las condiciones `visible:`
- 📐 Page setup (tamaño de papel, orientación, márgenes) mapeado al page setup de Excel
- 🖼️ Imágenes embebidas preservadas (tamaño en puntos → pixels @ 96dpi, respeta `fit`); la que el libro no puede llevar se convierte con `ImageConverter` o se omite — nunca aborta la exportación
- 🌍 Cultura por reporte respetada para formato de números/fechas

---

### 🧾 ESC/POS — `NetReporter.EscPos`

Salida raster para impresoras térmicas de tickets: la página se pinta con el `SkiaPagePainter` del PDF en una imagen de 1 bit a la resolución de la impresora y se envía como bloques `GS v 0`, más alimentación, corte y gaveta; `EscPosTcpPrinter` la manda por TCP. Consume `RenderList`, así que imprime todo lo que imprime el PDF. Ver [Impresoras térmicas ESC/POS](#-impresoras-térmicas-escpos-netreporterescpos).

```csharp
byte[] ticket = new EscPosRenderer(EscPosRendererOptions.ForRoll80()).Render(renderList);
await new EscPosTcpPrinter("192.168.1.50").SendAsync(ticket);
```

## 📐 Tamaños de papel

### US / ANSI
`Letter` · `Legal` · `Tabloid` · `Executive` · `Statement`

### ISO A
`A3` · `A4` · `A5` · `A6`

### ISO B
`B4` · `B5`

### Rollo de papel (impresoras térmicas POS)

`Roll80` (80 mm, 576 puntos) · `Roll58` (58 mm, 384 puntos) · `Roll(anchoPt)`. Son **continuos**: no hay saltos de página, el layout devuelve una sola página y `RenderList.Page.Size.Height` es la altura final (contenido + pie de página + margen inferior). `PageHeader` y `PageFooter` se imprimen una vez, arriba y justo después del contenido, así que `{{ totalPages }}` siempre es `1`. Los márgenes laterales por defecto (4 mm en 80 mm, 5 mm en 58 mm) coinciden con la franja no imprimible de las impresoras, de modo que el ancho de contenido es exactamente el área imprimible (72 mm / 48 mm). `orientation: landscape` se rechaza en rollos.

```yaml
page:
  size: roll80          # o roll58, o `roll` + width: 200 (puntos)
  margins: { horizontal: 4mm, vertical: 4mm }
```

```csharp
PageSetup.Roll80                      // 226.77 pt de ancho, continuo
PageSetup.Roll(Units.Mm(76))          // cualquier ancho, márgenes de 4 mm
```

Imprímelo con [`NetReporter.EscPos`](#-impresoras-térmicas-escpos-netreporterescpos), o expórtalo a PDF/SVG/HTML como cualquier reporte (la página mide lo que mide el ticket).

### Custom (ej. ticket POS de altura fija)

```yaml
page:
  size: custom
  width: 226.77        # 80mm en puntos
  height: 600
```

### Transformaciones fluent (API C#)

```csharp
PageSetup.A4.Landscape().WithMargins(Units.Cm(1.5))
PageSetup.Custom(226.77, 600).WithMargins(8)
```

---

## 🧪 Tests

```bash
dotnet test
```

```
┌─────────────────────────────────────┬───────┐
│ Proyecto                            │ Tests │
├─────────────────────────────────────┼───────┤
│ NetReporter.Core.Tests              │  152  │
│ NetReporter.Templates.Tests         │  241  │
│ NetReporter.Html.Tests              │   20  │
│ NetReporter.Svg.Tests               │  116  │
│ NetReporter.Pdf.Tests               │   30  │
│ NetReporter.Xlsx.Tests              │   26  │
│ NetReporter.Barcodes.Tests          │   14  │
│ NetReporter.Viewer.Tests            │   71  │
│ NetReporter.Viewer.Desktop.Tests    │   47  │
│ NetReporter.EscPos.Tests            │   50  │
│ NetReporter.Images.Svg.Tests        │  168  │
├─────────────────────────────────────┼───────┤
│ Total                               │  935  │
└─────────────────────────────────────┴───────┘
```

**Cobertura por área:**

- 🧠 **Core**: parsing de colores hex, transformaciones de PageSetup, StyleSheet (herencia + ciclos + caché), factories de BorderSet, **algoritmo de word-wrap**, **auto-height de bandas**, **KeepTogether en bandas report y detail (medición en seco)**, **grupos anidados + summary + min/max**, **keep-with-next del encabezado de grupo**, **tablas multipágina con PageHeader repetido**, **borde exterior / regla de header / separadores / estilos por tipo de fila**, **offset `bounds.y` de tablas**, **rectángulos redondeados**, **gráficos (bar/line/area/pie/donut/horizontal, leyenda, etiquetas dentro de la caja)**, **visible / estilo dinámico**, **page chrome con `totalPages`**.
- 📝 **Templates**: JSON Path, TemplateString (placeholders + literales + escape + `:format`), **DSL de expresiones (operadores, funciones, errores con posición, separación del formato)**, **schema YAML 1.1 (gráficos, grupos, visible, estilo dinámico, flags de texto, flags de banda)**, YamlReportRewriter (cada método de mutación, **movimientos/borrados multi-elemento, clipboard copiar/pegar, patches de imagen/barcode/gráfico, editor de series**), resolución de FileName, parsing de `cornerRadius` / `roundedCorners`.
- 🌐 **Html**: HTML válido, escape de caracteres especiales, fuentes, alineaciones, líneas, rectángulos (incl. esquinas redondeadas), **paths como SVG inline**, multipágina, CSS de impresión, modo fragmento, barra de zoom opt-in.
- 🖼️ **Svg**: rectángulos redondeados y cuadrados, **paths rellenos y con trazo**, **resolución de fuentes que conserva el peso pedido**, **tramos con fuente de respaldo por carácter**, **métricas lineales (sin hinting)**.
- 📄 **Pdf**: una página PDF por `RenderPage` con el tamaño de página, **imágenes embebidas sin pérdida**, **recortador TrueType** (conserva IDs y avances de glifo, glifos compuestos, checksums, colecciones `.ttc`, rechazo de CFF / licencia / fuente truncada), mapeo a fuentes recortadas.
- 📊 **Xlsx**: texto → celdas, tablas → rangos, Excel Tables nativas, **grupos anidados con outline + summary**, **gráficos como tablas de datos**, **estilos dinámicos**, mapeo de page setup, sanitización del nombre de hoja, embedding de imágenes, formato por cultura.
- ▦ **Barcodes**: finder patterns de QR, densidad de barras Code 128, validación estricta EAN-13, edge cases (empty/null/throwing fallback).

El Designer (UI) no tiene tests automatizados; sus features de la 1.1 se verificaron manualmente en Chrome (creación desde el toolbox, pickers, multi-selección, marco, arrastre en grupo, alinear, copiar/pegar, resize, exports).

---

## ⚠️ Limitaciones conocidas

| Feature | Estado | Workaround actual |
|---|---|---|
| **Subreportes** | ❌ | Usa varias bandas Detail / tablas sobre distintos paths del JSON |
| **Un `ReportHeader` / `ReportFooter` / `PageHeader` / `PageFooter` por reporte** | ⚠️ | El motor de layout usa la primera banda de cada uno de esos tipos e ignora las demás. Agrupa los bloques en una sola banda (con `autoHeight: true` para que crezca); bandas `Detail` puedes poner las que quieras |
| **Bandas Detail iteradas por datos** | ❌ | Una banda Detail es un bloque estático; para repetir datos usa tablas (y grupos) en lugar de repetir bandas |
| **Agrupar sin ordenar** | ⚠️ | Los grupos son tramos consecutivos: ordena las filas por las claves de grupo antes de enlazar |
| **Tipos de gráfico** | ⚠️ | bar / horizontalBar / line / area / pie / donut. Sin scatter, combinados ni doble eje; sin títulos de ejes (usa un elemento de texto) |
| **DSL de expresiones** | ⚠️ | Conjunto cerrado de funciones — sin funciones definidas por el usuario, sin filtrado (`where`) dentro de listas |
| **Elementos ocultos en el Designer** | ⚠️ | Un elemento cuyo `visible:` es falso no se dibuja, así que no se puede clickear: edita su YAML (o quita la condición) para recuperarlo |
| **Tablas lado a lado entre páginas** | ⚠️ | Una tabla con `suppressAdvance` no maneja la paginación — mantenla en una página |
| **XLSX: líneas / rectángulos / barcodes** | ⚠️ | Elementos decorativos omitidos a propósito — XLSX es semántico, no pixel-perfect |
| **XLSX: gráficos** | ⚠️ | Se exportan como tablas de datos (ClosedXML no tiene API de gráficos); inserta un gráfico de Excel sobre la tabla si lo necesitas |
| **PDF: fuentes CFF (`.otf`), variables y a color** | ⚠️ | Se embeben completas en lugar de recortadas (PDFs más pesados); prefiere fuentes TrueType (`.ttf`) |
| **Imágenes SVG** | ⚠️ | Opt-in (`NetReporter.Images.Svg`) y dibujadas como trama (300 ppp de la caja del elemento, hasta 2048 px), no como vector. La revisión es estricta a propósito y un SVG rechazado se omite: archivos guardados por Illustrator con *Conservar capacidades de edición de Illustrator* (declaran entidades de DTD — exporta como SVG simple), fuentes SVG, variables CSS y selectores más allá de `elemento`, `.clase`, `#id` y un descendiente/hijo, referencias a un id que no existe, filtros de turbulencia / morfología / iluminación, más de ~15 primitivas en un filtro, animaciones. Valida lo que se sube con `SvgImages.Check`. La revisión acota los amplificadores que conocemos (no es un sandbox ni da un tiempo máximo garantizado): un documento en los límites tarda unos segundos (hasta ~3 s medidos en un núcleo), una vez por documento |
| **Native AOT: XLSX** | ⚠️ | ClosedXML emite un aviso de trimming propio al publicar (`IL2104` / `IL2090`). XLSX funcionó en todas las pruebas con AOT; si no exportas XLSX, referencia los paquetes sueltos en lugar del meta-paquete `NetReporter` ([detalles](#-native-aot-y-trimming)) |

### Deuda técnica documentada

1. **`EstimateTextMeasurer` aproximado** — `chars * fontSize * 0.55`. La medición real la hace SkiaSharp al pintar. Para layout que dependa de medir texto real, pasa `SkiaTextMeasurer.Instance` al `LayoutEngine` (el Designer y los samples lo hacen).
2. **Re-serialización YAML pierde comentarios** — el rewriter usa parse → modify POCO → re-serialize. Si vas a editar a mano YAML con comentarios, hazlo después de usar el Designer.

(El ítem de deuda de la 1.0 "reflection en `LayoutEngine.RenderTableElement`" desapareció: las tablas ahora despachan su tipo de fila con `ITableVisitor<T>`, tanto en el layout engine como en el renderer XLSX.)

---

## ✅ Completado

- [x] **Fase 1** — Pipeline IR → Layout → RenderList → PDF
- [x] **Fase 2.1** — Templates YAML + JSON binding
- [x] **Fase 2.2** — HTML renderer
- [x] **Fase 2.3** — Designer visual con drag-and-drop
- [x] **Fase 2.4** — Resize handles + snap + nudge + undo/redo
- [x] **Fase 2.5** — Toolbox para crear elementos
- [x] **Fase 2.6** — Save/Load templates a disco
- [x] **Fase 2.7** — Soporte completo de tablas en designer
- [x] **Fase 2.8** — Editor de columnas inline + resize redistributivo
- [x] **Fase 2.9** — Samples builtin + import file
- [x] **Fase 2.10** — `fileName` con template strings + sanitización
- [x] **Fase 3.1** — Word wrap real (`ITextMeasurer` + `SkiaTextMeasurer`)
- [x] **Fase 3.2** — Auto-height en bandas y text elements
- [x] **Fase 3.3** — `KeepTogether` para bloques atómicos
- [x] **Fase 3.4** — Tablas agrupadas con subtotales (`groupBy` + headers/footers + sum/count/avg)
- [x] **Fase 4.1** — Imágenes embebidas (PNG/JPEG/GIF/WebP, path local o data URI)
- [x] **Fase 4.2** — Barcodes y QR vectoriales (ZXing.Net opt-in)
- [x] **Fase 4.3** — Designer integra 9 samples builtin (clientes, invoice-laser/paperoll, wrap-demo, grouped-invoice, invoice-with-qr, barcodes-demo, keep-together, **invoice-complete** flagship)
- [x] **Fase 4.4** — XLSX renderer semántico (ClosedXML, Excel Tables nativas) + export ⭳ XLSX en el Designer
- [x] **Fase 4.5** — Zoom en el preview del Designer (25%–400%, ajustar al ancho, atajos, persistido)
- [x] **Fase 4.6** — Barra de zoom flotante opcional en el renderer HTML
- [x] **Fase 4.7** — `source` de imagen con template strings; imágenes faltantes se omiten en lugar de hacer fallar el reporte
- [x] **Fase 4.8** — Estilos de tabla: borde exterior + corner radius, regla de header, separadores de fila, estilos por tipo de fila, fondos de fila completa, estilos por columna, tablas lado a lado
- [x] **Fase 4.9** — Rectángulos redondeados con control por esquina (`cornerRadius` + `roundedCorners`)
- [x] **Fase 4.10** — Paquetes NuGet + workflow de publicación en GitHub Actions (versionado por tags)
- [x] **Fase 5.1 (v1.1)** — DSL de expresiones: parser + delegates compilados, más de 40 funciones, bindings `= expr`, `visible:`, `style:` dinámico
- [x] **Fase 5.2 (v1.1)** — Grupos multinivel (`groups:`), fila `summary:`, agregados `min`/`max`, `group(n)`, outline de Excel
- [x] **Fase 5.3 (v1.1)** — KeepTogether en DetailBand: refactor del layout engine (`LayoutRun`), medición de bandas en seco, visitor de tablas en lugar de reflection
- [x] **Fase 5.4 (v1.1)** — Gráficos (bar / horizontalBar / line / area / pie / donut) + `DrawPathCommand` en SVG/PDF/HTML + tablas de datos en XLSX
- [x] **Fase 5.5 (v1.1)** — Multi-selección en el Designer (Shift+clic, marco, Ctrl+A), mover/nudge/alinear en grupo, copiar/cortar/pegar/duplicar
- [x] **Fase 5.6 (v1.1)** — Toolbox + pickers del Designer para imagen (subir), barcode y gráfico (editor de series), campo `visible:`, sugerencias de bindings desde `data.json`
- [x] **Samples (v1.1)** — `sales-dashboard`, `nested-groups`, `account-statement`, `contracts-keep-together`
- [x] **Fase 6.1 (v1.2)** — Renderer PDF sobre el backend PDF de SkiaSharp (se elimina QuestPDF), recortador TrueType propio, fuentes de respaldo, resolución de fuentes que conserva el estilo y métricas lineales en Linux
- [x] **Fase 7 (v1.3)** — Fuentes registradas por la app (`SkiaFonts.RegisterFont*`), `NetReporter.Fonts.Liberation`, tokens de cancelación
- [x] **Fase 8 (v1.4)** — `NetReporter.Viewer`, writer SVG directo, papel en rollo (`Roll80` / `Roll58`) + `NetReporter.EscPos`, herramientas de insertar/dibujar del Designer, reglas, cuadrícula, guías inteligentes, editores CodeMirror e interfaz ES/EN
- [x] **Fase 9 (v1.5)** — Look de gráficos: barras redondeadas (`barRadius`), tarjeta redondeada (`cornerRadius`), esquema de color suave (`colorScheme: soft`) + bloque de apariencia en el Designer
- [x] **Fase 10 (v1.6)** — Control de huérfanos en tablas (`minRowsBeforeBreak`) + sample `orphan-control`
- [x] **Fase 11 (v1.9)** — Imágenes SVG (`NetReporter.Images.Svg`) tras una revisión de seguridad, conversor de imágenes para XLSX, exportación XLSX que sobrevive a imágenes ilegibles
- [x] **Tests** — 935 tests verdes en 11 proyectos

---

## 🛣️ Roadmap

Todos los ítems del roadmap de la 1.0 se entregaron en la **1.1.0**. Candidatos para la próxima iteración:

- [ ] Subreportes (un reporte embebido en una banda, enlazado a un sub-path del JSON)
- [ ] Bandas Detail iteradas por datos (repetir una banda libre por cada fila del JSON)
- [ ] Más tipos de gráfico: scatter, combinado (barras + líneas), eje secundario, títulos de ejes
- [ ] DSL: filtrado y proyección de listas (`where`, `select`), funciones registradas por el usuario desde C#
- [ ] Designer: mostrar los elementos ocultos (`visible: false`) como "fantasmas" para que sigan siendo seleccionables

---

## 📄 Licencias

| Componente | Licencia |
|---|---|
| **NetReporter** | MIT |
| **SkiaSharp** | MIT (Skia: BSD-3-Clause) |
| **YamlDotNet** | MIT |
| **ZXing.Net** | Apache 2.0 (solo si se referencia `NetReporter.Barcodes`) |
| **ClosedXML** | MIT (solo si se referencia `NetReporter.Xlsx`) |
| **HTMX** | BSD-2-Clause |
| **Alpine.js** | MIT |
| **Tailwind CSS** | MIT |
| **Liberation Fonts 2.1.5** | SIL OFL 1.1 — embebidas solo en `NetReporter.Fonts.Liberation` (la licencia va como `LICENSE-Liberation.txt`) |
| **Svg.Skia 5.2.3** | MIT — solo si se referencia `NetReporter.Images.Svg`. Trae Svg.Custom (MS-PL), ExCSS (MIT) y HarfBuzzSharp (MIT, con su librería nativa) |
| **Lato** (solo fixture de tests) | SIL OFL 1.1 — `tests/TestAssets/Fonts`, no se incluye en ningún paquete |

---

## 📎 Referencias internas

- [`NetReporter-Prototype-Invoice.md`](NetReporter-Prototype-Invoice.md) — spec original del prototipo (≈2000 líneas en español). Solo histórico; el engine actual ya lo superó con creces.
- [`CLAUDE.md`](CLAUDE.md) — guía para asistentes Claude Code en este repo.

---

<div align="center">

**Hecho con .NET 10 · SkiaSharp · YamlDotNet · ZXing.Net · ClosedXML · HTMX · Alpine.js · Tailwind · CodeMirror**

</div>
