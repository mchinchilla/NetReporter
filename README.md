<div align="center">

**🇺🇸 English** · [🇪🇸 Español](README.es.md)

# 🧾 NetReporter

**Reporting engine for .NET 10 with an IR — one template produces PDF, HTML, SVG, XLSX and ESC/POS tickets.**

[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?style=flat-square&logo=dotnet)](https://dotnet.microsoft.com/)
[![NuGet](https://img.shields.io/nuget/v/NetReporter?style=flat-square&logo=nuget&label=NuGet)](https://www.nuget.org/packages/NetReporter)
[![Tests](https://img.shields.io/badge/tests-935%20passing-22c55e?style=flat-square&logo=xunit)](#-tests)
[![License](https://img.shields.io/badge/license-MIT-22c55e?style=flat-square)](#-licenses)
[![Status](https://img.shields.io/badge/status-production-22c55e?style=flat-square)](#-completed)

🎨 Visual designer · 🖥️ Web viewer · 📄 PDF · 🌐 HTML · 🖼️ SVG · 📊 XLSX · 🧾 ESC/POS · 📦 YAML templates · 📈 Charts · 🧮 Expressions

</div>

---

## 🎬 Screenshots

| 🎨 Designer — edit YAML, see the page | 🖥️ Viewer — reports inside your app |
|---|---|
| [![NetReporter Designer: YAML editor, toolbox, live SVG preview and the properties drawer of a grouped table](docs/images/designer.jpg)](docs/images/designer.jpg) | [![NetReporter Viewer: the pastel variant of the complete invoice, with thumbnails, zoom, print and download](docs/images/viewer.jpg)](docs/images/viewer.jpg) |
| **🧾 80 mm roll ticket in the Designer** | **🖨️ Thermal printer settings in the Viewer** |
| [![Designer with the ticket-complete sample: continuous 80 mm page with logo, client box, QR and Code 128](docs/images/designer-ticket.jpg)](docs/images/designer-ticket.jpg) | [![Viewer printer settings dialog: IP, port, paper, cut, copies, black-and-white conversion, cash drawer](docs/images/viewer-escpos.jpg)](docs/images/viewer-escpos.jpg) |

> **Designer** (`tools/NetReporter.Designer`): YAML/data editors on the left, a toolbox you drag or draw from, and a live SVG preview with the same geometry as the PDF. Rulers, grid, smart guides, multi-selection, copy/paste, undo/redo, zoom 25–400 % and export to PDF / HTML / XLSX / ESC/POS — all without rebuilding.
> **Viewer** (`NetReporter.Viewer`): one line of ASP.NET Core (`app.MapNetReporterViewer(…)`) gives your users a paginated viewer with thumbnails, zoom, print, downloads and a "print ticket" button for thermal printers.

---

## 📚 Table of contents

1. [What's new in 1.13](#-whats-new-in-113)
1. [What's new in 1.11](#-whats-new-in-111)
1. [What's new in 1.10](#-whats-new-in-110)
1. [What's new in 1.9](#-whats-new-in-19)
1. [What's new in 1.8](#-whats-new-in-18)
2. [What's new in 1.7](#-whats-new-in-17)
3. [What's new in 1.6](#-whats-new-in-16)
4. [What's new in 1.5](#-whats-new-in-15)
5. [What's new in 1.4](#-whats-new-in-14)
6. [What's new in 1.3](#-whats-new-in-13)
7. [What's new in 1.2](#-whats-new-in-12)
8. [What's new in 1.1](#-whats-new-in-11)
9. [Philosophy and architecture](#-philosophy-and-architecture)
10. [Features](#-features)
11. [Visual pipeline](#-visual-pipeline)
12. [Tech stack](#️-tech-stack)
13. [Repository layout](#-repository-layout)
14. [Quick start](#-quick-start)
14. [Native AOT and trimming](#-native-aot-and-trimming)
15. [Visual designer](#-visual-designer)
16. [Report viewer](#️-report-viewer-netreporterviewer)
17. [ESC/POS thermal printers](#-escpos-thermal-printers-netreporterescpos)
18. [YAML template syntax](#-yaml-template-syntax)
19. [Expressions (DSL)](#-expressions-dsl)
20. [Charts](#-charts)
21. [Available renderers](#-available-renderers)
22. [Page sizes](#-page-sizes)
23. [Tests](#-tests)
24. [Known limitations](#️-known-limitations)
25. [Completed](#-completed)
26. [Roadmap](#️-roadmap)
27. [Licenses](#-licenses)

---

## 🆕 What's new in 1.13

**Reproducible PDFs: you choose the document's date, and it is written in UTC.**

| Change | Detail |
|---|---|
| `PdfRendererOptions.CreationDate` | The instant written as the PDF's creation and modification date. With the document's own date (an invoice's issue date) the same document always gives the same bytes: store a hash, cache, compare |
| `PdfRendererOptions.TimeProvider` | The clock for "now" when there is no `CreationDate` (`TimeProvider.System` by default); a fixed one in tests |

### ⚠️ Behavior changes in 1.13

1. **PDF dates are written in UTC (`+00'00'`).** SkiaSharp wrote the local time with an offset of its own, miscomputed: local hour minus UTC hour, with no wrap at midnight and no minutes. Tokyo at midnight came out as `-15'00'`; a time could land on another day. The instant is now right and the bytes no longer depend on the server's time zone. Only the offset is rewritten, at the same length, so the PDF's cross-reference table stays valid.

The bytes of a document still depend on the platform: Skia reads the same font differently on macOS (CoreText) and Linux (FreeType), and a character the font lacks is taken from a system font. To compare PDFs across machines, compare the `RenderList` (texts and positions), not the bytes.

### ⚠️ Behavior changes in 1.13.1

1. **The PDF draws the texts of a table together.** Consecutive texts with the same font, size and color are written as one text object instead of one per cell. Skia takes a process-wide lock on every text it draws, so large listings held back every other document being generated. A sales book of 19,000 rows (Linux container, 8 CPUs) goes from 3.4 to 9 reports per second with 8 at once, and from 0.9 to 1.3 on its own; a 45-page one takes 225 KB instead of 361. The order of the texts in the file does not change.
2. **The PDF clips a text only when it leaves its box**, the rule the SVG already followed. The edge of a glyph that sticks out a fraction of a point past its advance (an italic, the "A" at the start of a cell) is no longer cut. Every other text looks the same.

`YamlDotNet` goes to 18.1.2, which fixes [GHSA-r5w3-c3gf-w53h](https://github.com/advisories/GHSA-r5w3-c3gf-w53h) (a crafted YAML document could crash the process), and `Svg.Skia` to 6.0.0.

### ⚠️ Behavior changes in 1.13.2

1. **The PDF paints the adjacent cell backgrounds of a row as one rectangle** when they share color and height, instead of one per column. The thin seams some viewers can show between the cells of a striped or total row can no longer appear; everything else looks the same, and the order of the texts in the file does not change. A sales book of 38,825 rows and 13 columns goes from 7.0 to 6.0 MB and its PDF is written about 13% faster. SVG and HTML are unchanged, and `fullRowBackground` works as before.

---

## 🆕 What's new in 1.11

**Native AOT and trimming** (every package). Apps published with `PublishAot` or `PublishTrimmed` can use NetReporter, YAML templates and the viewer included. See [Native AOT and trimming](#-native-aot-and-trimming).

| Change | Detail |
|---|---|
| YAML without reflection (`NetReporter.Templates`) | Templates are read and rewritten through a YamlDotNet static context generated at build time (`ReportYamlContext`) instead of reflection. Same YAML in, same YAML out: the rewriter's output is byte-for-byte equal on every sample template and edge case |
| Viewer JSON without reflection (`NetReporter.Viewer`) | The printer settings the browser sends are read with System.Text.Json source generation. Same rules as before: case-insensitive names, and a body that can't be read means "no browser printer" |
| `IsAotCompatible` on every package | The trim and AOT analyzers run on every build of the libraries, and each assembly is marked trimmable |
| New public type `NetReporter.Templates.Schema.ReportYamlContext` | Infrastructure for the generated serializer, hidden from IntelliSense; you don't need to use it |

AOT itself changes no output: it is the same with or without AOT.

### ⚠️ Behavior changes in 1.11

1. **PDF: fonts that carry small-size bitmaps next to their outlines are now subset.** Some Microsoft fonts include monochrome bitmaps for small sizes (`EBDT`/`EBLC` tables) besides the normal outlines: Calibri, Cambria, Courier New (Regular), Lucida Console, MS Gothic, SimSun, and on macOS PT Sans. The subsetter treated them like bitmap-only fonts and embedded them whole: on Windows, Calibri added about 1.6 MB to every PDF that used it, and Courier New about 800 KB. They are now subset and the bitmaps dropped, as Apple's equivalent tables (`bdat`/`bloc`) already were; PDF viewers draw the outlines. The text looks the same (same advances and outlines; the pages rasterize identically), and the files are much smaller: a page in Courier New Regular and Bold went from 426 KB to 48 KB. A font that only has bitmaps (no outlines for the text used) is still embedded whole.

### ⚠️ Behavior changes in 1.11.1

1. **A missing font no longer falls back to a typeface of another kind.** When the host lacked the requested family, its metric equivalent and the generic name, the system's default font was used whatever it was. Two cases went wrong:
   - **Linux with `SkiaSharp.NativeAssets.Linux.NoDependencies` and fonts in `/usr/share/fonts`** (for example `fonts-liberation`), without `LiberationFonts.Register()`: that native reads the directory without fontconfig, so nothing maps Arial or `sans-serif` to Liberation Sans, and its default font is Liberation Mono. **Every Helvetica, Arial or sans-serif text came out monospaced**, wider, with different line breaks and no error. They now resolve to Liberation Sans, Courier to Liberation Mono and Times to Liberation Serif: the same fonts, and the same PDFs, as a host with fontconfig.
   - **macOS and Windows: a monospace or serif family that isn't installed** (`Consolas` or `Fira Mono` on a Mac, `monospace`, `serif`) came out in the default sans font (Helvetica on macOS, Segoe UI on Windows). It now gets Courier New or Times New Roman.

   The resolution now also tries Liberation Sans/Mono/Serif as metric equivalents of Arial/Courier New/Times New Roman, and accepts the default font early only when it is of the requested kind. A sans-serif family that isn't installed still gets the default font, and installed families and hosts with fontconfig resolve as before (every sample template renders byte-for-byte the same on macOS and on Linux with fontconfig).

## 🆕 What's new in 1.10

**Table cells and group headers that wrap** (`NetReporter.Core`, `NetReporter.Templates`).

```yaml
- type: table
  rows: "$.lines"
  groupBy: "$.description"
  groupHeader: { height: 11, content: "{{ #group }}", wordWrap: true }   # a long product name takes two lines
  columns:
    - { header: "Description", binding: "$.description", width: 120, wordWrap: true }
    - { header: "Amount",      binding: "$.amount",      width: 60,  align: right }
```

| Change | Detail |
|---|---|
| `wordWrap` on a column (`TableColumn<TRow>.WordWrap`) | The cell's text breaks by word (by character for a word wider than the cell) instead of being clipped, and **the row grows** to its tallest wrapped cell: padding + lines × line height, never below `rowHeight`. Backgrounds, row rules and separators take the grown height, the other cells keep their place at the top of the row, and a grown row that doesn't fit moves whole to the next page |
| `wordWrap` on a group header (`GroupHeader.WordWrap`) | Same for the header: it grows instead of clipping, and keep-with-next counts its grown height |
| Off by default | A cell or header that fits on one line is laid out **exactly** as without the flag (same commands), so turning it on only changes what used to be clipped. XLSX is semantic and ignores it: the cell has the whole text anyway. A template with `wordWrap` read by an older version still loads (unknown keys are ignored) and clips as before |

No behavior changes: without `wordWrap` nothing moves.

## 🆕 What's new in 1.9

**SVG images, and images that never abort a document** (`NetReporter.Images.Svg` — new opt-in package; `NetReporter.Svg`, `NetReporter.Xlsx`, `NetReporter.Viewer`).

```csharp
SvgImages.Register();                                    // package NetReporter.Images.Svg — once, at startup

byte[] xlsx = new XlsxRenderer().Render(report, new XlsxRenderOptions
{
    ImageConverter = SkiaImages.Converter                // SVG / ICO → PNG for the workbook
});
```

| Change | Detail |
|---|---|
| 📦 **`NetReporter.Images.Svg`** (new package, opt-in) | An `image` element whose source is an SVG (a company logo, typically) is drawn in **PDF, per-page SVG (viewer and Designer), ESC/POS and XLSX**; HTML already showed it. The SVG is turned into a raster **once per document** — 300 dpi of the element's box, long side capped at 2048 px — and every output uses that raster: it is not kept as vectors in the PDF. Read with [Svg.Skia](https://github.com/wieslawsoltes/Svg.Skia); `<text>` uses the fonts of `SkiaFonts` (registered ones included), so it also works on hosts without system fonts. Not part of the `NetReporter` meta-package; without `SvgImages.Register()` an SVG image is skipped, as before. `Register()` also turns off, **for the whole process**, the reader's own loading of external files (`Svg.SvgDocument.ResolveExternalImages` / `ResolveExternalElements` / `ResolveExternalXmlEntites` = `None`): an application that uses Svg.Skia or SVG.NET for something else is affected |
| 🛡️ **The SVG is untrusted input** | Before the reader sees it, the document is checked and **rejected — the image is skipped, the document still renders —** when it references anything outside the file (`http`, `file`, a relative path, `@import`, `@font-face`, another SVG), carries script, event handlers, animation or `foreignObject`, uses DTD entities, or is out of proportion: over 2 MB, over 32 768 px, over 50 000 elements once `<use>`, patterns, masks, markers and filters are expanded, reference chains or filters long enough to threaten the stack, or CSS beyond plain selectors (see [Known limitations](#️-known-limitations)). `SvgImages.Check(bytes)` returns the reason (`SvgImageIssue`), so an application can validate the file **when it is uploaded** instead of finding the logo missing in the report |
| `SkiaImages`, `ISkiaImageDecoder` (`NetReporter.Svg`) | The extension point behind it: Skia's codecs first, registered decoders only for what Skia cannot read. `SkiaImages.Converter` is the `IImageConverter` (to PNG) for the XLSX |
| `XlsxRenderOptions.ImageConverter` | Converts to PNG the images ClosedXML cannot read (SVG, ICO). The viewer, the desktop viewer and the Designer set it themselves; **code that calls `XlsxRenderer` directly has to pass it** (`NetReporter.Xlsx` has no Skia dependency) |
| Designer | The image picker accepts `.svg`, and says why when the SVG is rejected |

### ⚠️ Behavior changes in 1.9

1. **XLSX: an image the workbook cannot hold no longer aborts the export.** ClosedXML throws on formats it does not know (SVG, ICO: *Unable to determine the format of the image*) and the whole workbook was lost. The image now goes through `ImageConverter` when there is one and is skipped otherwise; everything else is exported.
2. **XLSX honours `fit`.** Pictures used to be stretched to the element's bounds. With `fit: contain` (the default) they now keep their proportions inside the bounds, anchored at the cell; `fit: fill` stretches as before.
3. **Viewer: the image endpoint only serves rasters.** An image nobody can decode is no longer referenced by the page nor served (404), and the pages and the image endpoint never carry an SVG as SVG — a file served from the application's origin and opened directly could run script. With `NetReporter.Images.Svg` registered the endpoint serves the PNG raster of the SVG. The **HTML export** is unchanged: it embeds the original bytes, unchecked, as a `data:` URI inside `<img>`, where browsers run no script and load nothing external.
4. **A `.svg` or `.ico` file path gets its own MIME type** (`image/svg+xml`, `image/x-icon`) instead of `image/png`. The HTML renderer writes that type in the `data:` URI, so an SVG loaded from a file now shows in HTML too.

## 🆕 What's new in 1.8

**CSV export** (`NetReporter.Core`, `NetReporter.Viewer`; additive).

| Change | Detail |
|---|---|
| `CsvRenderer` (`NetReporter.Core.Export`) | Data export of a report: its **first table** (in band order, hidden bands skipped) as CSV — headers, one line per row with raw invariant values (`1234.5`, `2026-11-03 08:30:00`), grouped tables flattened, the `Summary` as the last line. UTF-8 with BOM, RFC 4180 quoting and protection against formula injection (`=`, `@`, `+`/`-` not followed by a digit get a leading `'`). `CsvRenderOptions`: `Delimiter`, `ByteOrderMark`, `IncludeSummary`, `EscapeFormulas`, `Culture`, `NewLine` |
| `ViewerFormats.Csv` | The viewer's download menu offers **CSV** (`…/export/csv`, `text/csv`) when the report has a table. `ViewerFormats.All` now includes it: hosts that set `options.Formats` explicitly are unchanged; hosts that rely on the default gain the item. `options.CsvOptions` tunes it, and `OnExport` receives `"csv"` like any other format |

**1.8.1:** the download menu showed nothing when the toolbar was at the right edge: the toolbar scrolls horizontally on narrow screens (`overflow-x: auto`), which clipped the menu hanging below it. The menu now lives outside the toolbar and opens right-aligned under the download button.

**1.8.2:** in the viewer, clipped text (an overflowing cell or header) disappeared from page 2 onwards: every page numbered its `clipPath` ids from `c1`, and since all pages live in the same document, `url(#c1)` resolved to page 1's clip. The ids now carry the page number (`p2c1`).

## 🆕 What's new in 1.7

**Viewer hooks for multi-tenant applications** (`NetReporter.Viewer`, additive: existing code behaves the same).

| Change | Detail |
|---|---|
| Route parameters in the prefix | `app.MapNetReporterViewer("/c/{tenant}/viewer", …)`: every URL the viewer hands out (page, script, open, pages, images, exports) carries this request's values, and a document opened under one tenant is not served under another |
| `options.DocumentOwner` | Key of the user a document belongs to (default `User.Identity.Name`). Use a stable id when display names can repeat |
| `ReportRequest.Formats` | The resolver narrows the download formats of one report; the menu and the export endpoint both honour it (never more than `options.Formats`) |
| `ReportRequest.State` + `options.OnExport` | The resolver attaches any object at open; `OnExport` receives it with the format, size and whether it was a download or the PDF used to print. For audit records: if the hook throws, nothing is sent (500). Not called for `POST …/print` (ESC/POS) |
| `options.LanguageResolver`, `options.HeadHtmlResolver` | Per-request language (the user's preference) and extra `<head>` markup (a theme stylesheet) for the full-page viewer |

### ⚠️ Behavior changes in 1.6.3

1. **QR codes with text beyond ASCII are encoded as UTF-8, with an ECI marker.** Before, ZXing wrote them in ISO-8859-1 without saying so: a reader that guesses the encoding (many phones do) showed `Ferreter�a` for `Ferretería`, and characters Latin-1 lacks (`€`, `日本`) could not be encoded at all. The QR of such a text now has different modules (and may be one version larger). A text that is only ASCII gets no marker: its QR is the same as before, module for module.

## 🆕 What's new in 1.6

**Table orphan control.** A table that pages by row no longer starts with only its header — and, inside a detail band, the section title above it — at the bottom of a page with every row on the next one.

| Change | Detail |
|---|---|
| 📄 **`minRowsBeforeBreak`** (table, default `2`) | The header plus that many rows (and the first group headers) must fit where the table starts; otherwise the table starts on the next page. In a detail band, the elements above the first table (its title) move with it |
| 🧾 **Short tables stay whole** | A table with `minRowsBeforeBreak` rows or fewer is kept together with its `summary`, so a two-line table never leaves its total on the next page |
| 🖱️ **Designer** | **Minimum rows before a break** field in the table drawer (see [Visual designer](#-visual-designer)) |
| 🧪 **Sample** | `orphan-control.yaml` (sectioned aging report), also rendered with the check off as `orphan-control-off.pdf` for comparison |

The check runs once per detail band and table, never per row: layout time and allocations are unchanged (50 000-row table and 2 000-section benchmarks within noise). See [YAML template syntax](#-yaml-template-syntax).

### ⚠️ Behavior changes in 1.6

1. **Tables now apply orphan control by default** (`minRowsBeforeBreak: 2`; first shipped in 1.5.3). A section whose title and table header used to sit alone at the bottom of a page now starts on the next page, and a table with two rows or fewer moves whole with its `summary`, so page breaks — and sometimes the page count — can change. Tables that start at the top of a page, side-by-side tables (`suppressAdvance`) and continuous roll pages are unaffected. Set `minRowsBeforeBreak: 0` (or `MinRowsBeforeBreak = 0` in C#) to keep the previous pagination.
2. `ITableLayoutHints` gained `MinRowsBeforeBreak` and `StartHeight`. `TableElement<TRow>` implements them; a custom implementation of that interface must add them.
3. **Since 1.6.1, crowded vertical charts (`bar`, `line`, `area`) drop their category labels a little lower.** When a category label is wider than its slot (many categories, e.g. 90 daily dates), the first one reaches left of the value axis, under the bottom tick label ("0"), and the two overlapped by about a point — more with fonts whose line height is taller, such as Helvetica on macOS. In that case the category row now starts half a line below the axis instead of 3 pt, and the plot is about 3 pt shorter. Charts whose first category label stays clear of the tick column render exactly as in 1.6.0.

---

## 🆕 What's new in 1.5

**Charts with a modern look.** Three opt-in chart options — off by default, so existing templates render exactly as before:

| Change | Detail |
|---|---|
| 🟦 **Rounded bars** (`barRadius`) | `bar` / `horizontalBar` round the free end of each bar (only the outer segment when stacked), capped at half the bar's thickness |
| 🔲 **Rounded chart card** (`cornerRadius`) | The chart's `fill` / `borderLine` get rounded corners, to match rounded KPI cards |
| 🎨 **Soft colors** (`colorScheme: soft`) | Soft, mid-tone palette (light but not washed out) for series without an explicit color, with dark labels inside slices and stacked bars |
| 🖱️ **Designer** | New **Appearance** block in the chart drawer: vivid/soft colors, bar radius, background color (removable) and radius. New series no longer pin the palette color in the YAML, so switching schemes recolors them |

They are ordinary draw commands with a radius, so rendering cost is unchanged and PDF, SVG, HTML and ESC/POS look the same. The `sales-dashboard` sample uses all three. See [Charts](#-charts).

### ⚠️ Behavior changes in 1.5

1. **Since 1.5.1 `colorScheme: soft` uses livelier colors.** The 1.5.0 pastels looked washed out in print; `ChartElement.SoftPalette` is now a set of soft mid-tones (`#5B9BEA`, `#F5A25D`, `#4CC495`, `#F07B7B`, `#9B87E8`, `#4FBFD6`, `#EC7FB5`, `#A6CF5A`), each with ≥ 4.5:1 contrast against the dark inside labels. Charts that use `colorScheme: soft` without an explicit `palette:` / series `color:` change color; pin the old values in `palette:` to keep them. Charts on the default scheme are unaffected.

---

## 🆕 What's new in 1.4

**A report viewer for your application, and an SVG writer that scales.**

| Change | Detail |
|---|---|
| 🖥️ **`NetReporter.Viewer`** (new package, opt-in) | `app.MapNetReporterViewer("/reports", …)` serves a paginated, zoomable viewer for end users of an ASP.NET Core app: page navigation, thumbnails, print, PDF/XLSX/HTML download. Pages are SVG written on demand and inlined by the `<netreporter-viewer>` web component (no CDN), so text is selectable and searchable; images are referenced by URL, so a logo on every page is downloaded once. See [Report viewer](#️-report-viewer-netreporterviewer) |
| ⚡ **SVG written directly** | `SvgRenderer` no longer draws through Skia's SVG canvas, which rebuilt the whole glyph→Unicode table of the font for every text (cost proportional to the font's glyph count, under a global lock) and re-encoded every image as PNG on every page. An 18-page, 600-row document went from 96 ms to 9.7 ms on Linux (358 → 10 ms on macOS), and 8 threads now render 1 060 docs/s instead of 12.6. Same geometry as the PDF (`PageGeometry` is shared with the PDF painter, a test checks every glyph position against Skia's canvas) |
| 🧾 **Roll paper + ESC/POS** (new package `NetReporter.EscPos`, opt-in) | `PageSetup.Roll80` / `Roll58` / `Roll(width)` (`page.size: roll80`) are continuous pages: no page breaks, the layout returns one page whose height is the content's. `EscPosRenderer` rasterizes it with the PDF's painter and emits `GS v 0` blocks with feed, cut and cash-drawer commands (2.2 ms per ticket); `EscPosTcpPrinter` sends them over TCP 9100 and reads the printer status (`DLE EOT`). The Designer exports `.escpos`; the Viewer offers the download and a "print ticket" button that checks the printer first. Every setting is a runtime option. See [ESC/POS thermal printers](#-escpos-thermal-printers-netreporterescpos) |
| 🎨 **Designer** | Insert elements by dragging a tool anywhere on the page (margins and gaps land in the nearest band) or by clicking the tool and clicking/drawing on the page; the properties drawer is a column beside the page instead of covering it; resizable/collapsible editor, CodeMirror editors with error lines and element ↔ YAML linking, page navigator, clean view, zoom around the cursor, rulers, grid, smart guides and an ES/EN switch. See [Visual designer](#-visual-designer) |

### ⚠️ Behavior changes in 1.4

1. **The SVG markup changed** (the drawing didn't). Pages start with `<svg xmlns=… width height viewBox>` (no XML declaration), text is `<text xml:space="preserve" x="x₁ x₂ …" y="baseline">` with one x per character, `font-family` lists the requested family, the family that was actually used and the generic (`"Helvetica, 'Liberation Sans', sans-serif"`) so the browser picks the best it has, images embed their **original** bytes (no PNG re-encoding), a `clipPath` is only emitted when a text leaves its box, and numbers carry three decimals. Anything that parsed the old Skia output (`cl_N` clip ids, `<?xml`, comma-separated positions) needs updating; the Designer preview and the viewer already do.
2. A stroke of thickness 0 is drawn 0.5 pt wide in SVG (Skia drew a one-pixel hairline).
3. **Since 1.4.3 the packages depend on each other with an exact version** (`NetReporter.Pdf` 1.4.3 requires `NetReporter.Core` `[1.4.3]`, previously `>= 1.4.3`). Referencing two `NetReporter.*` packages with different versions is now a restore error (NU1107/NU1608) instead of a silent mix; update all of them together.

---

## 🆕 What's new in 1.3

**Servers without system fonts.** With the `SkiaSharp.NativeAssets.Linux.NoDependencies` native (no fontconfig), or a
container with no fonts installed, Skia sees no fonts at all: up to 1.2 the PDF came out **without any text and without
an error**, and every text took a slow per-character path that serialized concurrent renders. Applications can now load
fonts themselves:

```csharp
// At startup, before the first render
LiberationFonts.Register();                              // package NetReporter.Fonts.Liberation
// and/or your own fonts
SkiaFonts.RegisterFontDirectory("/opt/myapp/fonts");     // every .ttf/.otf/.ttc in it
SkiaFonts.RegisterFont("/opt/myapp/fonts/Brand-Bold.ttf");
SkiaFonts.RegisterFont(stream, family: "Brand");         // optional alias used in fontFamily
```

| Change | Detail |
|---|---|
| 🔤 **`SkiaFonts.RegisterFont` / `RegisterFontDirectory`** | Load fonts from a file, stream, `byte[]` or directory without going through the system font manager. A registered family wins over a system font with the same name, and registered fonts also cover the generic fallbacks (`sans-serif` / `serif` / `monospace`) and the per-character fallback before the system ones. Register at startup: a document being rendered while a font is registered may measure with one font and draw with another |
| 📦 **`NetReporter.Fonts.Liberation`** (new package, opt-in) | Liberation Sans, Serif and Mono 2.1.5 in all four styles, embedded in the assembly (SIL OFL 1.1, ~4.4 MB). Metric-compatible with Arial/Helvetica, Times New Roman and Courier New, so line breaks match Windows/macOS. `LiberationFonts.Register()` is idempotent. Not part of the `NetReporter` meta-package |
| ⛔ **Cancellation** | `LayoutEngine.Layout(report, cancellationToken)`, `PdfRenderer.Render(list, cancellationToken)`, `SvgRenderer.Render(list, cancellationToken)` and `HtmlRenderer.Render(list, options, cancellationToken)` throw `OperationCanceledException` once the token is cancelled (checked per detail band, per table row and per page). Pass `HttpContext.RequestAborted` so a client that gives up frees its slot. The existing overloads are unchanged |

### ⚠️ Behavior changes in 1.3

1. **No usable font → `InvalidOperationException`** from `SkiaFonts.Resolve` (and so from `SkiaTextMeasurer`, `SvgRenderer` and `PdfRenderer`), instead of a PDF without text. It only happens when neither registered fonts nor the system provide a font with glyphs; the message says how to fix it.
2. **Linux with fontconfig but only `fonts-liberation` installed** (no DejaVu): fontconfig resolves neither the generic families nor a default font there, so any `fontFamily` other than Helvetica/Arial/Courier/Times (and their Liberation names) used to get an empty font, which meant **no text**. Resolution now falls back to an installed family of the same kind (`sans-serif` / `serif` / `monospace`), then to any installed family. Hosts where text already rendered are unaffected.
3. With fonts registered, a family the host doesn't have resolves to a registered font of the same generic kind before the system's generic fallback (e.g. "Helvetica" on a fontconfig host with DejaVu goes to Liberation Sans instead of DejaVu Sans once `LiberationFonts.Register()` was called). Nothing changes if you don't register fonts.

---

## 🆕 What's new in 1.2

**The PDF renderer no longer depends on QuestPDF: rendering PDFs needs no third-party license.** `PdfRenderer` writes the
document with SkiaSharp's own PDF backend (`SKDocument`) and draws each page with `SkiaPagePainter`, the same painter as
the SVG renderer. The public API is unchanged: `new PdfRenderer().Render(layout)`.

| Change | Detail |
|---|---|
| 📉 **Subset fonts** | Each font is embedded with only the glyphs the document uses. The SkiaSharp NuGet natives can't subset (they embed ~200 KB per font variant), so NetReporter ships its own TrueType subsetter. A typical invoice weighs 35–70 KB |
| 🔤 **Fallback fonts** | A character missing from the requested font (e.g. `▸` in Helvetica) is measured and drawn with a system font that has it, instead of disappearing |
| 🐧 **Linux fonts** | Font resolution keeps bold/italic for families the host doesn't have, and text is measured with linear (unhinted) metrics |
| ⚡ **Parallel rendering** (1.2.4) | Rendering several documents at once used to be *slower* than one at a time: measuring and placing every text took Skia's global strike-cache lock. Glyph advances now come from a process-wide table (`GlyphAdvances`), text is drawn as positioned glyph runs, and fonts, decoded images and paints are cached per document (`SkiaPaintCache`). Output is identical byte for byte. In a Linux container with 14 vCPUs, 4 concurrent renders went from 105 to 293 documents/s and 8 from 64 to 348 (on a 10-core Mac: 66 → 235 and 56 → 179); a single render is 25–50% faster too |

### ⚠️ Behavior changes in 1.2

PDF output changes. Review these before upgrading a production deployment:

1. **Remove `QuestPDF.Settings.License = …` from your code.** `NetReporter.Pdf` no longer references QuestPDF, so that line stops compiling unless your project references QuestPDF itself.
2. **PDF text uses the font the layout measured.** Up to 1.1, QuestPDF re-parsed the page SVG and drew the text with its bundled Lato, positioned with the measured font's metrics: uneven letter spacing ("Dis tribuidora") and semibold instead of bold. PDFs now show the real `fontFamily` (Helvetica, Arial…), so glyph shapes and weights change.
3. **Characters missing from a font fall back to a system font** in the PDF, the SVG and `SkiaTextMeasurer`. They used to disappear from the PDF; now they take space, so text containing them may wrap differently.
4. **Linux: fonts keep the requested weight and are measured with linear metrics.** A family the host doesn't have (Helvetica, Courier and Times usually don't exist on Linux) used to resolve to the default font *in regular*, with advances rounded to whole points (~5% wider at 7 pt). Resolution now tries: the exact family → its metric equivalent (Helvetica → Arial, Courier → Courier New, Times → Times New Roman) → generic `sans-serif` / `serif` / `monospace` → the default family, always with the requested weight/slant. **Install `fonts-liberation` on Linux hosts**: it is metric-compatible with Arial/Helvetica, Courier New and Times New Roman and gives the same line breaks as macOS/Windows. With only DejaVu (the fontconfig default) text is wider and may wrap or clip differently.
5. PDF metadata: `Producer` and `Creator` are `NetReporter`.
6. **(1.2.4) An image that appears on several pages is embedded in the PDF once**, not once per page. Skia deduplicates images by `SKImage` instance, and the painter used to decode the bytes again on every page. What you see is identical; the file shrinks dramatically when a page header carries a logo (a 323-page listing with a 465 KB PNG header went from 264 MB to 1.7 MB).

---

## 🆕 What's new in 1.1

Version **1.1.0** ships the whole 1.0 roadmap:

| Feature | Where |
|---|---|
| 🧮 **Expression DSL** — `{{ $.qty * $.price : N2 }}`, `if()`, `sum($.lines[*].total)`, ternaries, 40+ functions | [Expressions](#-expressions-dsl) |
| 🗂️ **Multi-level grouping** — `groups:` with its own header/footer per level, `summary:` grand-total row, `min`/`max` aggregates | [Grouped tables](#grouped-tables-multi-level) |
| 🔒 **KeepTogether on DetailBand** — a detail block moves whole to the next page instead of splitting | [Band properties](#band-properties) |
| 📈 **Charts** — `bar`, `horizontalBar`, `line`, `area`, `pie`, `donut`, fully vector in PDF/SVG/HTML | [Charts](#-charts) |
| 🖱️ **Designer multi-selection + copy/paste** — Shift+click, marquee, Ctrl+A, group drag/nudge, align, Ctrl+C/X/V/D | [Visual designer](#-visual-designer) |
| 🖼️ **Designer pickers** for images (upload → embedded), barcodes and charts, plus binding suggestions from `data.json` | [Visual designer](#-visual-designer) |
| 👁️ **`visible:` conditions** on elements and bands, **dynamic `style:`** per element | [Expressions](#-expressions-dsl) |

Four new sample templates show each feature: `sales-dashboard`, `nested-groups`, `account-statement` and `contracts-keep-together`.

![Sales dashboard sample — KPIs computed with expressions and five chart types](docs/images/sales-dashboard.png)

### ⚠️ Behavior changes in 1.1

Existing templates keep working, but a few fixes change output. Review these before upgrading a production template:

1. **Text `wordWrap:` / `autoHeight:` on elements are now honored.** 1.0 silently ignored them in YAML (text always wrapped and never grew), so a text element with `autoHeight: true` may now take more lines.
2. **A table's `bounds.y` is an offset** from the current flow position (the band top, or the previous table). 1.0 ignored it — and dragging a table vertically in the Designer changed the YAML without moving the preview. Templates with `y: 0` are unaffected.
3. **Page headers are laid out after pagination**, like page footers, so `{{ pageNumber }}` / `{{ totalPages }}` resolve in page headers too; `{{ pageNumber }}` in the body now reports the real page (1.0 printed `0`).
4. **Detail bands without tables never split**: if they don't fit, they move to the next page (1.0 drew them over the page footer).
5. **Group headers are never orphaned** at the bottom of a page: a header moves together with its first row.
6. **`{{ $.path:format }}` uses the report `culture:`** (1.0 used the machine's culture).
7. **Accents on capital letters (Á, Í, Ó, Ñ…) are no longer clipped** by the SVG/PDF text clip — 1.0 printed "MARÍA" as "MARIA".
8. **`title:` resolves template strings** (`"Sales {{ $.year }}"`), like `fileName:`.
9. **Designer:** resizing an element or editing X/Y in the properties drawer now writes band-relative bounds; 1.0 wrote page coordinates, so the element jumped by the page margin.
10. Template-string errors throw `DslSyntaxException`, which derives from `FormatException` (existing `catch (FormatException)` blocks keep working) and reports the error position.

---

## 💡 Philosophy and architecture

NetReporter splits the report into four layers with clear interfaces. **The template is unaware of the output format**: it is described once and rendered N times.

```
┌────────────────────────────────────┐
│  📝 Template (YAML / C# API)       │  Declarative definition
└────────────────────────────────────┘
                ▼
┌────────────────────────────────────┐
│  🧠 IR (ReportDefinition)          │  In-memory model
└────────────────────────────────────┘
                ▼
┌────────────────────────────────────┐
│  📐 LayoutEngine                   │  Measure + arrange + pagination
└────────────────────────────────────┘
                ▼
┌────────────────────────────────────┐
│  📋 RenderList                     │  Absolute drawing commands
│  · DrawTextCommand                 │  (single IR for all outputs)
│  · DrawLineCommand                 │
│  · DrawRectangleCommand            │
│  · DrawImageCommand                │
│  · DrawPathCommand  (charts)       │
└────────────────────────────────────┘
                ▼
   ┌───────────┬───────────┬──────────┐
   ▼           ▼           ▼           ▼
 ┌─────┐   ┌──────┐   ┌──────┐   ┌─────────┐
 │ 📄  │   │  🌐  │   │  🖼️  │   │  📊     │
 │ PDF │   │ HTML │   │ SVG  │   │ XLSX *  │
 └─────┘   └──────┘   └──────┘   └─────────┘

 * XLSX is semantic: it consumes ReportDefinition directly (text → cells,
   tables → real Excel ranges with filters/sort), bypassing the RenderList.
```

**Non-negotiable principles:**

| Principle | Implementation |
|---|---|
| 🚫 **No reflection** in hot paths | Data binding with typed `Func<TRow,TValue>`; expressions with `Func<IEvaluationContext,T>`; tables dispatch their row type through a visitor (`ITableVisitor<T>`) |
| 🎨 **No CSS / Tailwind for reports** | Native styling via `StyleSheet` + `StyleRef` (zero-alloc struct) and inheritance through `BasedOn` |
| 🧪 **One geometry for SVG and PDF** | `SkiaPagePainter` draws the PDF on `SKDocument` (Skia's PDF backend); `SvgPageWriter` writes the SVG directly from the same `PageGeometry` and font tables, glyph by glyph. No third-party PDF library |
| 🔄 **Single IR, multiple outputs** | The `RenderList` is computed once; N renderers consume it |
| 📦 **Editable templates without recompiling** | YAML + JSON wired with JSON Path — and, since 1.1, logic too (expression DSL compiled once to delegates) |

---

## ✨ Features

### Engine
- ⚡ **IR pipeline** — one template, multiple outputs
- 📐 **Layout engine** with pagination, table-header repetition, bands (Report/Page Header/Footer + Detail)
- 📝 **Real word wrap** + auto-height — text breaks naturally, bands grow to fit content
- 🔒 **KeepTogether** — atomic blocks don't split across pages, **including Detail bands with tables** (measured with a dry-run layout)
- 📄 **Orphan control** — a table never starts with a lone header (and section title) at the bottom of a page: `minRowsBeforeBreak` rows must fit under it, short tables stay whole with their total
- 🗂️ **Grouped tables, multi-level** — `groups:` (region → category → …), header/footer per level, `summary:` grand total, `sum`/`count`/`avg`/`min`/`max`
- 📈 **Charts** — bar, horizontal bar, line, area, pie and donut, drawn as vector primitives
- 🧮 **Expression DSL** — arithmetic, comparisons, ternaries, `if()`, text/number/date/aggregate functions; compiled once, evaluated as delegate chains
- 👁️ **Conditional visibility** (`visible:`) on elements and bands, **dynamic styles** (`style: "{{ … }}"`)
- 🖼️ **Embedded images** (PNG/JPEG/GIF/WebP/ICO; SVG with the opt-in `NetReporter.Images.Svg`) — file path, data URI or templated source; a missing or unreadable image is skipped instead of failing the report
- ▦ **Vector barcodes & QR codes** — QR / Code 128 / Code 39 / EAN-13 (via ZXing, opt-in)
- 🎨 **Inheritable StyleSheet** — `BasedOn` chain with cycle detection and caching, plus named themes supplied at bind time
- 🔢 **Per-report culture** — localized number/date formatting (verified with `es-HN`)
- 📋 **Typed tables** — `TableElement<TRow>` with typed columns, alignment, per-column format and style, and computed columns (`binding: "= $.qty * $.price"`)
- 🗂️ **Table styling** — outer border with rounded corners ("card"), header rule, row separators, typed row styles (section / subtotal / total), full-row backgrounds, side-by-side tables
- ⬜ **Rounded rectangles** — `cornerRadius` with per-corner control (`top`, `bottom`, `topLeft`, …) to stack bands into a single card
- 🚀 **Native AOT and trimming** — every package is `IsAotCompatible`; YAML and the viewer's JSON use source generation ([details](#-native-aot-and-trimming))

### YAML templates
- 📝 **Declarative schema** — page, styles, bands, elements
- 🔗 **JSON Path bindings** — `$.client.name`, `$.lines[*]`, `$.lines[*].total` (projection), `$$.root` (document root from inside a table)
- 🪝 **Template strings** — `{{ pageNumber }}`, `{{ totalPages }}`, `{{ $.title }}`, `{{ $.total:N2 }}`, `{{ #group }}`, `{{ #count }}`, and any expression: `{{ $.total * 1.15 : N2 }}`
- 📁 **Templated FileName and title** — `fileName: "invoice-{{ $.number }}"` resolved at export time
- 🎯 **Multi-format** — Letter, Legal, A3-A6, B4-B5, Tabloid, custom, and continuous 80/58 mm rolls for POS printers (printed as ESC/POS with `NetReporter.EscPos`)

### Visual web designer
- 🖱️ **Drag-and-drop** on the SVG preview (move and create elements) — toolbox with Text, Line, Rect, Table, **Image, Barcode, Chart**
- 🧺 **Multi-selection** — Shift/Cmd+click, marquee (rubber band), Ctrl+A; move, nudge, align (left/center/right/top/middle/bottom), duplicate and delete as a group
- 📋 **Copy / cut / paste** — Ctrl+C / X / V, also between templates (clipboard persisted in `localStorage`)
- 🖼️ **Pickers** — upload an image (embedded as data URI), barcode format/value/colors, chart type/rows/category/series editor, `visible:` condition
- 💡 **Binding suggestions** — paths discovered in `data.json` (arrays for `rows`, row fields for columns/categories/series)
- 🎯 **Resize handles** (8 directions) with 5pt snap when holding Shift
- ⌨️ **Keyboard nudge** — arrows move 1pt, Shift+arrows move 10pt
- 🔍 **Zoom in/out** — 25%–400% with steps, fit-to-width, persisted across reloads
- 📋 **Full CRUD** on elements, bands and table columns
- 💾 **Save/Load** templates to `~/.netreporter/templates/`
- 📦 **14 built-in samples** + **import file** from disk
- ↶ **Undo/Redo** (50 levels, Ctrl+Z / Ctrl+Shift+Z)
- 📥 **One-click export** to PDF, HTML and XLSX

### Renderers
- 📄 **PDF** via SkiaSharp's PDF backend, fonts embedded as subsets (Letter, A4, Legal, custom)
- 🌐 **HTML** paginated with CSS `@page` — natively printable, charts as inline SVG, optional floating zoom bar
- 🖼️ **SVG** vector — one per page
- 📊 **XLSX** semantic via ClosedXML — text → cells, tables → native Excel tables (filters, sort, banded rows), grouped tables → Excel outline, charts → data tables

---

## 🔄 Visual pipeline

### End-to-end usage flow

```mermaid
flowchart LR
    A[📝 Edit template<br/>in designer or IDE] --> B[💾 report.yaml<br/>+ data.json]
    B --> C[YamlReportLoader.Bind]
    C --> D[ReportDefinition<br/>IR]
    D --> E[LayoutEngine]
    E --> F[RenderList<br/>absolute commands]
    F --> G1[PdfRenderer]
    F --> G2[HtmlRenderer]
    F --> G3[SvgRenderer]
    D --> G4[XlsxRenderer<br/>semantic, no Layout]
    G1 --> H1[📄 invoice.pdf]
    G2 --> H2[🌐 invoice.html]
    G3 --> H3[🖼️ pages.svg]
    G4 --> H4[📊 invoice.xlsx]
```

### Editing flow inside the designer

```mermaid
flowchart TB
    A[Click on preview] -->|select| B[Properties<br/>drawer]
    A -->|Shift+click / marquee| S[Multi-selection]
    A -->|drag| C["Move element(s)"]
    A -->|resize handle| D[Change bounds]
    A -->|Del| E[Delete]
    A -->|Ctrl+C / Ctrl+V| P[Copy / Paste]

    G[Toolbox] -->|drag onto the page, or click + draw| H[Create element]

    B -->|edit field| I[POST /Home/Update]
    C -->|drop| J[POST /Home/MoveMany]
    S -->|align| J
    D -->|drop| I
    E --> K[POST /Home/DeleteMany]
    P --> L[POST /Home/Copy + /Home/Paste]
    H --> M[POST /Home/Add]

    I --> N[YamlReportRewriter]
    J --> N
    K --> N
    L --> N
    M --> N
    N --> O[Updated YAML]
    O --> Q[LayoutEngine + SvgRenderer]
    Q --> R[Re-render preview]
```

---

## 🛠️ Tech stack

| Layer | Technology | Notes |
|---|---|---|
| Runtime | **.NET 10** | `LangVersion: latest`, `Nullable: enable`, `TreatWarningsAsErrors: true` |
| Layout & IR | Pure C# | No external dependencies |
| Expressions | Pure C# | Hand-written lexer + recursive-descent parser → delegate chain (no Roslyn, no `eval`) |
| YAML parser | **YamlDotNet** 18.1 | CamelCase naming, ignore unmatched, default values handling |
| PDF backend | **SkiaSharp** `SKDocument` | Skia's PDF backend + NetReporter's own TrueType subsetter; no third-party PDF library |
| 2D drawing | **SkiaSharp** 4.154 | PDF backend, font resolution, glyph advances and image decoding; Linux natives included via `SkiaSharp.NativeAssets.Linux` |
| Web UI | **ASP.NET Core MVC** (.NET 10) | Interactive designer |
| Frontend reactivity | **Alpine.js** 3.14 (CDN) | State + reactivity, no build pipeline |
| Network reactivity | **HTMX** 2.0 (CDN) | Live preview with debounce |
| CSS | **Tailwind CSS** (CDN play) | Utility-first |
| Barcodes (opt-in) | **ZXing.Net** 0.16.11 | Apache 2.0 · QR / Code128 / Code39 / EAN-13 |
| XLSX backend | **ClosedXML** 0.105 | MIT · OpenXML, native Excel tables |
| Tests | **xUnit** 2.9 | 597 tests across 9 projects |
| JSON | `System.Text.Json` (BCL) | No Newtonsoft |

---

## 📁 Repository layout

```
NetReporter/
├── 📦 src/
│   ├── NetReporter.Core/        🧠 IR, Primitives, Styles, Layout (+ ChartLayout), RenderList
│   ├── NetReporter.Templates/   📝 YAML loader/rewriter, JSON Path, template strings, expression DSL
│   ├── NetReporter.Pdf/         📄 PdfRenderer (SKDocument) + TrueType font subsetter
│   ├── NetReporter.Svg/         🖼️ SvgRenderer + SvgPageWriter (own SVG writer), SkiaPagePainter (PDF), PageGeometry (shared), SkiaFonts, SkiaTextMeasurer
│   ├── NetReporter.Html/        🌐 HtmlRenderer (paginated HTML/CSS)
│   ├── NetReporter.Xlsx/        📊 XlsxRenderer semantic (ClosedXML, native tables)
│   ├── NetReporter.Barcodes/    ▦ ZXing-based barcode/QR generator (opt-in)
│   ├── NetReporter.Viewer/      🖥️ MapNetReporterViewer + <netreporter-viewer> web component (opt-in)
│   ├── NetReporter.Images.Svg/  🛡️ SVG images: SvgImages.Register() + safety check for untrusted files (Svg.Skia, opt-in)
│   └── NetReporter/             📦 Meta-package that references all of the above
│
├── 🧪 tests/
│   ├── NetReporter.Core.Tests/        Primitives, styles, word wrap, auto-height, KeepTogether (report + detail bands), grouped/nested/multi-page tables, table styling, charts, visibility
│   ├── NetReporter.Templates.Tests/   JSON Path, template strings, expression DSL, YAML loader (v1.1 schema), rewriter (single + multi-element + clipboard), file names
│   ├── NetReporter.Html.Tests/        HtmlRendererTests
│   ├── NetReporter.Svg.Tests/         SvgPageWriterTests (geometry vs Skia's canvas), SvgRendererTests, SkiaFontsTests, GlyphAdvancesTests
│   ├── NetReporter.Pdf.Tests/         PdfRendererTests, TrueTypeSubsetterTests
│   ├── NetReporter.Xlsx.Tests/        XlsxRendererTests
│   ├── NetReporter.Barcodes.Tests/    ZXingBarcodeGeneratorTests
│   ├── NetReporter.Viewer.Tests/      Endpoints, per-user documents, exports, formats, script caching
│   ├── NetReporter.Images.Svg.Tests/  SVG in every output, rejected / accepted / heavy documents, stack limits, viewer endpoint
│   └── TestAssets/Fonts/              Lato-Regular.ttf (SIL OFL) so font tests don't depend on system fonts
│
├── 🛠️ tools/
│   └── NetReporter.Designer/    🎨 ASP.NET Core MVC + Alpine + HTMX + Tailwind
│
└── 🎯 samples/
    ├── InvoiceSample/           Invoice using the C# API (no YAML)
    ├── ViewerSample/            Minimal ERP hosting NetReporter.Viewer (full page + embedded)
    └── TemplateSample/          YAML demo (15 templates exported by Program.cs)
        ├── report.yaml                   Customer report
        ├── invoice-laser.yaml            📄 Letter invoice (laser)
        ├── invoice-paperoll.yaml         🧾 80mm receipt (continuous roll, thermal POS)
        ├── ticket-complete.yaml          🧾 80mm ticket with logo, QR, Code 128, legal text
        ├── wrap-demo.yaml                Word-wrap + auto-height
        ├── grouped-invoice.yaml          groupBy + sum/count/avg subtotals
        ├── invoice-with-qr.yaml          Logo + QR of CAI
        ├── barcodes-demo.yaml            All 4 barcode formats
        ├── keep-together-demo.yaml       KeepTogether page-break demo
        ├── invoice-complete.yaml         🚀 Flagship — every Phase 1-4 feature
        ├── sales-dashboard.yaml          📈 1.1 — KPIs with expressions + 5 chart types
        ├── nested-groups.yaml            🗂️ 1.1 — region → category groups + grand total
        ├── account-statement.yaml        🧮 1.1 — expressions, visible, dynamic styles
        ├── contracts-keep-together.yaml  🔒 1.1 — KeepTogether on Detail bands
        ├── invoice-complete-pastel.yaml  Pastel-palette variant of the flagship (Designer only)
        └── invoice-with-qr-embedded.yaml Designer copy of invoice-with-qr (logo inlined as data URI)
```

---

## 🚀 Quick start

### Requirements

- ✅ .NET 10 SDK (tested with `10.0.103`)
- ✅ macOS / Linux / Windows
- 🐧 On Linux, SkiaSharp needs `libfontconfig1` on the host, and `fonts-liberation` keeps Helvetica/Arial/Courier/Times templates on their metrics (`apt-get install libfontconfig1 fonts-liberation`). Without fontconfig (`SkiaSharp.NativeAssets.Linux.NoDependencies`) or without installed fonts, reference `NetReporter.Fonts.Liberation` and call `LiberationFonts.Register()` at startup, or register your own fonts with `SkiaFonts.RegisterFontDirectory` ([1.3](#-whats-new-in-13))

### Install from NuGet

```bash
dotnet add package NetReporter   # meta-package: Core + Templates + every renderer + Barcodes
```

Or reference only the pieces you need:

| Package | Contents |
|---|---|
| `NetReporter.Core` | IR, styles, layout engine, charts, RenderList |
| `NetReporter.Templates` | YAML templates, JSON Path bindings, template strings, expression DSL |
| `NetReporter.Pdf` | PDF renderer (SkiaSharp PDF backend, subset fonts) |
| `NetReporter.Svg` | SVG renderer (SkiaSharp) |
| `NetReporter.Html` | Paginated HTML/CSS renderer |
| `NetReporter.Xlsx` | Semantic XLSX renderer (ClosedXML) |
| `NetReporter.Barcodes` | QR / Code 128 / Code 39 / EAN-13 (ZXing.Net) |
| `NetReporter.Fonts.Liberation` | Liberation Sans/Serif/Mono embedded, for hosts without system fonts (not in the meta-package) |
| `NetReporter.Viewer` | Report viewer for ASP.NET Core apps: paginated viewer, thumbnails, print, downloads (not in the meta-package) |
| `NetReporter.Images.Svg` | SVG images (logos) in PDF / SVG / ESC/POS / XLSX, with a safety check for untrusted files — Svg.Skia (not in the meta-package) |

All packages share one version, and since 1.4.3 they depend on each other with that **exact** version (`[1.4.3]`), so NuGet refuses to mix versions instead of resolving, say, `NetReporter.Viewer` 1.4.3 with `NetReporter.Core` 1.5.0. Update every `NetReporter.*` package together. Every push to `main` publishes a new **patch** version through
[`.github/workflows/publish.yml`](.github/workflows/publish.yml); put `[minor]` or `[major]` in a commit
message to bump that part instead. Each release is tagged `vX.Y.Z` on GitHub. (Release 1.1.0 = the first push
after `v1.0.3` whose commit message contains `[minor]`.)

### Build from source

```bash
git clone https://github.com/mchinchilla/NetReporter.git
cd NetReporter
dotnet build
```

### Render from code (C# API)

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

### Render from YAML template

```csharp
using NetReporter.Core.Layout;
using NetReporter.Pdf;
using NetReporter.Templates;

var template = YamlReportLoader.Load("invoice-laser.yaml");
var json = File.ReadAllText("invoice-data.json");
var report = template.Bind(json);

var layout = new LayoutEngine().Layout(report);
File.WriteAllBytes("invoice.pdf", new PdfRenderer().Render(layout));
File.WriteAllText("invoice.html", new NetReporter.Html.HtmlRenderer().Render(layout));

// XLSX is semantic: it consumes the ReportDefinition directly (not the layout)
File.WriteAllBytes("invoice.xlsx", new NetReporter.Xlsx.XlsxRenderer().Render(report));
```

### Run the samples

```bash
# Imperative C# sample
dotnet run --project samples/InvoiceSample
# → samples/InvoiceSample/bin/Debug/net10.0/factura.pdf

# YAML sample — emits PDF + XLSX for every template (15 templates, plus orphan-control with the check off)
dotnet run --project samples/TemplateSample
# → samples/TemplateSample/bin/Debug/net10.0/*.pdf and *.xlsx

# Visual designer (browser)
dotnet run --project tools/NetReporter.Designer
# → http://localhost:5296

# Report viewer (browser)
dotnet run --project samples/ViewerSample
# → http://localhost:5297
```

---

## ⚡ Native AOT and trimming

Since 1.11 every package is marked `IsAotCompatible`, so an application that uses NetReporter can be published with Native AOT (or just trimmed):

```xml
<PropertyGroup>
  <PublishAot>true</PublishAot>
</PropertyGroup>
```

```bash
dotnet publish -c Release -r linux-x64     # or linux-arm64, osx-arm64, …
```

There is nothing else to configure: YAML templates, JSON data, the expression DSL, every renderer, barcodes, SVG images and the viewer's endpoints need no `rd.xml`, `DynamicDependency` or trimmer roots. YAML and the viewer's JSON go through source generation; the rest never used reflection.

What to keep in mind:

- **Deploy the whole publish folder**, not only the executable. SkiaSharp's native library (`libSkiaSharp.so` / `.dylib` / `.dll`) is copied next to it, and `libHarfBuzzSharp` too when you use `NetReporter.Images.Svg`. On Linux the host still needs `libfontconfig1` (and `fonts-liberation`), exactly as without AOT.
- **XLSX**: ClosedXML, the library behind `NetReporter.Xlsx`, reports one trim warning of its own when you publish (`IL2104`, from `IL2090` in `DescribedEnumParser`). XLSX export worked in every Native AOT run below, but the warning is inside ClosedXML and NetReporter can't remove it. If you don't export XLSX, reference the individual packages instead of the `NetReporter` meta-package, which includes it.
- **Your own types**: if your application deserializes its own JSON or YAML, use source generation there too (`JsonSerializerContext`, YamlDotNet's static context).

**How it is verified.** Native AOT publishes on macOS arm64, Linux arm64 and x64 (Ubuntu 24.04, `fonts-liberation`) and Windows 11 arm64 and x64 (x64 emulated on arm64; MSVC from Visual Studio 2026), compared with the same code running on the JIT:

| Check | Result |
|---|---|
| Every sample template → PDF, XLSX, SVG, HTML and ESC/POS, plus the YAML rewriter | Renders; rewriter output identical to the JIT |
| 274 rewriter outputs: moves, copy/paste, duplicate, add/delete, invalid YAML and clipboards | Byte-for-byte equal to the JIT, error messages included |
| Viewer: open, pages, images, every export, print / printer status / cash drawer with valid and malformed printer settings | Same responses as the JIT |
| SVG image tests (168: safety check, outputs, viewer) | All pass |
| Stack used to read the deepest SVG the safety check accepts | At most 104 KB under AOT (112 KB under the JIT, Windows x64), well inside the 256 KB the limits are tested against |

On Windows, Native AOT needs the MSVC linker and the Windows SDK (Visual Studio's *Desktop development with C++* workload), as for any Native AOT app.

---

## 🎨 Visual designer

![Designer with the invoice-complete sample loaded and the grouped table selected](docs/images/designer.jpg)

### Launch

```bash
dotnet run --project tools/NetReporter.Designer
```

Open `http://localhost:5296`.

### Layout

The designer is a three-pane web app (visible in the screenshot above; the properties drawer opens as a fourth column when something is selected):

- **Left** — tabbed editor for `report.yaml` and `data.json`. Edits debounce and re-render the preview. Drag the divider to resize it (the width is remembered) or hide it with `⇤` / `Ctrl+B`. Both panes are code editors (CodeMirror: line numbers, syntax highlighting, folding, `Ctrl/⌘+F` search, `Alt+G` go to line). Selecting an element highlights its YAML block; placing the cursor inside a block outlines that element in the preview; double-clicking an element jumps to its YAML. Parse errors mark the offending line in `report.yaml` or `data.json` and the error panel links to it.
- **Middle** — the **Toolbox** (`Text` / `Line` / `Rect` / `Table` / `Image` / `Code` / `Chart`) and the **Bands** list with reorder/delete controls. Two ways to insert: **drag** a tool onto the page (a ghost shows the element's size; dropping on a margin, between bands or on empty page space lands in the nearest band), or **click** the tool and then **click** on the page for the default size or **drag to draw** the bounds (a line drawn taller than wide becomes vertical; `Esc` cancels). Band names appear on the page while you insert.
- **Right** — live **SVG preview** of the rendered page, with zoom controls (`−` / `+` / `1:1` / `↔`) and pagination. Click any element to select it; the properties drawer opens as a column to the right of the page (it never covers the page). With several elements selected, the drawer switches to **multi-selection** (list, align, copy, duplicate, delete). The header shows what is selected in plain words (`Text · in Report header · #3`); the YAML path is in its tooltip.

The header strip exposes the global actions: template picker, **Import**, **Save** / **Save as** / **Delete**, **Undo** / **Redo**, one-click export to **PDF** / **HTML** / **XLSX**, and the **language** switcher (Spanish / English; it follows the browser's `Accept-Language` until you pick one, which is remembered in a cookie). Every UI string lives in `tools/NetReporter.Designer/Resources/DesignerStrings*.resx`; to add a language, add a `DesignerStrings.<culture>.resx` and list the culture in `Program.cs`. Only the UI language changes: numbers in the forms and YAML always use `.` as the decimal separator.

### Properties drawer per element

| Element | Editable in the drawer |
|---|---|
| All | Bounds (band-relative pt), **Visible if…** (expression) |
| `text` | Style, content (template strings + expressions) |
| `line` | Color, thickness |
| `rectangle` | Style, fill, corner radius |
| `table` | Rows path, header/row heights, header mode, **minimum rows before a break** (orphan control), header/row/alt styles, inline column editor (binding accepts `= expr`) |
| `image` | **Choose image…** (upload → embedded data URI, warns above 2 MB), path or template source, fit |
| `barcode` | Format (QR / Code 128 / Code 39 / EAN-13), value (text or template), foreground/background colors |
| `chart` | Style, type, legend, title, rows path, category, values/percent/stacked, value format, **appearance** (vivid / soft colors, bar radius, background color and radius), **series editor** (name, color, value binding) |

Path inputs suggest bindings discovered in `data.json`: array paths for `rows`, and the fields of the first row for columns, categories and series.

#### Table: minimum rows before a break

The **Minimum rows before a break** field of the table drawer edits [`minRowsBeforeBreak`](#-yaml-template-syntax), the table's orphan control: how many rows must fit under the header on the page where the table starts. When they don't, the table — and, in a detail band, the section title above it — starts on the next page, so the preview shows the move as you type.

| Value | Effect | YAML |
|---|---|---|
| `2` (default) | Header + 2 rows must fit; a table with ≤ 2 rows stays whole with its `summary` | The key is removed (a table without it already uses 2) |
| `3`, `4`, … | Stricter: more rows must fit before the table may start at the bottom of a page | `minRowsBeforeBreak: 3` |
| `0` | Off: the header may sit alone at the bottom of a page (pre-1.6 pagination) | `minRowsBeforeBreak: 0` |

Negative values are rejected. A table without the key shows `2`; an explicit `0` is kept as `0`.

### Keyboard shortcuts

| Action | Shortcut |
|---|---|
| Move element | Click + drag |
| Move with snap | Shift + drag (grid step) · Alt + drag disables smart guides |
| Rulers / grid / clean view | `R` / `G` / `V` |
| Previous / next page | `PgUp` / `PgDn` |
| Resize | Drag a handle (8 directions) |
| Add / remove from selection | `Shift` / `Cmd` / `Ctrl` + click |
| Marquee selection | Drag on an empty area of the page (Shift adds to the selection) |
| Select all | `Ctrl+A` / `Cmd+A` |
| Clear selection | `Esc` |
| Nudge 1pt | `← ↑ → ↓` (moves the whole selection) |
| Nudge 10pt | `Shift + ← ↑ → ↓` |
| Delete | `Del` or `Backspace` |
| Duplicate | `Ctrl+D` / `Cmd+D` |
| Copy / Cut / Paste | `Ctrl+C` / `Ctrl+X` / `Ctrl+V` (paste goes into the band of the selected element, or back to the original bands) |
| Undo | `Ctrl+Z` / `Cmd+Z` |
| Redo | `Ctrl+Shift+Z` / `Ctrl+Y` |
| Zoom in | `Ctrl/Cmd + +` (or `=`) |
| Zoom out | `Ctrl/Cmd + -` |
| Reset zoom (100%) | `Ctrl/Cmd + 0` |
| Save template | `Ctrl/Cmd + S` |
| Show / hide the YAML editor | `Ctrl/Cmd + B` (or `⇤` / `⇥`); drag the divider to resize it, double-click to reset |
| Shortcut list | `?` (or the `?` button in the header) |

### Built-in samples (📦 Samples dropdown)

| Sample | Demonstrates |
|---|---|
| `clientes` | Basic tabular report with header, table, page footer |
| `invoice-laser` | Full Letter invoice with totals block |
| `invoice-paperoll` | 80mm continuous receipt (`roll80`, POS thermal printer), monospaced |
| `ticket-complete` | 80mm continuous ticket with logo, client box, QR of the CAI, Code 128 of the number and wrapped legal text — the ESC/POS showcase |
| `wrap-demo` | Real word wrap + band auto-height |
| `grouped-invoice` | `groupBy` with per-group headers and `Sum`/`Count`/`Avg` subtotals |
| `invoice-with-qr` | Embedded PNG logo + vector QR code of the CAI |
| `barcodes-demo` | All 4 supported barcode formats (QR / Code128 / Code39 / EAN-13) on a single page |
| `keep-together` | `keepTogether` forcing a clean page break on a "Terms & signatures" block |
| `invoice-complete` | 🚀 **Flagship** — all Phase 1-4 features combined: logo, word-wrap, autoHeight, grouped table, QR, barcode, KeepTogether, culture es-HN, templated fileName (shown in the screenshot above) |
| `invoice-complete-pastel` | Same flagship invoice restyled with a light pastel palette (light table header, tinted group rows and boxes) |
| `sales-dashboard` | 📈 KPI cards computed with expressions (green/red via dynamic style), grouped bar, line, donut, pie and horizontal-bar charts in the soft color scheme with rounded bars and cards, monthly table with computed columns and summary |
| `nested-groups` | 🗂️ Two-level groups (region → category) with `group(0)`, `min`/`max`/`avg` footers and a grand-total `summary` spanning two pages |
| `account-statement` | 🧮 Expressions everywhere: `upper`, `padLeft`, date formats, ternaries, `= expr` columns, `visible:` warning/promo blocks, dynamic balance color |
| `contracts-keep-together` | 🔒 One Detail band per client (card + table) with `keepTogether: true`: blocks move whole to the next page |

### Typical flow

1. **Open a sample** → `📦 Samples / invoice-with-qr`.
2. **Edit** sample data on the `data.json` tab.
3. **Drag** a text, **resize** a table, **add columns** from the drawer, **click the Chart tool and draw it** on the page, then pick its rows/series.
4. **Save as…** with your own name → stored in `~/.netreporter/templates/`.
5. **⭳ Export ▾** → PDF, HTML, XLSX or ESC/POS ticket, downloaded with the template's `fileName` (e.g. `invoice-000-001.pdf`). The same menu has **Print ticket on …** and **Printer settings…**: a dialog with IP, port, paper (auto / 80 mm / 58 mm), cut, feed lines, copies, cash drawer and black-and-white conversion (threshold or dithering), with a **Test connection** button that reads the printer status; **Open cash drawer** opens it without printing. Like the Viewer, the Designer only talks to printers with a private LAN IP. The settings live in the browser (`localStorage`), never in code; the ESC/POS download uses them too, and printing checks the status first and reports "out of paper", "cover open" or "unreachable" instead of failing silently.

### Import files from disk

`↥ Import` opens a file picker accepting `.yaml`, `.yml`, `.json`. Multi-select (yaml + json at once). Auto-detects which is which by extension.

### Zoom controls

The preview header has `−` / `+` / `1:1` / `↔` buttons. Steps are `25 · 50 · 75 · 100 · 125 · 150 · 200 · 300 · 400 %`. The `↔` button fits the page width to the available preview area. The chosen level persists in `localStorage` so reloading the designer keeps it. Drag and resize coordinates are compensated for the current zoom — moving an element at 200% still moves it pt-by-pt in the YAML.

`Ctrl/⌘ + wheel` (or a trackpad pinch) zooms around the cursor, and `⤢` fits the whole page. Multi-page reports get a page navigator (`‹ n de N ›`, also `PgUp` / `PgDn`); pages outside the viewport are not painted (`content-visibility: auto`), so long reports stay responsive. **Clean view** (`👁` or `V`) hides the editing overlays, the grid and the rulers to see the report exactly as it prints; your grid/ruler preferences come back when you leave it.

**Rulers, grid and smart guides.** Rulers (`📏` / `R`) measure from the content origin — the same origin as `bounds.x` in the YAML — in pt, mm, cm or in (click the corner to switch), shade the page margins and the current selection, and track the cursor. The grid (`#` / `G`) uses the step picked next to it (5 / 10 / 20 pt or 1 cm), which is also the `Shift` snap step. While dragging, smart guides (`⌖`) snap the edges and centers of the selection to other elements, the margins and the page center; hold `Alt` to drag freely.

> Implementation note: the preview is scaled with `transform: scale(var(--zoom))`, not the CSS `zoom` property. `zoom` would push the scaled content into flex layout calculations, making the preview panel invade the YAML editor / toolbox. The flex items in the preview chain require `min-w-0` so the parent's `overflow-auto` actually clips the scaled content instead of letting it grow the panel.

---

## 🖥️ Report viewer (`NetReporter.Viewer`)

A viewer for end users of an ASP.NET Core application (an ERP, a back office): paginated, zoomable, with
thumbnails, print and PDF / Excel / HTML download. No CDN or front-end framework: the
`<netreporter-viewer>` web component is a single script embedded in the package.

| Full-page viewer | Embedded in the app's own layout |
|---|---|
| [![Full-page viewer: the invoice-complete-pastel sample with thumbnails, page navigation, zoom, print and download](docs/images/viewer.jpg)](docs/images/viewer.jpg) | [![The <netreporter-viewer> component inside an ERP page, showing the two-page sales dashboard](docs/images/viewer-embedded.jpg)](docs/images/viewer-embedded.jpg) |

```bash
dotnet add package NetReporter.Viewer
```

```csharp
// Program.cs — the app decides how an id + query string becomes a bound report
app.MapNetReporterViewer("/reports", async (request, ct) =>
{
    var invoice = await db.Invoices.FindAsync([int.Parse(request["id"]!)], ct);
    if (invoice is null) return null;                              // → 404
    return invoiceTemplate.Bind(JsonSerializer.Serialize(invoice));
}, options =>
{
    options.Formats = ViewerFormats.Pdf | ViewerFormats.Xlsx;      // what the download menu offers
    options.Language = "es";                                       // "es" | "en"
})
.RequireAuthorization();                                           // any endpoint convention applies
```

`/reports/invoice?id=42` is now a full-page viewer. To place it inside your own layout, use the component:

```html
<script type="module" src="/reports/_viewer/viewer.js"></script>
<netreporter-viewer src="/reports/invoice/open?id=42" lang="es"></netreporter-viewer>
```

| Endpoint | Purpose |
|---|---|
| `GET {prefix}/{reportId}?…` | Full-page viewer |
| `GET {prefix}/{reportId}/open?…` | Resolves and lays out the report **once**; returns title, page count, page size and URLs (JSON) |
| `GET {prefix}/_doc/{token}/pages/{n}` | Page `n` as SVG, rendered on first request |
| `GET {prefix}/_doc/{token}/export/{pdf\|xlsx\|html\|escpos}` | Download (`?inline=1` to display; used for printing). `escpos` only with `options.EscPos` |
| `POST {prefix}/_doc/{token}/print` | Sends the document as ESC/POS to the browser's printer (JSON body, only with `AllowClientSettings`) or to the one `options.EscPos.Printer` resolves: `{"ok": true, "bytes", "copies", "paperNearEnd"}`, or `{"error": "no-printer" \| "printer-not-allowed" \| "paper-end" \| "cover-open" \| "offline" \| "error" \| "unreachable" \| "failed"}` |
| `POST {prefix}/_doc/{token}/drawer` | Opens the cash drawer without printing, on the same printer resolution as `print` |
| `POST {prefix}/_doc/{token}/printer-status` | Status (`DLE EOT`) of the printer in the JSON body, for the settings dialog's "Test connection" (only with `AllowClientSettings`) |
| `GET {prefix}/_viewer/viewer.js` | The web component (ETag + cache) |

- **One layout per open.** Pages, print and downloads reuse the same `RenderList`, so what is printed is what was
  shown. Documents live in memory under an unguessable token (`DocumentLifetime`, sliding, default 10 min;
  `MaxCachedDocuments`, default 100) and are bound to the user who opened them; when one expires the viewer
  reopens it transparently.
- **Lazy pages.** Only pages near the viewport are requested and kept in the DOM; a 300-page report doesn't download 300 SVGs. Pages are inlined SVG, so text can be selected, copied and found with Ctrl+F.
- **Images by URL.** Each distinct image of the document is served once at `…/_doc/{token}/images/{n}` and referenced from the pages; an invoice with a 400 KB logo on every page transfers the logo once, not once per page.
- **Thermal tickets.** `options.EscPos = new ViewerEscPosOptions()` adds the `.escpos` download; `.UseTcpPrinter("192.168.1.50")` (or a `Printer` delegate that picks the printer per user/branch/till) adds a **Print ticket** button that `POST`s to `…/print`. Before sending, the server asks the printer its status (`DLE EOT`) and answers `409` with `paper-end`, `cover-open`, `offline` or `error`, which the component shows localized; connection failures are `502 unreachable`. One click sends one ticket (the button is disabled while the request runs); when the printer reports the paper is running out, the success toast says so. An **Open cash drawer** button `POST`s to `…/drawer`. The component raises `nr-printed` (`{bytes, copies, paperNearEnd, printer}`), `nr-drawer-opened` and `nr-print-error` (`{action: "print" | "drawer", status, error, printer}`) so the ERP can log what happened at the till. `Renderer` holds the `EscPosRendererOptions` (58/80 mm, cut, drawer, copies…).
- **Printer chosen at the till.** With `AllowClientSettings = true` the component shows a **⚙ Printer settings** dialog, the same one the Designer has: IP, port, paper (auto / 80 / 58 mm), cut, feed, cash drawer and black-and-white conversion, with **Test connection** (`POST …/printer-status`). The settings live in that browser's `localStorage` and travel with each print, so every POS terminal prints on its own printer without server configuration. Because this makes the server open a TCP connection to an address the browser chose, it is **off by default** and `IsPrinterAllowed(host, port)` filters the targets: the default policy accepts only literal private, loopback and link-local IP addresses (`403 printer-not-allowed` otherwise); supply your own predicate for host names or specific subnets. Without a browser printer, the server-side `Printer` is used.
- **Viewer UI:** first/previous/next/last, go to page, thumbnails, zoom 25–400 % (fit width, fit page, Ctrl/⌘ +
  wheel or trackpad pinch anchored at the cursor), Home/End and ←/→, print (Ctrl/⌘+P), download menu,
  responsive toolbar. Downloads: PDF, XLSX, CSV (the first table, 1.8) and HTML. Theme it with `--nr-bg`, `--nr-toolbar-bg`, `--nr-toolbar-fg`, `--nr-accent`.
- **Component API:** attributes `src`, `lang`, `zoom` (`page-width` | `page-fit` | number), `thumbnails`
  (`open` | `closed`), `set-title`; events `nr-load`, `nr-error`, `nr-pagechange`; methods `reload()`,
  `goToPage(n)`, `setZoom(z)`, `print()`, `download(format)`.
- **Languages.** Spanish and English ship with the component. The `lang` attribute wins; otherwise the closest
  ancestor's `lang`, then `<html lang>`, then the browser language. The full-page viewer negotiates its language
  from `Accept-Language` among `options.SupportedLanguages` (default `es`, `en`; the first is the fallback) unless
  `options.Language` pins one. To add a language, register its strings before the component connects —
  `NetReporterViewer.registerLanguage('pt', { ...NetReporterViewer.englishStrings, page: 'Página', … })` or, for the
  full-page viewer, `options.HeadHtml = "<script>globalThis.NetReporterViewerI18n = { pt: { … } }</script>"` plus
  `options.SupportedLanguages.Add("pt")`. Missing keys fall back to English.
- **Content-Security-Policy.** The component prints by loading the PDF into a hidden iframe from a `blob:` URL: a host with a CSP needs `frame-src 'self' blob:` (and `object-src 'self' blob:` for browsers that render the PDF as a plugin), besides `script-src 'self'`, `connect-src 'self'` and `style-src 'unsafe-inline'` (the component's shadow-DOM styles).
- **Multi-tenant hosts (1.7).** The prefix may contain route parameters (`/c/{tenant}/viewer`); `DocumentOwner` keys documents by a stable user id; the resolver can narrow `request.Formats` and attach `request.State`, which `OnExport` receives for each download or PDF print (a throwing hook blocks the file; ESC/POS `print` doesn't call it); `LanguageResolver` and `HeadHtmlResolver` customise the full-page viewer per request. Documents stay in the memory of the process that opened them: behind several instances, use session affinity: a page or export that reaches another instance answers 404.
- Errors return `{ "error": "not-found" | "render-failed" }`; the exception message is only included with
  `IncludeErrorDetails = true` (development).
- SVG pages draw text with the **browser's** fonts, but every glyph is positioned where the server measured it, so
  lines and columns stay where the PDF puts them. Install the report fonts on client machines or rely on the PDF
  (fonts embedded) when the exact glyph shapes matter.
- Not in the `NetReporter` meta-package (it brings in ASP.NET Core). Demo: `dotnet run --project samples/ViewerSample` → `http://localhost:5297` (the `ticket-completo` report shows the ESC/POS buttons and the ⚙ printer dialog below).

![Viewer printer settings dialog over an 80 mm ticket: IP, port, paper, cut, feed, copies, black-and-white conversion and cash drawer](docs/images/viewer-escpos.jpg)

---

## 🧾 ESC/POS thermal printers (`NetReporter.EscPos`)

Print tickets straight to a 58/80 mm thermal printer. The laid-out report is rasterized with the **same painter as the PDF**, so fonts, QR codes, barcodes, logos and lines come out exactly as in the PDF or the Designer preview, then sent as `GS v 0` raster blocks followed by feed, cut and (optionally) cash-drawer commands. `EscPosTcpPrinter` delivers the bytes over TCP (port 9100); implement `IEscPosTransport` for USB, serial or a spooler. Pair it with a continuous page ([`Roll80` / `Roll58`](#roll-paper-pos-thermal-printers)) so a long ticket is one strip cut once at the end.

![The ticket-complete sample in the Designer: an 80 mm continuous page with logo, client box, item table, QR of the CAI and Code 128](docs/images/designer-ticket.jpg)

```csharp
using NetReporter.EscPos;

var layout = new LayoutEngine(SkiaTextMeasurer.Instance, ZXingBarcodeGenerator.Instance).Layout(report); // PageSetup.Roll80

var renderer = new EscPosRenderer(EscPosRendererOptions.ForRoll80());   // ForRoll58(), or new EscPosRendererOptions { … }
byte[] escPos = renderer.Render(layout, cancellationToken);              // also Render(layout, stream, ct)

var printer = new EscPosTcpPrinter(new EscPosTcpPrinterOptions
{
    Host = "192.168.1.50",
    Port = 9100,
    ConnectTimeout = TimeSpan.FromSeconds(3),
    SendTimeout = TimeSpan.FromSeconds(20),
});
await printer.SendAsync(escPos, cancellationToken);          // or: await printer.PrintAsync(layout, renderer, ct)
```

Every setting is an option you set at runtime (and may change between prints; they are re-validated on each render):

| Option | Default | Meaning |
|---|---|---|
| `DotsPerLine` | 576 | Printable dots per row: 576 on 80 mm, 384 on 58 mm (multiple of 8) |
| `Dpi` | 203.2 | Head resolution (8 dots/mm); some printers are 180 dpi |
| `PageFit` | `Auto` | `Crop` = 1:1 and centered (the roll presets' margins fall exactly in the unprintable strip); `Scale` = fit the page width; `Auto` crops when the content fits, else scales |
| `Dithering` / `Threshold` | `Threshold` / 160 | A fixed threshold keeps text crisp; `FloydSteinberg` (use ~128) keeps the grays of logos and photos |
| `BandRows` | 256 | Rows per `GS v 0` block (small blocks suit cheap printers' buffers; max 2303) |
| `Initialize`, `Prologue`, `Epilogue` | `true`, –, – | `ESC @` first; your raw bytes after it (code page, density…) and after the last cut |
| `FeedLinesBeforeCut`, `Cut`, `CutAfterEachPage` | 3, `Partial`, `true` | Feed before `GS V`; `None` / `Partial` / `Full`; multi-page documents cut per page or once at the end |
| `OpenCashDrawer`, `CashDrawerPin` | `false`, 0 | `ESC p` pulse on pin 2 (0) or pin 5 (1) before printing |
| `Copies` | 1 | Copies of the document (1–10), each with its feed and cut; the drawer opens once. Pages are rasterized once and the bytes repeated |
| TCP: `Host`, `Port`, `ConnectTimeout`, `SendTimeout`, `StatusTimeout`, `NoDelay` | –, 9100, 5 s, 30 s, 2 s, `true` | Refused connections and timeouts surface as `EscPosPrinterException` (with host and port); cancellation as `OperationCanceledException` |

`EscPosControl` builds stand-alone commands (`OpenDrawer(pin)`, `Feed`, `Cut`, `Initialize`) and `transport.OpenDrawerAsync()` opens the cash drawer without printing (change, refunds). `EscPosPrinterPolicy.IsPrivateAddress(host, port)` is the address filter the Viewer and the Designer apply to client-chosen printers: private, loopback and link-local IP literals only.

`EscPosTcpPrinter.QueryStatusAsync()` asks the printer `DLE EOT 1/2/4` and returns an `EscPosPrinterStatus` (`Online`, `CoverOpen`, `PaperEnd`, `PaperNearEnd`, `Error`, `ReadyToPrint`, and a stable `Code`: `ready` / `offline` / `cover-open` / `paper-end` / `error`), so a POS can say "out of paper" instead of sending a ticket that never comes out. It throws `EscPosPrinterException` when the printer (or its network adapter) does not answer within `StatusTimeout`. Verified against a real Epson-compatible 80 mm printer: the ticket below printed exactly like the PDF, and the status query answered online / cover closed / paper OK.

The sample receipt (`invoice-paperoll.yaml`, 80 mm, 297 pt tall) renders in **2.2 ms** on one thread and **2 500 tickets/s** on 8 threads (60 KB of raster), on a par with the PDF of the same layout; `dotnet run --project samples/TemplateSample` writes it as `invoice-paperoll.escpos`. Fonts resolve through the same `SkiaFonts` as every other renderer, so a host without fonts fails loudly instead of printing blank paper (register `LiberationFonts` or your own). This package targets Epson-compatible ESC/POS; Star printers in Star Line Mode speak a different command set.

## 📝 YAML template syntax

### Minimal skeleton

```yaml
name: MyReport
title: "Report {{ $.title }}"
fileName: "report-{{ $.id }}"      # optional, supports template strings

page:
  size: Letter                       # Letter | Legal | A3-A6 | B4-B5 | Tabloid | custom
  orientation: Portrait              # Portrait | Landscape
  margins:                           # all | horizontal + vertical | left/top/right/bottom
    horizontal: 1.5cm
    vertical: 1.8cm

culture: en-US                       # culture for number/date formatting

styles:                              # or `theme: <name>` — see "Styles and themes" below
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
        content: "{{ $.title }}"
        style: Title
```

### Available elements

| Type | Key fields |
|---|---|
| `text` | `content` (template), `style`, `wordWrap`, `autoHeight` |
| `line` | `orientation` (horizontal/vertical), `color`, `thickness` |
| `rectangle` | `fill`, `borderLine: { thickness, color }`, `cornerRadius`, `roundedCorners` |
| `table` | `rows` (JSON Path), `columns[]`, `headerStyle`, `rowStyle`, `alternateRowStyle`, `headerHeight`, `rowHeight`, `headerMode`, `groupBy`, `groupHeader`, `groupFooter`, `groups`, `summary`, `headerRule`, `rowSeparator`, `rowStyleBinding`, `rowStyleMap`, `fullRowBackground`, `outerBorder`, `cornerRadius`, `suppressAdvance`, `minRowsBeforeBreak` |
| `image` | `source` (file path, `data:image/png;base64,...` or template such as `{{ $.logo }}`), `fit` (contain/fill). PNG/JPEG/GIF/WebP/ICO; SVG with `NetReporter.Images.Svg` |
| `barcode` | `value` (template), `format` (qr/code128/code39/ean13), `barcodeForeground`, `barcodeBackground` |
| `chart` | `chartType`, `rows`, `category`, `series[]`, `title`, `legend`, `showValues`, `showPercent`, `stacked`, `valueFormat`, `axisMin`/`axisMax`, `palette`, `innerRadius`, `lineWidth`, `showGrid`, `showMarkers`, `fill`, `borderLine` — see [Charts](#-charts) |

Every element also accepts `bounds: { x, y, width, height }`, an optional `style` (a name, or a template that returns a name — see [dynamic styles](#dynamic-styles)) and an optional `visible:` condition.

### Styles and themes

| Style property | Values |
|---|---|
| `basedOn` | Name of the parent style (inheritance chain, max 16 levels, cycles rejected) |
| `fontFamily`, `fontSize` | Font name, size in pt |
| `bold`, `italic` | `true` / `false` |
| `foreground`, `background` | Hex color (`"#0F172A"`) |
| `align` / `vAlign` | `left` · `center` · `right` · `justify` / `top` · `center` · `bottom` |
| `padding` | Same shape as page margins (`all`, `horizontal`/`vertical`, or per side) |
| `border` | `all`, `horizontalEdges`, or `top`/`bottom`/`left`/`right`, each `{ thickness, color }` |
| `format` | .NET format string applied to values (`N2`, `C`, `yyyy-MM-dd`, …) |

Instead of inline `styles`, a template can reference a shared theme with `theme: Corporate`. Themes are `StyleSheet`s passed in at bind time — an unknown theme name throws:

```csharp
var report = template.Bind(json, new Dictionary<string, StyleSheet> { ["Corporate"] = corporateStyles });
```

If a template has neither `styles` nor `theme`, `StyleSheet.Minimal` is used.

### Band properties

| Property | Effect |
|---|---|
| `height` | Reserved minimum height (pt) |
| `autoHeight: true` | Band grows to fit its content (max with `height`) |
| `keepTogether: true` | If the band doesn't fit on the current page, page break before emitting. The height is **measured with a dry-run layout** (auto-height text and tables included), so it also works on **Detail bands with tables**. A band taller than a whole page is emitted normally (no empty page). |
| `visible` | Condition (expression); when false the band is skipped. Page header/footer conditions can use `pageNumber` / `totalPages`. |
| `printOnFirstPage` / `printOnLastPage` | Page header/footer: set to `false` to skip the first / last page |

Detail bands **without** tables never split: their elements are positioned relative to the band top, so a band that doesn't fit moves whole to the next page, with or without `keepTogether`.

```yaml
- kind: Detail
  height: 0
  autoHeight: true
  keepTogether: true              # the whole card (header + table + total) moves as one block
  elements:
    - { type: rectangle, bounds: { x: 0, y: 0, width: 527, height: 30 }, fill: "#4338CA", cornerRadius: 8, roundedCorners: top }
    - { type: text, bounds: { x: 10, y: 9, width: 360, height: 14 }, content: "{{ $.clients[0].name }}" }
    - type: table
      bounds: { x: 0, y: 30, width: 527, height: 0 }   # y = offset below the card header
      rows: "$.clients[0].services"
      columns: [...]
```

### Table with columns

```yaml
- type: table
  bounds: { x: 0, y: 0, width: 527, height: 0 }
  rows: "$.lines"
  headerStyle: TableHeader
  rowStyle: TableRow
  alternateRowStyle: TableRowAlt
  headerMode: RepeatOnPageBreak       # PrintOnce | RepeatOnPageBreak
  headerHeight: 22
  rowHeight: 18
  columns:
    - { header: "Code",        binding: "$.code",                 width: 70,  align: left }
    - { header: "Description", binding: "$.description",          width: 197, align: left }
    - { header: "Qty",         binding: "$.quantity",             width: 50,  align: right }
    - { header: "Price",       binding: "$.price",                width: 75,  format: "N2", align: right }
    - { header: "Total",       binding: "= $.quantity * $.price", width: 75,  format: "N2", align: right, style: Mono }
    - { header: "Tax",         binding: "= $.quantity * $.price * $$.taxRate", width: 60, format: "N2", align: right }
```

A column's optional `style` is merged over the row style (e.g. a monospaced font for codes or amounts). With `wordWrap: true` a column wraps its text and the row grows to fit, instead of clipping (also on `groupHeader`). A `binding` that starts with `=` is an [expression](#-expressions-dsl) evaluated per row: `$` is the row, `$$` is the data root.

The table starts at the current flow position plus `bounds.y` — use it to leave room for a title above the table inside the same band.

### Table styling

```yaml
- type: table
  rows: "$.accounts"
  headerRule:   { thickness: 1,    color: "#0F172A" }   # one full-width rule under the header, no cell boxes
  rowSeparator: { thickness: 0.25, color: "#CBD5E1" }   # hairline under every data row ("lined ledger")
  outerBorder:  { thickness: 0.5,  color: "#94A3B8" }   # border around the whole table (per page segment)
  cornerRadius: 6                                       # rounds the outer border into a "card"

  rowStyleBinding: "$.kind"                             # typed rows: pick a style per row… (also "= expr")
  rowStyleMap:                                          # …from this map (unknown keys fall back to rowStyle)
    section:  SectionRow
    subtotal: SubtotalRow
    total:    TotalRow
  fullRowBackground: true                               # paint styled row backgrounds edge to edge (no cell seams)

  suppressAdvance: true                                 # don't move the band cursor: the next table starts at the same Y
  minRowsBeforeBreak: 2                                 # orphan control: rows that must fit under the header (default 2, 0 = off)
  columns: [...]
```

`suppressAdvance` enables side-by-side tables (e.g. a T-account balance sheet): give each table its own `bounds.x`/`width`. The band's auto-height still grows to contain it, but a suppressed table must fit on one page — it does not drive pagination.

`minRowsBeforeBreak` is orphan control for tables that page by row. If the header plus that many rows (and the first group headers) don't fit in what is left of the page, the table starts on the next page instead of leaving a lone header at the bottom. Inside a detail band, the elements placed above the first table, such as the section title, move with it. A table with that many rows or fewer is kept whole together with its `summary`. A table that already starts at the top of a page never moves. The default is 2; `0` restores the old behavior. `samples/TemplateSample/orphan-control.yaml` shows both cases and is also rendered with the check off (`orphan-control-off.pdf`) for comparison.

### Rounded rectangles

```yaml
- type: rectangle
  bounds: { x: 0, y: 0, width: 527, height: 40 }
  fill: "#F1F5F9"
  borderLine: { thickness: 0.5, color: "#CBD5E1" }
  cornerRadius: 8
  roundedCorners: top            # all (default) | none | top | bottom | left | right
                                 # or a comma list: topLeft, topRight, bottomRight, bottomLeft
```

Rounding only the `top` corners of one band and the `bottom` corners of the next makes stacked bands read as a single card. Rounded corners are drawn in PDF, SVG and HTML.

### Images and barcodes

```yaml
# Embedded image — local path or inline data URI
- type: image
  bounds: { x: 0, y: 0, width: 120, height: 60 }
  source: "logo.png"                            # or: data:image/png;base64,... ("logo.svg" needs NetReporter.Images.Svg)
  fit: contain                                  # contain | fill

# Vector QR code (also: code128, code39, ean13)
- type: barcode
  bounds: { x: 0, y: 0, width: 90, height: 90 }
  value: "{{ $.cai }}"                          # template string evaluated
  format: qr
  barcodeForeground: "#0F172A"
  barcodeBackground: "#FFFFFF"
```

An image `source` can also be a template string (`"{{ $.logo }}"`). If it resolves to empty, to a file that doesn't exist or to a malformed data URI, the element is skipped instead of failing the report — handy for optional white-label logos.

Barcodes are emitted as N `DrawRectangleCommand`s (one per dark module) — fully **vector**, scaling perfectly in PDF/SVG/HTML at any zoom. Requires `NetReporter.Barcodes` reference and passing `ZXingBarcodeGenerator.Instance` to the `LayoutEngine` ctor:

```csharp
var layout = new LayoutEngine(SkiaTextMeasurer.Instance, ZXingBarcodeGenerator.Instance)
                 .Layout(report);
```

The Designer already wires this up — barcodes work out-of-the-box in preview/export.

### Grouped tables (multi-level)

`groups:` groups consecutive rows level by level (index 0 = outermost). Each level has its own header and footer; `summary:` adds a grand-total row after all groups:

```yaml
- type: table
  rows: "$.sales"                                    # rows must come sorted by region, then category
  columns:
    - { header: "Product", binding: "$.product",              width: 207 }
    - { header: "Units",   binding: "$.units",                width: 70, format: "N0", align: right }
    - { header: "Price",   binding: "$.price",                width: 80, format: "N2", align: right }
    - { header: "Total",   binding: "= $.units * $.price",    width: 95, format: "N2", align: right }
    - { header: "Margin",  binding: "$.margin",               width: 75, format: "N1", align: right }

  groups:
    - by: "$.region"                                 # JSON Path or "= expr"
      header: { height: 20, style: RegionHeader, content: "Region {{ #group }} · {{ #count }} products" }
      footer:
        height: 18
        style: RegionFooter
        cells:                                       # parallel to columns by index
          - { content: "Total {{ #group }}" }
          - { aggregate: sum, format: "N0", align: right }
          - null                                     # blank
          - { aggregate: sum, format: "N2", align: right }
          - { aggregate: avg, format: "N1", align: right }
    - by: "$.category"
      header: { height: 17, style: CategoryHeader, content: "{{ group(0) }} › {{ #group }} ({{ #count }})" }
      footer:
        height: 16
        cells: [ { content: "Subtotal {{ #group }}" }, { aggregate: sum }, { aggregate: min, format: "N2" }, { aggregate: sum, format: "N2" }, { aggregate: max } ]

  summary:                                           # grand total over ALL rows (default style: TableSummary)
    height: 22
    cells: [ { content: "GRAND TOTAL · {{ #count }} lines" }, { aggregate: sum, format: "N0" }, null, { aggregate: sum, format: "N2" } ]
```

- Aggregates: `sum` · `count` · `avg` · `min` · `max`. Each footer cell aggregates the **same column's binding** (including computed `= expr` columns) over the rows of its own group. Numeric conversion is safe across `int`/`long`/`decimal`/`double`/`float`/parseable strings.
- In headers and footers: `{{ #group }}` = key of the current level, `{{ #count }}` = rows in the group, `{{ group(0) }}` = key of the outer level (`group(1)`, … for deeper ones). In `summary`, `#count` is the total row count.
- A group header is kept with its first row (never orphaned at the bottom of a page); the table header repeats on every page. The table itself only starts where its header and first rows fit (`minRowsBeforeBreak`, see above).
- In XLSX, each group's detail rows are grouped in the Excel **outline** (collapsible).
- The single-level shortcut from 1.0 still works: `groupBy` + `groupHeader` + `groupFooter`.

> **Limitation:** rows must come pre-sorted by the group keys — groups are consecutive runs, there's no internal sort.

### Template strings

| Placeholder | Resolves to |
|---|---|
| `{{ pageNumber }}` | Current page number |
| `{{ totalPages }}` | Total pages |
| `{{ rowIndex }}` | Row index (in table context) |
| `{{ $.path.to.field }}` | JSON Path value |
| `{{ $.path.to.field:N2 }}` | JSON Path value with a .NET format string (numbers and dates) |
| `{{ #group }}` | Current group key (in group header/footer context) |
| `{{ #count }}` | Number of rows in current group |
| `{{ any expression : format }}` | Result of an [expression](#-expressions-dsl), optionally formatted |

### Units

`pt`, `mm`, `cm`, `in` — the parser recognises them: `1.5cm`, `15mm`, `1in`, `42pt`.

---

## 🧮 Expressions (DSL)

Since 1.1 templates can carry logic, not just data. An expression is parsed **once** when the template loads (text → syntax tree → chain of delegates) and then evaluated per page/row without touching the text again — no reflection, no Roslyn, no arbitrary code: it is a closed language. Syntax errors fail at load time with the exact position (`DslSyntaxException`).

### Where expressions are allowed

| Place | Example |
|---|---|
| Any template string | `content: "Total: {{ sum($.lines[*].total) * 1.15 : N2 }}"` |
| Column / group / category / series binding (prefix `=`) | `binding: "= $.qty * $.price"` |
| `rowStyleBinding` | `rowStyleBinding: "= $.balance < 0 ? 'negative' : 'ok'"` |
| `visible:` on elements and bands (bare or in `{{ }}`) | `visible: "$.discount > 0"` |
| Dynamic `style:` (returns a style name) | `style: "{{ $.balance > 0 ? 'Due' : 'Paid' }}"` |

### Syntax

| Kind | Syntax |
|---|---|
| Literals | `12`, `3.5`, `'text'` or `"text"`, `true`, `false`, `null` |
| Paths | `$.client.name`, `$.lines[0].total`, `$.lines[-1].total` (last), `$.lines[*].total` (list), `$$.company` (always the data root — useful inside tables) |
| Context | `pageNumber`, `totalPages`, `rowIndex`, `rowNumber` (1-based), `#group`, `#count`, `#level` |
| Arithmetic | `+ - * / %` (decimal math; `+` concatenates when a side is text; division by zero → `null`) |
| Comparison | `== != < <= > >=` (numbers, dates and text; comparing with `null` is false) |
| Logic | `&&` / `and`, `\|\|` / `or`, `!` / `not`, `??` (null coalescing), `cond ? a : b` |
| Format suffix | `{{ expr : N2 }}` — the last top-level `:` (not part of a ternary) starts a .NET format string |

### Functions

| Group | Functions |
|---|---|
| Logic | `if(cond, a, b)` (lazy — only evaluates the chosen branch), `iif`, `coalesce(a, b, …)`, `isNull(x)`, `isEmpty(x)` |
| Text | `upper`, `lower`, `trim`, `len`, `substr(s, start[, len])`, `left(s, n)`, `right(s, n)`, `replace(s, a, b)`, `contains(s, x)`, `startsWith`, `endsWith`, `concat(…)`, `padLeft(s, n[, c])`, `padRight`, `join(list[, sep])` |
| Numbers | `round(x[, decimals])`, `floor`, `ceil`, `abs`, `min(…)`, `max(…)`, `number(x)` |
| Aggregates | `sum(list)`, `avg(list)`, `count(list)`, `min(list)`, `max(list)` — lists come from `[*]` paths |
| Dates | `date(x[, format])`, `now()`, `today()`, `year(d)`, `month(d)`, `day(d)`, `addDays(d, n)`, `addMonths(d, n)` |
| Formatting | `format(x, 'N2')`, `text(x)` |
| Groups | `group(n)` — key of group level *n* (0 = outermost) |

```yaml
content: "{{ upper($.client.name) }} · account {{ padLeft($.client.number, 10, '0') }}"
content: "{{ $.balance > 0 ? 'Minimum payment L ' + format(max($.balance * 0.05, 250), 'N2') : 'Nothing due' }}"
content: "Due date: {{ format(addDays($.cutoff, 20), 'dd/MM/yyyy') }}"
content: "{{ count($.clients[*].services[*]) }} services"          # nested wildcards flatten
```

Values are typed as `decimal` (numbers), `string`, `bool`, `DateTime`, lists or `null`; strings that look like numbers or ISO dates are converted when compared or formatted, so `format($.date, 'dd/MM')` works with JSON dates. Formatting uses the report `culture:`.

<a id="dynamic-styles"></a>**Dynamic styles:** a `style:` that contains `{{ }}` is evaluated at render time and must return a style name. If the result is empty or the style doesn't exist, the element falls back to `Default`.

**Conditional visibility:** `visible:` on an element or band hides it when the expression is falsy (`null`, `false`, `0`, `""`, empty list). Hidden elements take no space in auto-height bands.

From C#, the same engine is available directly:

```csharp
var expr = DslExpression.Parse("$.qty * $.price * (1 - $$.discount / 100)");
object? value = expr.Evaluate(context, row, root);                // decimal
var binding = BindingFactory.Create("= $.qty * $.price", root);  // IDataBinding<JsonElement, object?>
```

---

## 📈 Charts

![Charts in the sales-dashboard sample: soft color scheme, rounded bars and rounded chart cards](docs/images/sales-dashboard.png)

A `chart` element reads its rows with a JSON Path, takes one category per row and one value per series:

```yaml
- type: chart
  chartType: bar                  # bar | horizontalBar | line | area | pie | donut
  bounds: { x: 0, y: 0, width: 527, height: 176 }
  style: ChartText                # font of labels, ticks and legend
  rows: "$.months"
  category: "$.month"             # path or "= expr"
  title: "Monthly sales {{ $.year }}"
  categoryLabel: "Month"          # header of the category column in XLSX (omitted = Category)
  legend: top                     # none | top | bottom | right (omitted = auto)
  valueFormat: "N0"
  showValues: false               # value labels on bars / points / slices
  stacked: false                  # bar, horizontalBar, area
  fill: "#FFFFFF"                 # chart background (optional)
  borderLine: { thickness: 0.5, color: "#E2E8F0" }
  cornerRadius: 8                 # rounded background / border (optional)
  barRadius: 3                    # bar, horizontalBar: rounded free end of each bar (optional)
  colorScheme: soft               # default | soft (optional)
  series:
    - { name: "{{ $.year }}",     value: "= $.sales / 1000" }   # no color: taken from the scheme
    - { name: "{{ $.year - 1 }}", value: "= $.previous / 1000", color: "#CBD5E1" }
```

| Type | Notes |
|---|---|
| `bar` | Vertical bars; several series are grouped side by side, or stacked with `stacked: true` |
| `horizontalBar` | Categories on the Y axis — best for long labels (regions, products) |
| `line` | One polyline per series with markers (`showMarkers`, `lineWidth`); a `null` value breaks the line |
| `area` | Filled area under each line (semi-transparent), stackable |
| `pie` / `donut` | Uses the first series; one slice per category; `showPercent: true` labels slices with percentages; `innerRadius` (0–0.9) sets the donut hole, which shows the total when `showValues` is on |

In XLSX a chart is exported as its data table: one column for the categories and one per series. The series columns take the series names; the category column takes `categoryLabel` (a template string, like `title`), or `Category` when it is omitted. Set it in a template that is not in English.

**Modern look (opt-in).** Three options give a chart a softer, more current style. All of them are off by default, so existing templates render exactly as before:

| Option | Effect |
|---|---|
| `cornerRadius` | Rounds the chart's background and border (`fill` / `borderLine`), e.g. to match rounded KPI cards |
| `barRadius` | `bar` / `horizontalBar`: rounds the free end of each bar — the top of a positive bar, the bottom of a negative one, the right end of a horizontal bar. In stacked bars only the outer segment is rounded. The radius is capped at half the bar's thickness and at its length |
| `colorScheme: soft` | Soft mid-tone palette (`ChartElement.SoftPalette`) for series — or slices — without an explicit color, with dark labels inside pie/donut slices and stacked bars (white does not read on light colors). An explicit `palette:` or series `color:` still wins |

These are plain draw commands with a radius (the same rounded rectangles as `rectangle` elements), so they cost nothing measurable and look the same in PDF, SVG, HTML and ESC/POS. From C#: `CornerRadius`, `BarRadius` and `ColorScheme = ChartColorScheme.Soft` on `ChartElement`. In the Designer they live in the chart drawer under **Appearance**.

Other options: `axisMin` / `axisMax` (by default the axis always includes zero and uses "nice" ticks), `palette: ["#…", …]` (colors by series — or by category for pie/donut), `showGrid`. Category labels that don't fit are thinned automatically so they never overlap, and value labels are kept inside the chart box.

Charts are laid out by the engine into vector primitives (`DrawRectangleCommand`, `DrawLineCommand`, `DrawTextCommand` and the new `DrawPathCommand`), so they look identical in PDF, SVG and HTML. The XLSX renderer, being semantic, exports each chart as its **data table** (category + one column per series, as a native Excel table) so you can chart it in Excel.

From C#:

```csharp
var (categories, series) = ChartElement.From(sales, s => s.Month,
    ("2025", s => (double?)s.Total), ("Target", s => (double?)s.Target));

var chart = new ChartElement
{
    Bounds = new Rect(0, 0, 500, 200),
    Kind = ChartKind.Line,
    Categories = categories,
    Series = series,
    Title = "Sales vs target"
};
```

---

## 🎨 Available renderers

### 📄 PDF — `NetReporter.Pdf`

Generates vector PDF with **SkiaSharp**'s PDF backend (`SKDocument`), drawing each page with the same `SkiaPagePainter` as the SVG renderer. Selectable text, native print quality, fonts embedded as subsets of the glyphs used. No third-party license required.

```csharp
byte[] pdf = new PdfRenderer().Render(renderList);

// Escape hatch: embed whole fonts (same look, ~200 KB more per font variant)
byte[] full = new PdfRenderer(new PdfRendererOptions { SubsetFonts = false }).Render(renderList);

// Servers rendering many small documents at once: share one subset per font across the whole process
byte[] fast = new PdfRenderer(new PdfRendererOptions { ShareFontSubsets = true }).Render(renderList);
```

`ShareFontSubsets` keeps, per font, a single subset with every glyph the process has used so far, instead of subsetting and creating a fresh typeface for each document. The first documents grow it (each of those costs the same as today); after that it stops changing, the per-document fixed cost disappears and Skia's glyph cache stays warm across documents, which is what matters when many threads generate invoices concurrently. The trade-off: the PDF embeds the glyphs any earlier document used (still a small subset, not the ~200 KB font), and its bytes depend on what the process rendered before. Off by default.

TrueType fonts (`.ttf` / `.ttc`) are subset, including those that carry small-size bitmaps next to their outlines (Calibri, Courier New; the bitmaps are dropped); CFF (`.otf`), variable and color fonts, bitmap-only fonts, and fonts whose license forbids subsetting, are embedded whole. An image that appears on several pages (a logo in a page header) is embedded once.

Rendering is safe to run from several threads at once, and it scales: fonts, decoded images and paints are cached per document (`SkiaPaintCache`), glyph advances come from a process-wide table (`GlyphAdvances`) and text is drawn as positioned glyph runs, so neither measuring nor placing text goes through Skia's global strike-cache lock.

### 🌐 HTML — `NetReporter.Html`

Emits self-contained HTML with CSS `@page` for print and screen styling with shadows and gaps between pages. Chart paths are written as inline `<svg>` elements.

```csharp
string html = new HtmlRenderer().Render(renderList, new HtmlRenderOptions
{
    Title = "Invoice",
    ShowScreenChrome = true,  // shadow/margin between pages on screen
    FullDocument = true,      // false → only the pages markup (fragment to embed)
    ShowZoomControls = false, // floating zoom bar (bottom-right), level persisted in localStorage
    InitialZoom = 1.0         // first-load zoom when ShowZoomControls = true
});
```

- 📱 Natively printable with Ctrl+P respecting page size (the zoom bar is hidden when printing)
- 🚀 Zero external dependencies (only `System.Net.WebUtility`)
- 🎨 Inline CSS, easy to embed in any page

### 🖼️ SVG — `NetReporter.Svg`

One SVG string per page, written directly from the `RenderList` with the same geometry and fonts as the PDF (`PageGeometry`, `SkiaFonts`, `GlyphAdvances`): every glyph carries its x position, so the browser keeps the layout even when it substitutes the font, and `font-family` names the requested family, the one actually used and the generic. Images embed their original bytes. No Skia canvas is involved, so rendering costs microseconds per text and scales linearly across threads. Used by the designer's live preview and by the viewer.

```csharp
IReadOnlyList<string> svgs = new SvgRenderer().Render(renderList);
```

### 📊 XLSX — `NetReporter.Xlsx`

**Semantic** renderer: it consumes the `ReportDefinition` directly (no `LayoutEngine`, no `RenderList`). `TextElement`s become cells, `TableElement<TRow>`s become real Excel ranges (filterable, sortable, banded). Decorative elements (Line / Rectangle / Barcode) are intentionally skipped — they have no equivalent in a spreadsheet.

```csharp
byte[] xlsx = new XlsxRenderer().Render(report, new XlsxRenderOptions
{
    WorksheetName = "Invoice",     // default: ReportDefinition.Name (truncated to 31 chars)
    EmitNativeTables = true,       // tables → Excel Tables (filters + sort + banded rows)
    FreezeTableHeaders = false,    // freeze pane below each table header
    ImageConverter = SkiaImages.Converter   // SVG / ICO → PNG (NetReporter.Svg); without it those images are skipped
});
```

- 📊 Tables emitted as **native Excel Tables** with filters, sort and banded rows
- 🗂️ Grouped tables: group headers/footers as rows, detail rows in the Excel **outline** (collapsible), `summary` row below
- 📈 Charts exported as their data table (category + series columns)
- 🎨 Per-cell styles (font, color, alignment) preserved from the `StyleSheet`, including dynamic styles and `visible:` conditions
- 📐 Page setup (paper size, orientation, margins) mapped to Excel page setup
- 🖼️ Embedded images preserved (sized in points → pixels @ 96dpi, `fit` honoured); one the workbook cannot hold is converted by `ImageConverter` or skipped — it never aborts the export
- 🌍 Per-report culture honored for number/date formatting

---

### 🧮 CSV — `NetReporter.Core`

**Data** export: the report's first table, without layout. Titles, charts and images are not data and are left out; a report without a table gives an empty file (`CsvRenderer.HasTable(report)` tells beforehand).

```csharp
byte[] csv = new NetReporter.Core.Export.CsvRenderer().Render(report, new CsvRenderOptions
{
    Delimiter = ';',               // default ','
    ByteOrderMark = true,          // so Excel opens accents correctly
    IncludeSummary = true,         // the table's summary row as the last line
});
```

---

### 🧾 ESC/POS — `NetReporter.EscPos`

Raster output for thermal receipt printers: the page is painted with the PDF's `SkiaPagePainter` into a 1-bit image at the printer's resolution and sent as `GS v 0` blocks, plus feed, cut and cash-drawer commands; `EscPosTcpPrinter` delivers it over TCP. Consumes `RenderList`, so it prints anything the PDF prints. See [ESC/POS thermal printers](#-escpos-thermal-printers-netreporterescpos).

```csharp
byte[] ticket = new EscPosRenderer(EscPosRendererOptions.ForRoll80()).Render(renderList);
await new EscPosTcpPrinter("192.168.1.50").SendAsync(ticket);
```

## 📐 Page sizes

### US / ANSI
`Letter` · `Legal` · `Tabloid` · `Executive` · `Statement`

### ISO A
`A3` · `A4` · `A5` · `A6`

### ISO B
`B4` · `B5`

### Roll paper (POS thermal printers)

`Roll80` (80 mm, 576 dots) · `Roll58` (58 mm, 384 dots) · `Roll(widthPt)`. These are **continuous**: there are no page breaks, the layout returns a single page and `RenderList.Page.Size.Height` is the final height (content + page footer + bottom margin). `PageHeader` and `PageFooter` print once, at the top and right after the content, so `{{ totalPages }}` is always `1`. The default side margins (4 mm on 80 mm, 5 mm on 58 mm) match the printers' unprintable strip, so the content width is exactly the printable area (72 mm / 48 mm). `orientation: landscape` is rejected on rolls.

```yaml
page:
  size: roll80          # or roll58, or `roll` + width: 200 (points)
  margins: { horizontal: 4mm, vertical: 4mm }
```

```csharp
PageSetup.Roll80                      // 226.77 pt wide, continuous
PageSetup.Roll(Units.Mm(76))          // any width, 4 mm margins
```

Print the result with [`NetReporter.EscPos`](#-escpos-thermal-printers-netreporterescpos), or export it to PDF/SVG/HTML like any other report (the page is as tall as the ticket).

### Custom (e.g. fixed-height POS receipt)

```yaml
page:
  size: custom
  width: 226.77        # 80mm in points
  height: 600
```

### Fluent transformations (C# API)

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
│ Project                             │ Tests │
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

**Coverage by area:**

- 🧠 **Core**: hex color parsing, PageSetup transformations, StyleSheet (inheritance + cycles + cache), BorderSet factories, **word-wrap algorithm**, **band auto-height**, **KeepTogether on report and detail bands (dry-run measurement)**, **nested groups + summary + min/max**, **group-header keep-with-next**, **multi-page tables with repeating PageHeader**, **table outer border / header rule / row separators / typed row styles**, **table `bounds.y` offset**, **rounded rectangles**, **charts (bar/line/area/pie/donut/horizontal, legend, labels inside bounds)**, **visible / dynamic style**, **page chrome with `totalPages`**.
- 📝 **Templates**: JSON Path, TemplateString (placeholders + literals + escape + `:format`), **expression DSL (operators, functions, errors with position, format splitting)**, **v1.1 YAML schema (charts, groups, visible, dynamic style, text flags, band flags)**, YamlReportRewriter (every mutation method, **multi-element moves/deletes, clipboard copy/paste, image/barcode/chart patches, series editor**), FileName resolution, `cornerRadius` / `roundedCorners` parsing.
- 🌐 **Html**: valid HTML, special-char escaping, fonts, alignments, lines, rectangles (incl. rounded corners), **paths as inline SVG**, multi-page, print CSS, fragment mode, opt-in zoom bar.
- 🖼️ **Svg**: the SVG writer (glyph positions equal to the advance table and to Skia's canvas painted by the PDF painter, alignment, clipping only on overflow, escaping, fallback runs, rounded-corner radii equal to `SKRoundRect`, image fit, `data:` vs URL images, cancellation), **font resolution that keeps the requested weight**, **per-character fallback runs**, **linear (unhinted) metrics**.
- 📄 **Pdf**: one PDF page per `RenderPage` with the page size, **lossless image embedding**, **TrueType subsetter** (glyph IDs and advances kept, composite glyphs, checksums, `.ttc` collections, CFF / license / truncated-font rejection), subset-font mapping.
- 📊 **Xlsx**: text → cells, tables → ranges, native Excel Tables, **nested groups with outline + summary**, **charts as data tables**, **dynamic styles**, page setup mapping, sheet-name sanitation, image embedding, per-culture formatting.
- ▦ **Barcodes**: QR finder patterns, Code 128 bar density, EAN-13 strict validation, edge cases (empty/null/throwing fallback).

The Designer (UI) has no automated tests; its 1.1 features were verified manually in Chrome (toolbox creation, pickers, multi-selection, marquee, group drag, align, copy/paste, resize, exports).

---

## ⚠️ Known limitations

| Feature | Status | Current workaround |
|---|---|---|
| **Subreports** | ❌ | Use several Detail bands / tables over different JSON paths |
| **One `ReportHeader` / `ReportFooter` / `PageHeader` / `PageFooter` per report** | ⚠️ | The layout engine uses the first band of each of those kinds and ignores the rest. Group the blocks into one band (use `autoHeight: true` so it grows); add as many `Detail` bands as you need |
| **Data-driven Detail bands** | ❌ | A Detail band is a static block; repeat data with tables (and groups) instead of repeating bands |
| **Unsorted grouping** | ⚠️ | Groups are consecutive runs: sort the rows by the group keys before binding |
| **Chart types** | ⚠️ | bar / horizontalBar / line / area / pie / donut. No scatter, combo or dual-axis charts; no axis titles (use a text element) |
| **Expression DSL** | ⚠️ | Closed set of functions — no user-defined functions, no filtering (`where`) inside lists |
| **Hidden elements in the Designer** | ⚠️ | An element whose `visible:` is false isn't drawn, so it can't be clicked: edit its YAML (or clear the condition) to bring it back |
| **Side-by-side tables across pages** | ⚠️ | A `suppressAdvance` table doesn't drive pagination — keep it to one page |
| **XLSX: lines / rectangles / barcodes** | ⚠️ | Decorative elements skipped on purpose — XLSX is semantic, not pixel-perfect |
| **XLSX: charts** | ⚠️ | Exported as data tables (ClosedXML has no chart API); insert an Excel chart over the table if needed |
| **PDF: CFF (`.otf`), variable and color fonts** | ⚠️ | Embedded whole instead of subset (larger PDFs); prefer TrueType (`.ttf`) fonts |
| **SVG images** | ⚠️ | Opt-in (`NetReporter.Images.Svg`) and drawn as a raster (300 dpi of the element's box, up to 2048 px), not as vectors. The check is strict on purpose and a rejected SVG is skipped: files saved by Illustrator with *Preserve Illustrator Editing Capabilities* (they declare DTD entities — export as plain SVG instead), SVG fonts, CSS variables and selectors beyond `element`, `.class`, `#id` and one descendant/child, references to an id that does not exist, turbulence / morphology / lighting filters, more than ~15 primitives in one filter, animations. Validate uploads with `SvgImages.Check`. The check bounds the amplifiers we know of (it is not a sandbox and gives no hard time limit): a document at the limits takes a few seconds (up to ~3 s measured on one core), once per document |
| **Native AOT: XLSX** | ⚠️ | ClosedXML reports one trim warning of its own when publishing (`IL2104` / `IL2090`). XLSX worked in every AOT test run; if you don't export XLSX, reference the individual packages instead of the `NetReporter` meta-package ([details](#-native-aot-and-trimming)) |

### Documented technical debt

1. **Approximate `EstimateTextMeasurer`** — `chars * fontSize * 0.55`. The real measurement happens in SkiaSharp at paint time. For layout that depends on real text metrics, pass `SkiaTextMeasurer.Instance` to the `LayoutEngine` (the Designer and samples do).
2. **YAML re-serialization drops comments** — the rewriter does parse → modify POCO → re-serialize. If you plan to hand-edit YAML with comments, do so after using the designer.

(The 1.0 debt item "reflection in `LayoutEngine.RenderTableElement`" is gone: tables now dispatch their row type through `ITableVisitor<T>`, in both the layout engine and the XLSX renderer.)

---

## ✅ Completed

- [x] **Phase 1** — IR → Layout → RenderList → PDF pipeline
- [x] **Phase 2.1** — YAML templates + JSON binding
- [x] **Phase 2.2** — HTML renderer
- [x] **Phase 2.3** — Visual designer with drag-and-drop
- [x] **Phase 2.4** — Resize handles + snap + nudge + undo/redo
- [x] **Phase 2.5** — Toolbox to create elements
- [x] **Phase 2.6** — Save/Load templates to disk
- [x] **Phase 2.7** — Full table support in the designer
- [x] **Phase 2.8** — Inline column editor + redistributive resize
- [x] **Phase 2.9** — Built-in samples + import file
- [x] **Phase 2.10** — `fileName` with template strings + sanitization
- [x] **Phase 3.1** — Real word wrap (`ITextMeasurer` + `SkiaTextMeasurer`)
- [x] **Phase 3.2** — Auto-height on bands and text elements
- [x] **Phase 3.3** — `KeepTogether` for atomic blocks
- [x] **Phase 3.4** — Grouped tables with subtotals (`groupBy` + headers/footers + sum/count/avg)
- [x] **Phase 4.1** — Embedded images (PNG/JPEG/GIF/WebP, file path or data URI)
- [x] **Phase 4.2** — Vector barcodes & QR codes (ZXing.Net opt-in)
- [x] **Phase 4.3** — Designer integrates 9 built-in samples (clientes, invoice-laser/paperoll, wrap-demo, grouped-invoice, invoice-with-qr, barcodes-demo, keep-together, **invoice-complete** flagship)
- [x] **Phase 4.4** — Semantic XLSX renderer (ClosedXML, native Excel Tables) + Designer ⭳ XLSX export
- [x] **Phase 4.5** — Designer preview zoom (25%–400%, fit-to-width, keyboard shortcuts, persisted)
- [x] **Phase 4.6** — Optional floating zoom bar in the HTML renderer
- [x] **Phase 4.7** — Templated image sources; missing images are skipped instead of failing the report
- [x] **Phase 4.8** — Table styling: outer border + corner radius, header rule, row separators, typed row styles, full-row backgrounds, per-column styles, side-by-side tables
- [x] **Phase 4.9** — Rounded rectangles with per-corner control (`cornerRadius` + `roundedCorners`)
- [x] **Phase 4.10** — NuGet packages + GitHub Actions publish workflow (tag-based versioning)
- [x] **Phase 5.1 (v1.1)** — Expression DSL: parser + compiled delegates, 40+ functions, `= expr` bindings, `visible:`, dynamic `style:`
- [x] **Phase 5.2 (v1.1)** — Multi-level grouping (`groups:`), `summary:` row, `min`/`max` aggregates, `group(n)`, Excel outline
- [x] **Phase 5.3 (v1.1)** — KeepTogether on DetailBand: layout engine refactor (`LayoutRun`), dry-run band measurement, table visitor replaces reflection
- [x] **Phase 5.4 (v1.1)** — Charts (bar / horizontalBar / line / area / pie / donut) + `DrawPathCommand` in SVG/PDF/HTML + XLSX data tables
- [x] **Phase 5.5 (v1.1)** — Designer multi-selection (Shift+click, marquee, Ctrl+A), group move/nudge/align, copy/cut/paste/duplicate
- [x] **Phase 5.6 (v1.1)** — Designer toolbox + pickers for image (upload), barcode and chart (series editor), `visible:` field, binding suggestions from `data.json`
- [x] **Samples (v1.1)** — `sales-dashboard`, `nested-groups`, `account-statement`, `contracts-keep-together`
- [x] **Phase 6.1 (v1.2)** — PDF renderer on SkiaSharp's PDF backend (QuestPDF removed), own TrueType subsetter, fallback fonts, style-preserving font resolution and linear metrics on Linux
- [x] **Phase 7 (v1.3)** — Fonts registered by the app (`SkiaFonts.RegisterFont*`), `NetReporter.Fonts.Liberation`, cancellation tokens
- [x] **Phase 8 (v1.4)** — `NetReporter.Viewer`, direct SVG writer, roll paper (`Roll80` / `Roll58`) + `NetReporter.EscPos`, Designer insert/draw tools, rulers, grid, smart guides, CodeMirror editors and ES/EN UI
- [x] **Phase 9 (v1.5)** — Chart look: rounded bars (`barRadius`), rounded chart cards (`cornerRadius`), soft color scheme (`colorScheme: soft`) + Designer appearance block
- [x] **Phase 10 (v1.6)** — Table orphan control (`minRowsBeforeBreak`) + `orphan-control` sample
- [x] **Phase 11 (v1.9)** — SVG images (`NetReporter.Images.Svg`) behind a safety check, image converter for XLSX, XLSX export that survives unreadable images
- [x] **Tests** — 935 passing tests across 11 projects

---

## 🛣️ Roadmap

Every item of the 1.0 roadmap shipped in **1.1.0**. Candidates for the next iteration:

- [ ] Subreports (a report embedded in a band, bound to a JSON sub-path)
- [ ] Data-driven Detail bands (repeat a free-form band once per JSON row)
- [ ] More chart types: scatter, combo (bar + line), secondary axis, axis titles
- [ ] DSL: list filtering and projection (`where`, `select`), user-registered functions from C#
- [ ] Designer: show hidden (`visible: false`) elements as ghosts so they stay selectable

---

## 📄 Licenses

| Component | License |
|---|---|
| **NetReporter** | MIT |
| **SkiaSharp** | MIT (Skia: BSD-3-Clause) |
| **YamlDotNet** | MIT |
| **ZXing.Net** | Apache 2.0 (only if `NetReporter.Barcodes` is referenced) |
| **ClosedXML** | MIT (only if `NetReporter.Xlsx` is referenced) |
| **HTMX** | BSD-2-Clause |
| **Alpine.js** | MIT |
| **Tailwind CSS** | MIT |
| **Liberation Fonts 2.1.5** | SIL OFL 1.1 — embedded in `NetReporter.Fonts.Liberation` only (license shipped as `LICENSE-Liberation.txt`) |
| **Svg.Skia 5.2.3** | MIT — only if `NetReporter.Images.Svg` is referenced. Brings Svg.Custom (MS-PL), ExCSS (MIT) and HarfBuzzSharp (MIT, with its native library) |
| **Lato** (test fixture only) | SIL OFL 1.1 — `tests/TestAssets/Fonts`, not shipped in any package |

---

## 📎 Internal references

- [`NetReporter-Prototype-Invoice.md`](NetReporter-Prototype-Invoice.md) — original prototype spec (~2000 lines, in Spanish). Historical only; the shipped engine has grown well past it.
- [`CLAUDE.md`](CLAUDE.md) — guide for Claude Code assistants working in this repo.

---

<div align="center">

**Built with .NET 10 · SkiaSharp · YamlDotNet · ZXing.Net · ClosedXML · HTMX · Alpine.js · Tailwind · CodeMirror**

</div>
