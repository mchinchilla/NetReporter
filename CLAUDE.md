# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Repository status

NetReporter is **in production use** as the reporting engine of an internal ERP. It started as a prototype (the original spec is preserved at `NetReporter-Prototype-Invoice.md` for historical context), but the codebase has grown well past that scope: multiple renderers, a visual web designer, XLSX/HTML/SVG outputs, embedded images, vector barcodes, grouped tables with subtotals, real word-wrap, etc. Treat this repo as a working library — most tasks are **incremental feature work or bug fixes against shipped code**, not "transcribe the spec".

The README is the most up-to-date reference (`README.md` / `README.es.md`). `NetReporter-Prototype-Invoice.md` only matters when investigating very early architectural decisions.

## Repository layout

```
src/
  NetReporter.Core/        IR, Primitives, Styles, Layout (LayoutEngine + ChartLayout), RenderList, ITextMeasurer
  NetReporter.Templates/   YAML loader/rewriter, JSON Path, template strings, expression DSL, fileName
  NetReporter.Pdf/         PdfRenderer (SKDocument), FontSubsetPlan + TrueTypeSubsetter
  NetReporter.Svg/         SvgRenderer → SvgPageWriter (own SVG writer), SkiaPagePainter (PDF), PageGeometry (shared), SkiaFonts, SkiaTextMeasurer
  NetReporter.Html/        HtmlRenderer (paginated HTML/CSS @page)
  NetReporter.Xlsx/        XlsxRenderer — semantic, consumes ReportDefinition directly
  NetReporter.Barcodes/    ZXing-based QR/Code128/Code39/EAN-13 (opt-in)
  NetReporter.Fonts.Liberation/  Liberation Sans/Serif/Mono embedded (SIL OFL); LiberationFonts.Register() (opt-in, not in the meta-package)
  NetReporter.Viewer/      ASP.NET Core viewer: MapNetReporterViewer endpoints + <netreporter-viewer> web component (Assets/viewer.js, embedded) (opt-in, not in the meta-package)
  NetReporter.EscPos/      EscPosRenderer (raster GS v 0 via SkiaPagePainter on a Gray8 bitmap) + EscPosTcpPrinter (port 9100) for 58/80 mm thermal printers (opt-in, not in the meta-package)
  NetReporter.Images.Svg/  SvgImages.Register()/Check + SvgInspector (safety check) + SvgRasterizer (Svg.Skia) — SVG images as rasters (opt-in, not in the meta-package)
  NetReporter/             Meta-package (no code) that references all of the above
tests/
  NetReporter.Core.Tests/  NetReporter.Templates.Tests/  NetReporter.Html.Tests/  NetReporter.Svg.Tests/
  NetReporter.Pdf.Tests/   NetReporter.Xlsx.Tests/       NetReporter.Barcodes.Tests/
  NetReporter.Viewer.Tests/ (TestServer)  NetReporter.EscPos.Tests/
  NetReporter.Viewer.Desktop.Tests/       NetReporter.Images.Svg.Tests/                   — 879 tests total
  TestAssets/Fonts/        Lato-Regular.ttf (SIL OFL) — font tests use it instead of system fonts (CI has almost none)
tools/
  NetReporter.Designer/    ASP.NET Core MVC + Alpine.js + HTMX + Tailwind (CDN)
samples/
  InvoiceSample/           Imperative C# API
  TemplateSample/          15 YAML templates exporting PDF + XLSX
  ViewerSample/            Minimal ERP hosting NetReporter.Viewer (http://localhost:5297)
```

Solution file is `NetReporter.slnx` (the newer XML format — not classic `.sln`).

## Toolchain

- **.NET 10** (`dotnet --version` → 10.0.103). Do not downgrade `<TargetFramework>`.
- All csproj files include: `<LangVersion>latest</LangVersion>`, `<Nullable>enable</Nullable>`, `<ImplicitUsings>enable</ImplicitUsings>`, `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`. Don't relax these to make a warning go away.
- There is no QuestPDF anymore (removed in 1.2 for licensing reasons). Don't add it back, and don't add another third-party PDF library: the PDF is written by SkiaSharp's own backend.

## Build / run / test

