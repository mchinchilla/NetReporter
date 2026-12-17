using System.Text.Json.Serialization;

namespace NetReporter.Viewer;

/// <summary>Printer and ticket settings a browser may send (JSON body) when <see cref="ViewerEscPosOptions.AllowClientSettings"/> is on.</summary>
internal sealed record ClientPrinterSettings(
    string? Host, int? Port, string? Paper, string? Cut, int? Feed, bool? Drawer, int? DrawerPin, string? Dithering, int? Threshold, int? Copies)
{
    public bool HasPrinter => !string.IsNullOrWhiteSpace(Host);
}

/// <summary>
/// Source-generated JSON metadata for what the viewer reads, so it needs no reflection (Native AOT /
/// trimming). Same options the reflection path used: case-insensitive names, numbers only as numbers.
/// The viewer's responses are written with <c>Utf8JsonWriter</c> and need no metadata.
/// </summary>
[JsonSourceGenerationOptions(PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(ClientPrinterSettings))]
internal sealed partial class ViewerJsonContext : JsonSerializerContext;
