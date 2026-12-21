using System.Text;
using NetReporter.Core.Primitives;
using NetReporter.Core.RenderList;
using NetReporter.Core.Styles;
using RlRenderList = NetReporter.Core.RenderList.RenderList;

namespace NetReporter.Pdf.Tests;

/// <summary>
/// The creation and modification dates of the PDF (1.13): a date the caller gives, always written in UTC, so the same
/// document gives the same bytes whatever the clock or the host's time zone says.
/// </summary>
public sealed class PdfDatesTests
{
    private static readonly ResolvedStyle Style = new(
        FontFamily: "Helvetica", FontSize: 10, Weight: FontWeight.Normal, Italic: FontStyleKind.Normal,
        Foreground: Color.Black, Background: Color.Transparent, TextAlign: Core.Styles.TextAlignment.Left,
        VerticalAlign: VerticalAlignment.Top, Padding: Thickness.Zero, Border: null, NumberFormat: null);

    private static RlRenderList Page() =>
        new(PageSetup.Letter, new[] { new RenderPage(1, new RenderCommand[] { new DrawTextCommand(new Rect(36, 36, 400, 14), "Factura 001", Style) }) });

    private static string Raw(byte[] pdf) => Encoding.Latin1.GetString(pdf);

    [Fact]
    public void The_Given_Date_Is_Written_As_Its_Instant_In_Utc()
    {
        // 9:00 in Honduras (UTC-06) is 15:00 UTC.
        var pdf = new PdfRenderer(new PdfRendererOptions { CreationDate = new DateTimeOffset(2027, 3, 1, 9, 0, 0, TimeSpan.FromHours(-6)) }).Render(Page());

        Assert.Contains("/CreationDate (D:20270301150000+00'00')", Raw(pdf));
        Assert.Contains("/ModDate (D:20270301150000+00'00')", Raw(pdf));
    }

    [Fact]
    public void The_Same_Document_With_The_Same_Date_Gives_The_Same_Bytes()
    {
        var options = new PdfRendererOptions { CreationDate = new DateTimeOffset(2027, 3, 1, 23, 30, 0, TimeSpan.FromHours(-6)) };

        var first = new PdfRenderer(options).Render(Page());
        var second = new PdfRenderer(options).Render(Page());

        Assert.Equal(first, second);
    }

    [Fact]
    public void Without_A_Date_It_Is_Now_From_The_Time_Provider_In_Utc()
    {
        var clock = new FixedClock(new DateTimeOffset(2027, 1, 2, 3, 4, 5, TimeSpan.Zero));

        var pdf = new PdfRenderer(new PdfRendererOptions { TimeProvider = clock }).Render(Page());

        Assert.Contains("/CreationDate (D:20270102030405+00'00')", Raw(pdf));
    }

    [Theory]
    // What SkiaSharp writes: the wall clock it was given and an offset computed as local hour minus UTC hour, with no
    // wrap at midnight (Tokyo at midnight comes out as -15).
    [InlineData("/CreationDate (D:20270301150000-15'00')\n/ModDate (D:20270301150000-15'00')>>")]
    [InlineData("/CreationDate (D:20270301150000+12'00')\n/ModDate (D:20270301150000+12'00')>>")]
    [InlineData("/CreationDate (D:20270301150000-06'00')\n/ModDate (D:20270301150000-06'00')>>")]
    public void The_Offset_Skia_Wrote_Becomes_Utc_Without_Moving_A_Byte(string written)
    {
        var bytes = Encoding.Latin1.GetBytes("%PDF-1.4\n1 0 obj\n<</Creator (NetReporter)\n" + written + "\nendobj\n");

        PdfDates.WriteUtcOffsets(bytes);

        Assert.Equal(
            "%PDF-1.4\n1 0 obj\n<</Creator (NetReporter)\n/CreationDate (D:20270301150000+00'00')\n/ModDate (D:20270301150000+00'00')>>\nendobj\n",
            Encoding.Latin1.GetString(bytes));
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