```bash
dotnet build
dotnet test                                                # 879 tests
dotnet run --project samples/InvoiceSample                 # → factura.pdf
dotnet run --project samples/TemplateSample                # → 16 PDF + 16 XLSX
dotnet run --project tools/NetReporter.Designer            # → http://localhost:5296
dotnet run --project samples/ViewerSample                  # → http://localhost:5297 (report viewer)
```

## Architecture — the non-negotiable invariants

The pipeline is **IR → LayoutEngine → RenderList → Renderer** (PDF/HTML/SVG). XLSX is the **semantic** exception: it consumes `ReportDefinition` directly, bypassing `LayoutEngine`/`RenderList`, because spreadsheet cells map to elements, not pixels.

1. **One geometry for SVG and PDF.** All positioning is done by `LayoutEngine`, which emits absolute `DrawText/DrawLine/DrawRectangle/…` commands. `SkiaPagePainter.Draw(SKCanvas, RenderPage)` paints them for the PDF (`SKDocument.CreatePdf` page canvas); `SvgPageWriter` writes them as SVG text directly. Both take text start/baseline/clip, image fit and rounded-corner radii from `PageGeometry`, and fonts/advances from `SkiaFonts`/`GlyphAdvances`, so they agree by construction (`SvgPageWriterTests` compares every glyph position with Skia's SVG canvas painted by the painter). **Never route SVG text through `SKSvgCanvas` again**: Skia's SVG device rebuilds the font's glyph→Unicode map per text under a global lock (7–37× slower than PDF, anti-scales with threads) and re-encodes images per page. Renderers never lay anything out.

2. **No reflection in hot paths.** Data binding is `IDataBinding<TRow,TValue>` wrapping a typed `Func<TRow,TValue>`. Expressions are `IExpression<T>` with `Func<IEvaluationContext,T>`. Never do `row.GetType()` or `PropertyInfo.GetValue`. Code that needs a table's row type dispatches through `ITableElement.Accept(ITableVisitor<T>)` (layout engine and XLSX emitter both do) — never `MakeGenericMethod`. The YAML expression DSL (`NetReporter.Templates/Expressions`) compiles text → delegate chain once at load; don't add runtime parsing or reflection to it.

3. **No CSS / Tailwind for the report itself.** Styling is the native `StyleSheet` with `StyleRef` (a struct for zero-alloc passing) and named styles resolved through `BasedOn` inheritance, capped at 16 levels with cycle detection and a `ConcurrentDictionary` cache. `ResolvedStyle` is what renderers see — no nullables. (Tailwind/Alpine/HTMX are only used inside the Designer's UI chrome — never inside report templates.)

4. **`TableElement<TRow>` is generic on purpose** so `IDataBinding<TRow,…>` stays typed and JIT-inlinable. Do not propose an `object`-typed version.

5. **`RenderCommand` is an `abstract record` with sealed subclasses** (`DrawTextCommand`, `DrawLineCommand`, `DrawRectangleCommand`, `DrawImageCommand`, `DrawPathCommand`). C# discriminated unions aren't a thing yet; use exhaustive pattern matching — a new command must be handled in `SkiaPagePainter` (covers SVG and PDF) and `HtmlRenderer`. Arcs/curves are discretized in the layout (e.g. `ChartLayout`), so renderers only need move/line/close.

6. **Multiple outputs from one IR.** A new renderer should consume `RenderList` (or `ReportDefinition` for semantic outputs). Never embed format-specific concepts (CSS classes, Excel cell refs, PDF objects) in the IR itself.

## Layout engine notes (v1.1)

- `LayoutEngine.Layout` runs a private `LayoutRun`: the current page (`PageBuilder`, always the same instance — `NewPage()` snapshots it into the list and resets it), the cursor and `maxY` are fields, not `ref` parameters. Anything can break a page; don't reintroduce the old "copy commands back into workingPage" pattern.
- `Measure(Action)` does a dry-run layout into a scratch page with no bottom limit; it powers KeepTogether (report/detail bands) and auto-height band measurement. Keep emission code side-effect free apart from `_page`/`_cursorY`/`_ctx` so measuring stays safe.
- Page headers and footers are emitted in pass 2 (`EmitPageChrome`) once `totalPages` is known.
- The engine uses only the **first** `ReportHeaderBand`, `ReportFooterBand`, `PageHeaderBand` and `PageFooterBand` (`OfType<>().FirstOrDefault()`); extra bands of those kinds are silently ignored, so sample templates group their blocks into one band each (all `DetailBand`s are emitted, in order).
- **Continuous pages** (`PageSetup.Continuous`, set by `Roll80`/`Roll58`/`Roll(width)`; YAML `page.size: roll80|roll58|roll`): `_maxY = double.MaxValue` so nothing ever breaks, the footer is placed at `_contentBottom`, and the returned `RenderList.Page` is the setup `with` the computed height (content + footer + bottom margin). Renderers, the Designer and the Viewer must take the page size from `RenderList.Page`, never from `ReportDefinition.Page` (nominal height 0 on rolls). The paginated path only pays a bool check; keep it that way.
- A table's `Bounds.Y` is an offset from the current flow position. Detail bands without tables move whole to the next page when they don't fit.
- Orphan control (`TableElement.MinRowsBeforeBreak`, default 2, YAML `minRowsBeforeBreak`): before a detail band whose first table pages by row, `TableLeadHeight` checks that the elements above the table plus `StartHeight` (header + first group headers + min rows, + summary when that is every row) fit, else `NewPage()`; `RenderTable` repeats the check for tables that start mid-page on their own. Never on an empty page, while measuring, or for `SuppressAdvance` tables.

## Renderers — when to consume what

| Renderer | Input | Drawing primitive | Notes |
|---|---|---|---|
| `PdfRenderer` | `RenderList` | `SkiaPagePainter` on `SKDocument` (Skia's PDF backend) | Vector, selectable text, fonts embedded as subsets |
| `HtmlRenderer` | `RenderList` | HTML/CSS `@page` | Self-contained, printable |
| `SvgRenderer` | `RenderList` | `SvgPageWriter` (own writer; `PageGeometry` + `SkiaFonts` + `GlyphAdvances`) | One SVG string per page; used by the Designer preview and the Viewer. No Skia canvas |
| `XlsxRenderer` | `ReportDefinition` (not RenderList) | ClosedXML | Semantic — text → cells, tables → native Excel Tables (grouped tables → outline), charts → data tables. Lines/rectangles/barcodes are intentionally skipped |
| `EscPosRenderer` | `RenderList` | `SkiaPagePainter` on a `Gray8` `SKBitmap` at printer dpi → 1-bit rows → `GS v 0` blocks | Thermal receipt printers. One `SkiaPaintCache` per document, pooled row buffer, threshold or Floyd–Steinberg; `EscPosPageFit` maps the page to `DotsPerLine` (Roll80/Roll58 margins = the unprintable strip, so `Auto` crops exactly them). All knobs live in `EscPosRendererOptions`, re-validated on every `Render` |

### Fonts (SVG / PDF / measurer) — keep these in sync

- `SvgPageWriter` keeps per-document state in `SvgWriterContext` (fonts/metrics via `SkiaPaintCache`, image header + base64 once per `byte[]`, pooled `StringBuilder`, optional `ImageHref` resolver used by the viewer to reference images by URL). Hot path per text: `ContainsGlyphs` + `GetGlyphs` (cmap) + `GlyphAdvances` + number formatting; no Skia drawing. A `clipPath` is emitted only when the text leaves `PageGeometry.TextClip`.
- `SkiaFonts` is the single source of truth: `Resolve(style)` picks the typeface and `SplitRuns` splits text into per-typeface runs when the font lacks a character (fallback font). `SkiaTextMeasurer`, `SkiaPagePainter` and `FontSubsetPlan` all go through it, so what is measured is what is drawn and embedded. Don't call `SKTypeface.FromFamilyName` directly elsewhere.
- Every `SKFont` that measures or draws must come from `SkiaFonts.CreateFont` (no hinting, linear metrics). Default `SKFont`s on Linux round advances to whole points (~5% wider text at small sizes); macOS is unaffected, so this only shows up in CI/Linux.
- `SkiaPagePainter` takes its `SKFont`s, decoded `SKImage`s and `SKPaint`s from a `SkiaPaintCache` that `PdfRenderer`/`SvgRenderer` create **once per document**. Don't `new SKFont`/`new SKPaint` per command inside the painter: every SkiaSharp object registers in a global handle dictionary under a lock. Sharing the `SKImage` instance across pages is also what makes Skia's PDF backend embed a repeated image (logo in a page header) once instead of once per page.
- **Parallel rendering is bounded by Skia's strike cache, which has a global lock.** `SKFont.MeasureText`, `SKFont.Metrics` and `canvas.DrawText(string, …)` all take it, and rendering 8 documents at once used to be slower than one at a time. Hot paths must not call them: measure through `SkiaFonts.Advances(typeface, size)` (`GlyphAdvances`, a process-wide per-glyph advance table that is bit-for-bit equal to `MeasureText` — a test guards this), read metrics from `SkiaPaintCache.Metrics` / the measurer's cached entry, and draw text as positioned `SKTextBlob` runs with explicit bounds (the painter does). `ContainsGlyphs`/`GetGlyphs` (cmap) and geometry calls scale fine. The remaining strike hit per text is inside Skia's PDF device and can't be avoided from here.
- Font subsetting is per document by default (`FontSubsetPlan`), so every document creates a fresh subset typeface whose Skia strike starts cold. `PdfRendererOptions.ShareFontSubsets` (opt-in) switches to `SharedFontSubsets`: one process-wide superset subset per typeface that grows when a new glyph appears (no seed range: seeding ASCII/Latin-1 inflated the embedded font — above all the bold variant — and what Skia deflates per document, costing more than it saved); replaced subsets are left to the GC because in-flight documents still reference them. Keep it opt-in — it makes PDF bytes depend on process history.
- `Resolve` uses `SKFontManager.MatchFamily` first because `FromFamilyName` on Linux returns the default font *in regular* for unknown families (bold lost). `MatchCharacter` returns null on Linux, hence the manual family scan in `FindFallback`.
- The SkiaSharp NuGet natives can't subset fonts (~200 KB embedded per variant). `TrueTypeSubsetter` zeroes unused glyphs while keeping glyph IDs, `cmap` and `hmtx`, so advances are identical; `FontSubsetPlan` verifies advances and falls back to the full font on any doubt. CFF/variable/color fonts and fonts whose `fsType` forbids subsetting are embedded whole.
- `PdfRenderer` must start from `SKDocumentPdfMetadata.Default`: a `new SKDocumentPdfMetadata()` leaves `EncodingQuality = 0` and Skia re-encodes images as minimum-quality JPEG (a test guards this).
- Linux hosts should have `fonts-liberation` (metric-compatible with Arial/Helvetica, Courier New, Times New Roman). Docker (`mcr.microsoft.com/dotnet/sdk:10.0` + `libfontconfig1`) is the quickest way to check Linux output.
- **Hosts without system fonts.** With `SkiaSharp.NativeAssets.Linux.NoDependencies` (no fontconfig) `SKFontManager.Default` is empty and returns typefaces with **0 glyphs instead of null** — that used to produce PDFs with no text and no error. Every system lookup in `SkiaFonts.Load` is wrapped in `Usable()` (null when `GlyphCount == 0`), and when nothing has glyphs `Load` throws `InvalidOperationException`; never return an empty typeface. Apps register fonts with `SkiaFonts.RegisterFont`/`RegisterFontDirectory` (or `LiberationFonts.Register()`); registered fonts are tried before the system at each level (family → metric equivalent → generic). Registering clears `Typefaces`/`Fallbacks` and bumps `SkiaFonts.Generation`, which `SkiaTextMeasurer` checks to drop its cache. fontconfig with **only** `fonts-liberation` also resolves no generics and no default font; `InstalledFamily` scans the installed families as a last resort. To reproduce, copy `runtimes/linux-x64/native/libSkiaSharp.so` from the NoDependencies package over the published one in Docker.
- Registered fonts are process-wide statics: tests that register go in the `RegisteredFontsCollection` (parallelization disabled) and call `SkiaFonts.ResetRegisteredFonts()` (internal) on dispose.

### Images — what decodes what

- `SkiaPaintCache.Image(data, mimeType, width, height)` is the one place a raster is obtained for PDF, per-page SVG and ESC/POS: Skia's codecs first, then the decoders registered with `SkiaImages.RegisterDecoder` (`ISkiaImageDecoder`), asked for a raster of `SkiaImages.RasterBox(width, height)` (300 dpi of the element's bounds, long side ≤ 2048 px). The result — **also a null** — is cached by array reference for the document, so a logo on every page is read once and a rejected one is not re-checked per page. `SvgWriterContext.Image` builds on it and encodes the PNG lazily, once.
- **An image nobody can read is skipped, never thrown**, in every renderer. XLSX (`EmitImage`) wraps ClosedXML's `AddPicture`, and converts through `XlsxRenderOptions.ImageConverter` (`IImageConverter`, Core; `SkiaImages.Converter` is the Skia one) what ClosedXML cannot read. `NetReporter.Xlsx` must not reference Skia: the viewer, Viewer.Desktop and the Designer pass the converter; direct callers pass it themselves.
- **SVG is untrusted input** (`NetReporter.Images.Svg`). `SvgInspector` is the security boundary: it walks the XML itself (DTD ignored, no resolver) and rejects before `Svg.Skia` sees the file — external references, active content, entities, and anything that amplifies (expanded element count, reference-path weight against the stack, filter primitives, CSS selectors/`var()`/nesting). It only validates and rejects; it never rewrites. The limits come from measurements of the reader on a 256 KB stack (`SvgImageSafetyTests.DeepestDocumentTheCheckAccepts_IsReadWithinASmallStack`): a stack overflow kills the process, so **don't raise `MaxPathWeight`, `MaxDepth` or the CSS limits without re-measuring**, and a new accepted construct needs a case in the rejected/accepted/heavy theories. `SvgRasterizer` turns off the reader's own loading (`SvgDocument.ResolveExternal*` are process-wide statics, set to `None`), JavaScript, SVG fonts and broken-image placeholders, and bridges `<text>` to `SkiaFonts` (the reader finds no fonts on a NoDependencies host).
- Inside `NetReporter.*` namespaces the identifier `Svg` binds to the `NetReporter.Svg` namespace: write `global::Svg.…` for the reader's types.
- **The viewer never serves or embeds an SVG**: `ViewerDocument.ImageContent` returns the decoded raster (PNG) or null → 404. An SVG served from the app's origin and opened directly can run script. HTML output is the exception by design (the bytes travel in a `data:` URI inside `<img>`, where the browser runs no script).
- Tests that register a decoder share process-wide state: `SvgCollection` / `RegisteredFontsCollection` (parallelization disabled), `SkiaImages.ResetDecoders()` (internal) on dispose.

When the user asks for a feature that "should also work in XLSX", remember XLSX is semantic: ask whether it has a meaningful cell-level analog before adding logic to the Xlsx renderer.

## Viewer (`NetReporter.Viewer`)

- `/open` resolves the report through the app's `IReportSource` (or delegate) and runs `LayoutEngine` **once**; the result (`ViewerDocument`: `ReportDefinition` + `RenderList` + lazily rendered SVG pages) lives in a private `MemoryCache` under a random token, bound to `User.Identity.Name`. Pages and exports must reuse it — never re-resolve or re-layout per page.
- **Host hooks (1.7).** The prefix is a `RoutePattern`: `BaseUrl` expands its parameters from the request's route values, so URLs stay under `/c/{tenant}/…`. The document key is `DocumentOwner(ctx)` (default `Identity.Name`) + U+001F + that base URL. `ReportRequest.Formats` narrows `options.Formats` per document (`ViewerDocument.Formats`, checked by the menu JSON and `ServeExport`); `ReportRequest.State` travels with the document to `OnExport`, which runs after rendering and before writing — a throwing hook is a 500 with no body (fail closed, it is meant for audits). ESC/POS `POST …/print` doesn't call it. `LanguageResolver` wins over `Language`; `HeadHtmlResolver` is appended to `HeadHtml`. All additive: hosts that set none of them behave as before. Tests: `ViewerHooksTests`.
- **CSV (1.8).** `NetReporter.Core.Export.CsvRenderer` exports the FIRST visible table of the definition (raw invariant values, summary last, BOM, OWASP formula escaping). The viewer offers `csv` only when `CsvRenderer.HasTable(report)` (narrowed at open into `ViewerDocument.Formats`); `ViewerFormats.All` includes `Csv`. Tests: `CsvRendererTests`, `ViewerEndpointTests.Csv_*`.
- `ViewerDocumentStore` has no `SizeLimit`: `MemoryCache` rejects entries over it *and* runs the eviction callback, which disposes the document. `Add` compacts to make room, then `Set` always stores; the eviction callback disposes the document's `SkiaPaintCache`.
- Each `ViewerDocument` owns one `SkiaPaintCache` (the per-document rule above), guarded by a lock because the browser fetches pages in parallel; SVG strings are not retained (a page with an image is hundreds of KB, and the browser caches it). `SvgRenderer.RenderPage(page, w, h, cache)` is internal and visible to the viewer for this.
- The client is one dependency-free ES module (`Assets/viewer.js`, shadow DOM, i18n es/en). It is a production UI inside the ERP: no CDN scripts, no Tailwind/Alpine. Pages load lazily via `IntersectionObserver`; a 404 on a page/export means the document expired and the component reopens it once.
- Pages are fetched as SVG text and inlined (`DOMParser` + `importNode`) inside the component's shadow DOM — not `<img>` — so images can be referenced by URL (`…/_doc/{token}/images/{n}`, one per distinct `byte[]`, served by `ServeImage`) and text is selectable; far-away pages are unmounted again. Text uses the client's fonts but each glyph carries its x (documented). Print/download fetch the PDF/XLSX/HTML export as a blob.
- **ESC/POS in the viewer** (`ReportViewerOptions.EscPos`, `ViewerEscPosOptions`): `export/escpos` downloads the bytes; `POST /_doc/{token}/print` resolves the transport through `Printer(ctx, reportId, ct)` (null → 404 `no-printer`), queries `IEscPosStatusSource` when `CheckStatusBeforePrint` (not ready → 409 with `EscPosPrinterStatus.Code`), renders with `Renderer` and sends; `EscPosPrinterException` → 502 `unreachable`. Errors are JSON `{error: code}` with stable codes that `viewer.js` localizes (`printTicket()`, button hidden unless the open JSON carries `printer`). Never print on GET and keep the button disabled while the request runs: one click, one ticket.
- **Browser-configured printer** (`AllowClientSettings`, off by default): the component's ⚙ dialog stores host/port/paper/cut/feed/drawer/dithering in `localStorage` (`netreporter.viewer.escpos`) and sends them as the JSON body of `print` and `printer-status`. The server only honours them when the flag is on **and** `IsPrinterAllowed(host, port)` accepts the target (default: private/loopback/link-local IP literals only, see `DefaultIsPrinterAllowed`) → otherwise 403 `printer-not-allowed`. This is the SSRF boundary: never let a client pick arbitrary hosts without that predicate; the policy itself lives in `EscPosPrinterPolicy.IsPrivateAddress` (EscPos package) so the Designer applies the same one. `print` answers 200 `{ok, bytes, copies, paperNearEnd}` (the client shows a near-end notice); `POST …/drawer` opens the cash drawer (`EscPosControl.OpenDrawer`) through the same printer resolution; `Copies` repeats the rasterized bytes per copy. `TransportFactory` builds the `EscPosTcpPrinter` (tests substitute a fake); `RendererFor` clones `Renderer` and applies the client's paper/cut/drawer/dithering. The open JSON carries `printerSettings`, `printerStatus` and `serverPrinter` so the client knows which path applies.
- No browser tests: verify UI changes manually with `samples/ViewerSample` (`NETREPORTER_PRINTER=host[:port]` enables the ticket button there).

## Templates and Designer

- `NetReporter.Templates` parses YAML into `ReportDefinition` and supports JSON Path bindings (`$.client.name`), template strings (`{{ pageNumber }}`, `{{ $.title }}`, `{{ #group }}`, any DSL expression `{{ $.a * 2 : N2 }}`), `= expr` bindings (`BindingFactory`), `visible:` conditions, dynamic `style: "{{ … }}"`, and templated `fileName`/`title` resolved at bind time. Simple `$.path` placeholders keep a fast path that prints raw JSON text — keep that output stable.
- `YamlReportRewriter` does parse → modify POCO → re-serialize. **This drops comments**. If you change rewriter behavior, extend `YamlReportRewriterTests` (single-element methods) and `YamlReportRewriterMultiTests` (multi-element moves/deletes, clipboard copy/paste, image/barcode/chart patches, `UpdateSeries`). New schema fields must be nullable so `OmitNull` serialization doesn't add defaults to users' YAML.
- The Designer renders the **SVG** preview live via HTMX, with Alpine.js for state. Drag/resize/create operations POST back to mutation endpoints (`/Home/MoveMany`, `/Home/Update`, `/Home/Add`, `/Home/DeleteMany`, `/Home/Copy`, `/Home/Paste`, `/Home/UpdateSeries`, etc.) which call into `YamlReportRewriter`.
- Overlays carry two sets of coordinates: `data-x/y/w/h` = rendered bbox in page points (for hit-testing and visual feedback) and `data-bx/by/bw/bh` = the YAML bounds (band-relative). Anything that writes bounds back to YAML must apply deltas to the `b*` values (`yamlBounds(ds)`), never write page coordinates.
- **Creating elements.** Everything goes through `createAt(kind, clientX, clientY, size?, snap)`: it picks the band with `nearestDropzone` (exact hit, else the nearest band of the page under the pointer; null only >48px away from any page → toast), clamps x/y into the content width and the band, and POSTs `/Home/Add` (`Width`/`Height` only when the user drew the size → `YamlReportRewriter.AddElement(…, width, height)`). Two entry points: drag from the toolbox (`creating`, `finishCreate`) and an **armed tool** (click on the tool → `armedTool`; a click or a drag on the page → `drawing`, `finishDrawing`; `Esc` disarms). `.band-dropzone`s are `display:none` unless the root has `creating-mode`, so hit-testing only works while `creating || armedTool || drawing`. The creation ghost uses `window.NR_DEFAULT_SIZES`, emitted by the view from `YamlReportRewriter.DefaultSize` — don't hard-code sizes in JS. Short notices go through `showToast(message)` (never `console.warn` as the only feedback).
- **ESC/POS from the Designer.** Exports and printing live in the **⭳ Exportar ▾** menu (`exportMenu`). `ExportEscPos`, `StatusEscPos` and `PrintEscPos` all take an `EscPosRequest` (yaml/json + Host/Port/Paper/Cut/FeedLines/OpenDrawer/DrawerPin/Dithering/Threshold) and build the renderer options with `BuildEscPosOptions` (paper `auto` → 58 mm profile when the page is ≤ 60 mm wide, else 80 mm). Printing queries the status first and answers `{ ok, bytes }` or `{ error: code, detail }` with the viewer's stable codes. The client keeps every setting in `localStorage` (`netreporter.designer.escpos`, see `defaultEscPosSettings`), edits a copy in the printer dialog (`printerDraft`, "Probar conexión" → `StatusEscPos`) and sends the same fields on download (`exportTo(action, extra)`) and print; without a host, "print" opens the dialog. Never hard-code a printer address.
- The properties drawer is a **flex column** to the right of the preview (`w-72 shrink-0`), not an absolutely positioned panel: floating over the page it covered the right-hand resize handles. The header badge shows `toolLabel(kind)` + `selectedLocation()` (band label + index); the raw path is only the tooltip.
- The YAML/JSON panes are CodeMirror 5 instances kept outside Alpine state (`EDITORS`, `EDITOR_STATE`); the `<textarea>`s stay the source for HTMX and exports (synced with `cm.save()`). Read/write editor text only through `getEditorText(key)` / `setEditorText(key, text)`, and put preview HTML in the DOM through `setPreviewHtml` (or HTMX) so the line map (`YamlSourceMap`, `[data-yaml-lines]`), error marker and element↔YAML highlight stay in sync.
- **Localization.** Every Designer UI string comes from `Resources/DesignerStrings.resx` (Spanish = neutral fallback) and `DesignerStrings.en.resx`, through `IStringLocalizer<DesignerStrings>`: `@L["Key"]` in views (server strings use `{0}` placeholders), `t('Key', { name })` in JS (the view emits the dictionary as `window.NR_I18N`; `{name}` placeholders), `_l[...]` in the controller and stores. Never add a hard-coded UI string; add a key to both resx files (`Key.Group` naming). `Program.cs` varies only the UI culture — the request culture stays invariant so form numbers keep `.` — and `/Home/SetLanguage` stores the cookie. The viewer has its own tables in `viewer.js` (`I18N` + `registerLanguage`/`globalThis.NetReporterViewerI18n`) and negotiates `lang` server-side in `NegotiateLanguage`.
- Selection state: `selection` (array of `{path, kind}`) + `selected` (primary element for the drawer). Re-render classes with `renderSelectionClasses()`; after any server response call `applyServerResponse` (it also re-applies zoom).
- The preview supports zoom (25%–400%) via `transform: scale(var(--zoom))` on `[data-preview-root]`, with an outer `[data-zoom-spacer]` reserving the post-scaled width/height so the parent's `overflow-auto` shows scroll correctly. CSS `zoom` was tried first but breaks layout: it makes the scaled content report a larger size to flexbox, which pushes the preview panel into the YAML editor / toolbox.
- Rulers, grid and smart guides work in page points from the overlays' `data-x/y/w/h` and the page metrics on `[data-preview-root]` (`data-margin-*`, `data-page-width/height`). Guides only adjust the drag delta; what is sent to the server is still a `MoveMany` delta. `SNAP` is the grid step.
- Mouse coords are compensated by `this.zoom` in drag/resize/create handlers — anything new that converts viewport-px to page-pt must do the same.
- The flex chain housing the preview (`<section class="flex-1 ...">` and `<div id="preview" class="flex-1 ...">`) needs **`min-w-0`** on each flex item. Without it, flexbox's default `min-width: auto` lets the scaled content grow the panel and invade the editor — `overflow-auto` is not enough by itself. If you add a new flex container in this chain, keep `min-w-0`.

## Packaging and release

- Every library under `src/` is a NuGet package (`NetReporter.*`) plus the `NetReporter` meta-package. Shared package metadata lives in `src/Directory.Build.props`; the root `Directory.Build.props` marks everything else `IsPackable=false`.
- The README embedded in the packages is `docs/nuget-readme.md`, not the GitHub README: nuget.org strips raw HTML (the centered `<div>` shows as text) and only renders images from trusted domains, so that file stays plain Markdown with absolute `raw.githubusercontent.com` URLs. Keep it in sync when the public API or install instructions change.
- Inter-package dependencies are pinned to the exact version (`[X.Y.Z]`) by `src/Directory.Build.targets` (rewrites `_ProjectReferencesWithVersions` after `_GetProjectReferenceVersions`), so consumers can't mix `NetReporter.*` versions. Third-party dependencies keep NuGet's default minimum range.
- Versions come from git tags, not from csproj files. `.github/workflows/publish.yml` runs on every push to `main`: it computes the next `vX.Y.Z` from the latest tag (patch by default, `[minor]` / `[major]` in a commit message bump those parts), builds, tests, packs, pushes to nuget.org through **Trusted Publishing** (`NuGet/login` exchanges the run's OIDC token for a temporary key; the policy on nuget.org trusts `mchinchilla/NetReporter` + `publish.yml`, so renaming the workflow file breaks publishing until the policy is updated; there is no long-lived API key secret), then tags the commit and creates a GitHub release. Changes under `**.md` / `docs/**` don't trigger it (`paths-ignore`). Local builds get version `1.0.0-local`.
- `NetReporter.Svg` references `SkiaSharp.NativeAssets.Linux` on purpose: the base `SkiaSharp` package only ships macOS/Windows natives for `net10.0`, and CI (and Linux consumers) need it.

## Scope discipline

- Known limitations are documented in the README "Known limitations" + "Roadmap" sections. Items marked roadmap-only (subreports, data-driven detail bands, more chart types, DSL `where`/user functions, etc.) are deliberately out of scope unless the user opens that work explicitly.
- Documented technical debt (approximate `EstimateTextMeasurer`, YAML rewriter dropping comments) is intentional — don't "fix" them as a side-quest. If a fix is needed, flag it and propose it.
- Output-affecting changes must be listed in the README "Behavior changes" section (EN + ES): this library renders production documents.
- New band kinds, new element types, or new renderers are **structural** changes — they touch IR, layout, and every renderer. Treat them as their own task with a clear scope, not as an addendum to a smaller change.

## When working in this repo

- Read the README before assuming a feature doesn't exist — the surface area is bigger than the original prototype scope.
- The samples in `samples/TemplateSample/*.yaml` are the best reference for YAML schema. `invoice-complete.yaml` exercises every Phase 1-4 feature.
- Tests live in `tests/`. There is no integration test for the Designer (it's a UI tool); manual smoke testing in the browser is expected for Designer changes.
