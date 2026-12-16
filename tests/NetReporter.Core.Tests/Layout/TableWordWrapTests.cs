using NetReporter.Core.Bands;
using NetReporter.Core.DataBinding;
using NetReporter.Core.Definition;
using NetReporter.Core.Elements;
using NetReporter.Core.Expressions;
using NetReporter.Core.Layout;
using NetReporter.Core.Primitives;
using NetReporter.Core.RenderList;
using NetReporter.Core.Styles;

namespace NetReporter.Core.Tests.Layout;

/// <summary>
/// <see cref="TableColumn{TRow}.WordWrap"/> and <see cref="GroupHeader.WordWrap"/>: the text wraps by word instead
/// of being clipped and the row (or header) grows to fit, moving whole to the next page; text that fits on one line
/// is laid out exactly as without the flag.
/// </summary>
public sealed class TableWordWrapTests
{
    private sealed record Item(string Name, string Amount, string Cat = "A");

    // EstimateTextMeasurer: Helvetica 10 → 5.5 pt per character, 12 pt per line.
    private const string Long = "uno dos tres cuatro cinco seis siete ocho";

    private static readonly StyleSheet Styles = new StyleSheetBuilder()
        .Add("Default", s => s.FontFamily("Helvetica").FontSize(10))
        .Add("TableHeader", s => s.BasedOn("Default").Bold())
        .Add("TableRow", s => s.BasedOn("Default"))
        .Add("GroupHeader", s => s.BasedOn("Default").Bold())
        .Build();

    private static TableElement<Item> Table(IReadOnlyList<Item> rows, bool wrap, GroupHeader? header = null) => new()
    {
        Bounds = new Rect(0, 0, 200, 0),
        Rows = rows,
        Columns = new[]
        {
            new TableColumn<Item>("Name", Bind.From<Item, object?>(i => i.Name), 100) { WordWrap = wrap },
            new TableColumn<Item>("Amount", Bind.From<Item, object?>(i => i.Amount), 100, Align: TextAlignment.Right),
        },
        RowSeparator = new BorderLine(0.5, Color.Black),
        GroupBy = header is null ? null : Bind.From<Item, object?>(i => i.Cat),
        GroupHeader = header,
    };

    private static RenderList.RenderList Layout(TableElement<Item> table) => new LayoutEngine().Layout(new ReportDefinition
    {
        Name = "T",
        Page = PageSetup.Letter.WithMargins(new Thickness(20)),
        Styles = Styles,
        Bands = new Band[] { new DetailBand { Height = 0, AutoHeight = true, Elements = new ReportElement[] { table } } },
    });

    private static List<DrawTextCommand> Texts(RenderPage page) => page.Commands.OfType<DrawTextCommand>().ToList();

    [Fact]
    public void A_wrapped_cell_takes_its_lines_and_the_row_grows_to_fit()
    {
        var page = Layout(Table([new Item(Long, "10.00"), new Item("dos", "20.00")], wrap: true)).Pages.Single();
        var texts = Texts(page);
        var expected = EstimateTextMeasurer.Instance.WrapLines(Long, Styles.Resolve(new StyleRef("TableRow")), 100);
        Assert.Equal(3, expected.Count);

        // Each line on its own, 12 pt apart, from the top of the row (margin 20 + header 22).
        var lines = texts.Where(t => expected.Contains(t.Text)).ToList();
        Assert.Equal(expected, lines.Select(t => t.Text));
        Assert.Equal([42d, 54d, 66d], lines.Select(t => t.Bounds.Y));
        Assert.Equal("10.00", texts.Single(t => t.Text == "10.00").Text);
        Assert.Equal(42, texts.Single(t => t.Text == "10.00").Bounds.Y);

        // The row is 36 pt tall: its separator and the next row come after all its lines.
        var separators = page.Commands.OfType<DrawLineCommand>().Select(l => l.From.Y).ToList();
        Assert.Equal([78d, 96d], separators);
        Assert.Equal(78, texts.Single(t => t.Text == "dos").Bounds.Y);
    }

    [Fact]
    public void Text_that_fits_on_one_line_is_laid_out_as_without_wrap()
    {
        var rows = new[] { new Item("corto", "1.00"), new Item("otro", "2.00") };
        Assert.Equal(Layout(Table(rows, wrap: false)).Pages.Single().Commands, Layout(Table(rows, wrap: true)).Pages.Single().Commands);

        // Without the flag, long text is still one clipped command, and the row keeps its height.
        var clipped = Texts(Layout(Table([new Item(Long, "1.00")], wrap: false)).Pages.Single());
        Assert.Equal(18, clipped.Single(t => t.Text == Long).Bounds.Height);
    }

    [Fact]
    public void A_wrapped_group_header_grows_and_its_rows_follow_it()
    {
        var name = "Ron añejo Flor de Caña 12 años 750 ml edición especial";   // 54 bold characters: > 200 pt
        var header = new GroupHeader { Height = 16, Content = Expr.Of(ctx => ctx.GroupKey?.ToString() ?? ""), WordWrap = true };
        var page = Layout(Table([new Item("x", "1.00", name)], wrap: false, header)).Pages.Single();
        var expected = EstimateTextMeasurer.Instance.WrapLines(name, Styles.Resolve(new StyleRef("GroupHeader")), 200);
        Assert.Equal(2, expected.Count);
        var texts = Texts(page);

        // Two lines of 12 pt under the table header (margin 20 + header 22): the header is 24 pt, not 16.
        Assert.Equal([42d, 54d], texts.Where(t => expected.Contains(t.Text)).Select(t => t.Bounds.Y));
        Assert.Equal(66, texts.Single(t => t.Text == "x").Bounds.Y);

        // Off, the header keeps its height and clips.
        var off = Texts(Layout(Table([new Item("x", "1.00", name)], wrap: false, header with { WordWrap = false })).Pages.Single());
        Assert.Equal(16, off.Single(t => t.Text == name).Bounds.Height);
        Assert.Equal(58, off.Single(t => t.Text == "x").Bounds.Y);
    }

    [Fact]
    public void A_tall_row_that_does_not_fit_moves_whole_to_the_next_page()
    {
        // 752 pt usable: header 22 + 39 rows of 18 leave 28 pt, enough for a plain row but not for a 36 pt one.
        var rows = Enumerable.Range(0, 39).Select(i => new Item($"r{i}", "1.00")).Append(new Item(Long, "9.99")).ToList();
        var pages = Layout(Table(rows, wrap: true)).Pages;
        Assert.Equal(2, pages.Count);
        var lines = EstimateTextMeasurer.Instance.WrapLines(Long, Styles.Resolve(new StyleRef("TableRow")), 100);
        Assert.DoesNotContain(Texts(pages[0]), t => lines.Contains(t.Text) || t.Text == "9.99");
        Assert.Equal(lines, Texts(pages[1]).Where(t => lines.Contains(t.Text)).Select(t => t.Text));
    }
}
