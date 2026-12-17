# NetReporter

**Reporting engine for .NET 10 with an intermediate representation: one template produces PDF, HTML, SVG, XLSX and ESC/POS thermal tickets.**

[![NuGet](https://img.shields.io/nuget/v/NetReporter?style=flat-square&logo=nuget&label=NuGet)](https://www.nuget.org/packages/NetReporter)
[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?style=flat-square&logo=dotnet)](https://dotnet.microsoft.com/)
[![License](https://img.shields.io/badge/license-MIT-22c55e?style=flat-square)](https://github.com/mchinchilla/NetReporter/blob/main/LICENSE)

![NetReporter Designer: YAML editor, toolbox, live SVG preview and the properties drawer of a grouped table](https://raw.githubusercontent.com/mchinchilla/NetReporter/main/docs/images/designer.jpg)

![NetReporter Viewer: the pastel variant of the complete invoice with thumbnails, zoom, print and download inside an ASP.NET Core app](https://raw.githubusercontent.com/mchinchilla/NetReporter/main/docs/images/viewer.jpg)

Write a report once — in C# or as a YAML template bound to JSON — and render it as a vector PDF with embedded font
subsets, paginated HTML, SVG pages, a native Excel workbook or a raster ticket for 58/80 mm receipt printers. A visual
web designer edits the templates, and an embeddable viewer shows them to the users of your ASP.NET Core app.

Full documentation (English and Spanish), the YAML schema reference, fifteen sample templates and the
visual web designer live on GitHub: <https://github.com/mchinchilla/NetReporter>

**New in 1.10:** table columns and group headers take `wordWrap: true` (`TableColumn<TRow>.WordWrap`, `GroupHeader.WordWrap`): the text wraps instead of being clipped and the row grows to fit, moving whole to the next page when it doesn't. Off by default; text that fits on one line is laid out exactly as before.

**New in 1.9:** SVG images. With the opt-in package `NetReporter.Images.Svg` and one `SvgImages.Register()` at startup, an `image` element whose source is an SVG (a company logo) is drawn in PDF, per-page SVG, ESC/POS and XLSX, as a raster made once per document. The SVG is treated as untrusted input: a file with external references, script, DTD entities or out-of-proportion content is skipped, and `SvgImages.Check(bytes)` tells an upload form why. An image a renderer cannot read never aborts the document any more — the XLSX export used to fail on SVG and ICO. Pass `new XlsxRenderOptions { ImageConverter = SkiaImages.Converter }` when you call `XlsxRenderer` yourself.

**1.8:** CSV export of a report's first table (`CsvRenderer`), also in the viewer's download menu. **1.7:** viewer hooks for multi-tenant hosts.

**1.6:** table orphan control — a table never starts with a lone header (and section title) at the bottom of a page: `minRowsBeforeBreak` rows (default 2) must fit under it, and short tables stay whole with their total. This changes page breaks of existing reports; set `minRowsBeforeBreak: 0` to keep the previous pagination.

**1.5:** charts with an optional modern look — rounded bars (`barRadius`), rounded chart cards (`cornerRadius`) and a soft, mid-tone color scheme (`colorScheme: soft`).

**1.4:** `NetReporter.Viewer` (paginated report viewer for ASP.NET Core apps), an SVG writer that is ~10× faster
and scales across threads, continuous roll pages (`Roll80` / `Roll58`) and `NetReporter.EscPos` for thermal printers
(raster `GS v 0`, cut, cash drawer, printer status). **1.3** added app-registered fonts and `NetReporter.Fonts.Liberation`
for hosts without system fonts; **1.2** removed the QuestPDF dependency. See the GitHub README for the list of
behavior changes before upgrading production templates.

## Install

```bash
dotnet add package NetReporter   # meta-package: Core + Templates + every renderer + Barcodes
```

Or reference only the pieces you need. All packages share the same version number and depend on each other with that exact version, so update every `NetReporter.*` package together.

| Package | Contents |
|---|---|
| `NetReporter.Core` | Report IR (bands, elements, styles, charts), typed data bindings, layout engine, `RenderList` |
| `NetReporter.Templates` | YAML templates, JSON Path bindings (`$.client.name`), template strings (`{{ pageNumber }}`), expression DSL |
| `NetReporter.Pdf` | PDF renderer (vector, selectable text, subset-embedded fonts) via SkiaSharp's PDF backend |
| `NetReporter.Svg` | SVG renderer, one document per page, written directly with the PDF's geometry and fonts (no Skia canvas: microseconds per text, scales across threads) |
| `NetReporter.Html` | Paginated, self-contained HTML/CSS `@page` renderer |
| `NetReporter.Xlsx` | Semantic XLSX renderer via ClosedXML: text becomes cells, tables become native Excel Tables |
| `NetReporter.Barcodes` | QR / Code 128 / Code 39 / EAN-13 via ZXing.Net (opt-in) |
| `NetReporter.Fonts.Liberation` | Liberation Sans / Serif / Mono embedded (SIL OFL 1.1), for hosts where SkiaSharp sees no system fonts (opt-in, not in the meta-package) |
| `NetReporter.Images.Svg` | SVG images in PDF / SVG / ESC/POS / XLSX: `SvgImages.Register()` reads them with Svg.Skia behind a safety check for untrusted files, and `SvgImages.Check(bytes)` validates an upload (opt-in, not in the meta-package) |
| `NetReporter.Viewer` | Report viewer for ASP.NET Core apps: `app.MapNetReporterViewer("/reports", …)` serves a paginated viewer (`<netreporter-viewer>` web component, no CDN) with thumbnails, zoom, print and PDF/XLSX/HTML download. With `options.EscPos` it adds the ESC/POS download and a "print ticket" button that checks the printer status first; the printer is resolved per request on the server or, with `AllowClientSettings`, configured per browser (filtered by `IsPrinterAllowed`) (opt-in, not in the meta-package) |
| `NetReporter.EscPos` | ESC/POS output for 58/80 mm thermal receipt printers: the laid-out report (ideally a continuous `Roll80`/`Roll58` page) is rasterized with the same painter as the PDF and sent as `GS v 0` blocks with feed, cut and cash-drawer commands; `EscPosTcpPrinter` sends it over TCP (port 9100) and reads the printer status. Every setting is a runtime option (opt-in, not in the meta-package) |

## How it works

`ReportDefinition` (the IR) → `LayoutEngine` → `RenderList` (absolute draw commands) → renderer.
The same layout feeds the PDF, HTML and SVG renderers, so the three outputs match pixel for pixel.
XLSX is the semantic exception: it reads the `ReportDefinition` directly so that spreadsheet cells map
to elements instead of pixels.

## Quick start (C# API)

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
    Name = "Hello",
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
                    Content = Expr.Str("Hello NetReporter"),
                    Style = new StyleRef("Title")
                }
            }
        }
    }
};

var pdf = new PdfRenderer().Render(new LayoutEngine().Layout(report));
File.WriteAllBytes("hello.pdf", pdf);
```

## Quick start (YAML template)

```yaml
name: MyReport
title: "Report {{ $.title }}"
fileName: "report-{{ $.id }}"      # optional, resolved at export time

page:
  size: Letter                       # Letter | Legal | A3-A6 | B4-B5 | Tabloid | custom
  orientation: Portrait
  margins: { horizontal: 1.5cm, vertical: 1.8cm }

culture: en-US

styles:
  Default: { fontFamily: Helvetica, fontSize: 10, foreground: "#0F172A" }
  Title:   { basedOn: Default, fontSize: 18, bold: true }

bands:
  - kind: ReportHeader               # ReportHeader | PageHeader | Detail | PageFooter | ReportFooter
    height: 60
    elements:
      - type: text                   # text | line | rectangle | table | image | barcode
        bounds: { x: 0, y: 0, width: 500, height: 24 }
        content: "{{ $.title }}"
        style: Title
```

```csharp
using NetReporter.Core.Layout;
using NetReporter.Pdf;
using NetReporter.Templates;

var template = YamlReportLoader.Load("report.yaml");
var report   = template.Bind(File.ReadAllText("data.json"));   // JSON data bound via JSON Path

var layout = new LayoutEngine().Layout(report);
File.WriteAllBytes("report.pdf", new PdfRenderer().Render(layout));
```

## Renderers

```csharp
byte[]                pdf  = new PdfRenderer().Render(layout);
string                html = new HtmlRenderer().Render(layout, new HtmlRenderOptions { Title = "Invoice" });
IReadOnlyList<string> svgs = new SvgRenderer().Render(layout);          // one SVG per page
byte[]                xlsx = new XlsxRenderer().Render(report);         // semantic: takes the ReportDefinition
```

## Report viewer (ASP.NET Core)

```csharp
app.MapNetReporterViewer("/reports", async (request, ct) =>
{
    var data = await LoadInvoiceJsonAsync(request["id"], ct);   // your data access
    return data is null ? null : invoiceTemplate.Bind(data);       // null → 404
}).RequireAuthorization();
```

`/reports/invoice?id=42` opens a full-page viewer. To embed it in your own page:

```html
<script type="module" src="/reports/_viewer/viewer.js"></script>
<netreporter-viewer src="/reports/invoice/open?id=42" lang="es"></netreporter-viewer>
```

The report is laid out once per open; pages are rendered to SVG on demand and print/downloads reuse the same layout. The viewer ships in Spanish and English (negotiated from `Accept-Language`, or pinned with `options.Language`); other languages can be registered with `NetReporterViewer.registerLanguage` (see the README).

## Thermal tickets (ESC/POS)

```csharp
using NetReporter.EscPos;

// page.size: roll80 in YAML, or PageSetup.Roll80 in C#: one continuous page, cut once at the end
var layout = new LayoutEngine(SkiaTextMeasurer.Instance, ZXingBarcodeGenerator.Instance).Layout(report);

var renderer = new EscPosRenderer(EscPosRendererOptions.ForRoll80());   // or ForRoll58()
var printer  = new EscPosTcpPrinter(new EscPosTcpPrinterOptions { Host = "192.168.1.50" });

var status = await printer.QueryStatusAsync(ct);                       // ready / paper-end / cover-open / offline
if (status.ReadyToPrint)
    await printer.PrintAsync(layout, renderer, ct);
```

![The ticket-complete sample: an 80 mm continuous ticket with logo, item table, QR and Code 128, as shown in the Designer](https://raw.githubusercontent.com/mchinchilla/NetReporter/main/docs/images/designer-ticket.jpg)

## Features

- Layout engine with pagination, repeated table headers and Report/Page Header/Footer + Detail bands.
- Real word wrap, auto-height bands and `keepTogether` blocks (report and detail bands) that never split across pages.
- Table orphan control (`minRowsBeforeBreak`): a table and its section title move to the next page instead of leaving a lone header at the bottom.
- Typed tables (`TableElement<TRow>`), multi-level grouped tables with `sum` / `count` / `avg` / `min` / `max`
  subtotals and a grand-total row, computed columns (`binding: "= $.qty * $.price"`).
- Expression DSL compiled once to delegates: arithmetic, comparisons, ternaries, 40+ text/number/date/aggregate
  functions, `visible:` conditions and dynamic styles.
- Charts: bar, horizontal bar, line, area, pie and donut, drawn as vector primitives (XLSX gets the data table), with optional rounded bars and cards and a soft, mid-tone color scheme.
- Embedded images (PNG/JPEG/GIF/WebP/ICO, and SVG with `NetReporter.Images.Svg`), vector barcodes and QR codes.
- Inheritable style sheet (`basedOn`) with cycle detection, per-report culture for number and date formats.
- Page sizes: Letter, Legal, A3-A6, B4-B5, Tabloid, custom sizes and continuous 80 mm / 58 mm roll pages that grow with the content.
- Visual web designer (drag, draw, resize, rulers, smart guides, live preview) and an embeddable viewer for ASP.NET Core apps.
- No reflection in hot paths: bindings are typed `Func<TRow, TValue>` delegates.

## Requirements and notes

- .NET 10.
- The PDF renderer uses SkiaSharp's own PDF backend: no third-party license is required.
  (Up to 1.1 it was hosted by QuestPDF; remove any `QuestPDF.Settings.License` line when upgrading.)
- Rendering is thread-safe and scales across cores. Servers that generate many small documents concurrently can
  set `new PdfRendererOptions { ShareFontSubsets = true }` to reuse one font subset per typeface across the whole
  process instead of building one per document.
- On Linux, SkiaSharp needs `libfontconfig1` installed on the host, and `fonts-liberation` keeps templates that use
  Helvetica / Arial / Courier / Times on their metrics (`apt-get install libfontconfig1 fonts-liberation`).
  The Linux native binaries themselves ship with the packages.
- Without fontconfig (`SkiaSharp.NativeAssets.Linux.NoDependencies`) or without installed fonts, SkiaSharp sees no
  fonts: reference `NetReporter.Fonts.Liberation` and call `LiberationFonts.Register()` at startup, or load your own with
  `SkiaFonts.RegisterFontDirectory(dir)` / `SkiaFonts.RegisterFont(path)`. With no usable font at all, rendering throws
  `InvalidOperationException` instead of producing a PDF without text.
- SVG images need `NetReporter.Images.Svg` and `SvgImages.Register()` at startup; without them an SVG image is
  skipped (HTML still shows it). The package brings Svg.Skia and HarfBuzzSharp, whose Linux native binaries ship
  with it and need nothing installed on the host. SVG `<text>` uses the fonts NetReporter resolves, registered ones
  included. The SVG is drawn as a raster (300 dpi of the element's box, up to 2048 px). `Register()` also turns off,
  process-wide, the reader's loading of external files (`Svg.SvgDocument.ResolveExternal*` = `None`), which matters
  if the application uses Svg.Skia or SVG.NET for something else.
- Native AOT and trimming: every package is `IsAotCompatible` (YAML and the viewer's JSON use source generation),
  verified with Native AOT publishes on macOS arm64, Linux arm64/x64 and Windows arm64/x64. Deploy the whole publish folder:
  SkiaSharp's native library (and HarfBuzzSharp's, with `NetReporter.Images.Svg`) sits next to the executable.
  ClosedXML, behind `NetReporter.Xlsx`, still reports one trim warning of its own (`IL2104`) when publishing.
  [Details](https://github.com/mchinchilla/NetReporter#-native-aot-and-trimming).
- `LayoutEngine.Layout`, `PdfRenderer.Render`, `SvgRenderer.Render` and `HtmlRenderer.Render` accept a
  `CancellationToken` (e.g. `HttpContext.RequestAborted`).

## License

NetReporter is released under the MIT license. Third-party components keep their own licenses:
SkiaSharp (MIT), YamlDotNet (MIT), ClosedXML (MIT),
ZXing.Net (Apache 2.0, only when `NetReporter.Barcodes` is referenced),
the Liberation fonts (SIL OFL 1.1, only in `NetReporter.Fonts.Liberation`) and
Svg.Skia (MIT; it brings Svg.Custom under MS-PL, ExCSS and HarfBuzzSharp under MIT — only when `NetReporter.Images.Svg` is referenced).
