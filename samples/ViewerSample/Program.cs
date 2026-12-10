// Minimal "ERP" showing NetReporter.Viewer:
//   /                         list of reports
//   /reports/{id}             full-page viewer (served by the package)
//   /embedded/{id}            the <netreporter-viewer> component inside the app's own layout
using System.Net;
using NetReporter.Core.Definition;
using NetReporter.Images.Svg;
using NetReporter.Templates;
using NetReporter.Viewer;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

// SVG images (opt-in package): without this an image element whose source is an SVG is skipped.
SvgImages.Register();

// id → (template, data). In a real ERP the data comes from the database, filtered by query parameters.
var dir = Path.Combine(AppContext.BaseDirectory, "Reports");
var reports = new Dictionary<string, (string Yaml, string Json)>(StringComparer.OrdinalIgnoreCase)
{
    ["clientes"] = ("report.yaml", "data.json"),
    ["factura"] = ("invoice-complete.yaml", "invoice-complete-data.json"),
    ["factura-pastel"] = ("invoice-complete-pastel.yaml", "invoice-complete-data.json"),
    ["ticket"] = ("invoice-paperoll.yaml", "invoice-data.json"),
    ["ticket-completo"] = ("ticket-complete.yaml", "invoice-data.json"),
    ["dashboard"] = ("sales-dashboard.yaml", "sales-dashboard-data.json"),
    ["grupos"] = ("nested-groups.yaml", "nested-groups-data.json"),
    ["estado-cuenta"] = ("account-statement.yaml", "account-statement-data.json"),
    ["contratos"] = ("contracts-keep-together.yaml", "contracts-data.json"),
    ["codigos"] = ("barcodes-demo.yaml", "barcodes-demo-data.json"),
};

// A company logo uploaded as SVG, the way an ERP passes it: a data: URI in the data, bound to an image
// element in the page header. The viewer shows it as a raster; the SVG itself is never served.
const string logoReportId = "logo-svg";
const string logoSvg = """
    <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 240 80" width="240" height="80">
      <defs><linearGradient id="g" x1="0" x2="1"><stop offset="0" stop-color="#2563eb"/><stop offset="1" stop-color="#7c3aed"/></linearGradient></defs>
      <rect x="4" y="12" width="56" height="56" rx="12" fill="url(#g)"/>
      <path d="M20 52 L32 28 L44 52 Z" fill="#fff"/>
      <text x="72" y="50" font-family="Arial, Helvetica, sans-serif" font-size="30" font-weight="bold" fill="#0f172a">Acme S.A.</text>
    </svg>
    """;
const string logoYaml = """
    name: LogoSvg
    title: "Logo SVG"
    page: { size: Letter }
    styles:
      Default: { fontFamily: Arial, fontSize: 10 }
      Title: { basedOn: Default, fontSize: 16, bold: true }
    bands:
      - kind: PageHeader
        height: 70
        elements:
          - type: image
            bounds: { x: 0, y: 0, width: 180, height: 60 }
            source: "{{ $.metadata.logoDataUri }}"
            fit: contain
          - type: text
            bounds: { x: 200, y: 20, width: 300, height: 20 }
            style: Title
            content: "{{ $.title }}"
      - kind: Detail
        height: 20
        elements:
          - type: text
            bounds: { x: 0, y: 0, width: 400, height: 14 }
            content: "The logo above is an SVG: PDF, XLSX and the ticket export carry it too."
    """;
var logoJson = System.Text.Json.JsonSerializer.Serialize(new
{
    title = "Report with an SVG logo",
    metadata = new { logoDataUri = "data:image/svg+xml;base64," + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(logoSvg)) },
});

app.MapNetReporterViewer("/reports", (request, _) =>
{
    if (request.ReportId.Equals(logoReportId, StringComparison.OrdinalIgnoreCase))
        return ValueTask.FromResult<ReportDefinition?>(YamlReportLoader.Parse(logoYaml).Bind(logoJson));
    if (!reports.TryGetValue(request.ReportId, out var r)) return ValueTask.FromResult<ReportDefinition?>(null);
    var template = YamlReportLoader.Parse(File.ReadAllText(Path.Combine(dir, r.Yaml)));
    return ValueTask.FromResult<ReportDefinition?>(template.Bind(File.ReadAllText(Path.Combine(dir, r.Json))));
}, options =>
{
    options.IncludeErrorDetails = app.Environment.IsDevelopment();
    // ESC/POS: the .escpos download is always offered. Each browser may configure its own printer in the
    // viewer's ⚙ dialog (AllowClientSettings; by default only private LAN addresses are accepted), and a
    // server-side printer can be set for everyone with NETREPORTER_PRINTER=host[:port]. A real ERP resolves
    // the printer per user/branch in options.EscPos.Printer.
    options.EscPos = new ViewerEscPosOptions { AllowClientSettings = true };
    if (Environment.GetEnvironmentVariable("NETREPORTER_PRINTER") is { Length: > 0 } printer)
    {
        var parts = printer.Split(':');
        options.EscPos.UseTcpPrinter(parts[0], parts.Length > 1 ? int.Parse(parts[1]) : 9100);
    }
});

app.MapGet("/", () => Results.Content(Page("NetReporter Viewer — demo", $"""
    <main class="list">
      <h1>Reportes</h1>
      <table>
        {string.Concat(reports.Keys.Append(logoReportId).Select(id => $"""
        <tr><td>{id}</td>
            <td><a href="/reports/{id}">Página completa</a></td>
            <td><a href="/embedded/{id}">Embebido</a></td></tr>
        """))}
      </table>
    </main>
    """), "text/html; charset=utf-8"));

app.MapGet("/embedded/{id}", (string id) => Results.Content(Page($"{id} — ERP", $"""
    <header class="erp"><a href="/">← Volver</a><strong>Mi ERP</strong><span>Reporte: {WebUtility.HtmlEncode(id)}</span></header>
    <netreporter-viewer src="/reports/{Uri.EscapeDataString(id)}/open" lang="es"></netreporter-viewer>
    <script type="module" src="/reports/_viewer/viewer.js"></script>
    """), "text/html; charset=utf-8"));

app.Run();

static string Page(string title, string body) => $$"""
    <!doctype html>
    <html lang="es"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
    <title>{{WebUtility.HtmlEncode(title)}}</title>
    <style>
      body { margin: 0; font-family: system-ui, sans-serif; height: 100vh; display: flex; flex-direction: column; }
      .list { padding: 24px; } td { padding: 4px 12px 4px 0; }
      .erp { display: flex; gap: 16px; align-items: center; padding: 10px 16px; background: #0f172a; color: #fff; }
      .erp a { color: #93c5fd; }
      netreporter-viewer { flex: 1; min-height: 0; }
    </style></head>
    <body>{{body}}</body></html>
    """;
