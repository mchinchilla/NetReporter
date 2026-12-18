using NetReporter.Core.Styles;
using NetReporter.Fonts.Liberation;
using NetReporter.Svg;
using SkiaSharp;

namespace NetReporter.Svg.Tests;

// SkiaFonts.Load against system font sources that can't be set up in this process. Same collection
// as the registration tests: Load also looks at the process-wide registered fonts, and those must
// be empty here.
[Collection(nameof(RegisteredFontsCollection))]
public sealed class SkiaFontsHostTests
{
    // The 12 Liberation faces, read from the package's resources without registering them: they
    // play the part of the fonts installed on the host.
    private static readonly SKTypeface[] Liberation = LoadLiberation();

    private static SKTypeface[] LoadLiberation()
    {
        var assembly = typeof(LiberationFonts).Assembly;
        return [.. assembly.GetManifestResourceNames()
            .Where(n => n.EndsWith(".ttf", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .Select(n => { using var s = assembly.GetManifestResourceStream(n)!; return SKTypeface.FromStream(s)!; })];
    }

    private static SKTypeface Face(string family, bool bold = false, bool italic = false) =>
        Liberation.Single(t => t.FamilyName == family && (t.FontWeight >= 600) == bold && (t.FontSlant != SKFontStyleSlant.Upright) == italic);

    /// <summary>
    /// A host that knows only the families in <paramref name="installed"/> (each one an alias of a
    /// Liberation family), resolves no generic name and has <paramref name="defaultFamily"/> as default.
    /// </summary>
    private static SkiaFonts.SystemFontSource Host(IReadOnlyDictionary<string, string> installed, string defaultFamily)
    {
        // The default face reports its real family name ("Liberation Sans" for the "Helvetica" alias),
        // and a real host knows that name too.
        var defaultReal = installed[defaultFamily];
        SKTypeface? Match(string family, SKFontStyle style) =>
            installed.TryGetValue(family, out var real) || (family == defaultReal && (real = defaultReal) is not null)
                ? Face(real, style.Weight >= 600, style.Slant != SKFontStyleSlant.Upright)
                : null;
        return new SkiaFonts.SystemFontSource(
            Match,
            () => installed.Keys,
            () => Match(defaultFamily, SKFontStyle.Normal),
            (family, style) => Match(family, style) ?? Match(defaultFamily, style));
    }

    // SkiaSharp.NativeAssets.Linux.NoDependencies with fonts-liberation in /usr/share/fonts: Skia
    // reads the directory itself, so it lists the three families, but without fontconfig nothing
    // maps "Arial" or "sans-serif" to them, and its default font is Liberation Mono.
    private static readonly SkiaFonts.SystemFontSource NoFontconfig = Host(
        new Dictionary<string, string>
        {
            ["Liberation Mono"] = "Liberation Mono",
            ["Liberation Sans"] = "Liberation Sans",
            ["Liberation Serif"] = "Liberation Serif"
        },
        "Liberation Mono");

    [Theory]
    [InlineData("Helvetica", "Liberation Sans")]
    [InlineData("Arial", "Liberation Sans")]
    [InlineData("sans-serif", "Liberation Sans")]
    [InlineData("Verdana", "Liberation Sans")]
    [InlineData("Calibri", "Liberation Sans")]
    [InlineData("Courier", "Liberation Mono")]
    [InlineData("Courier New", "Liberation Mono")]
    [InlineData("monospace", "Liberation Mono")]
    [InlineData("Consolas", "Liberation Mono")]
    [InlineData("Times", "Liberation Serif")]
    [InlineData("Times New Roman", "Liberation Serif")]
    [InlineData("serif", "Liberation Serif")]
    [InlineData("Georgia", "Liberation Serif")]
    public void Load_WithoutFontconfig_KeepsTheKindOfTypeface(string requested, string expected)
    {
        var typeface = SkiaFonts.Load(requested, FontWeight.Normal, FontStyleKind.Normal, NoFontconfig);

        Assert.Equal(expected, typeface.FamilyName);
    }

    [Fact]
    public void Load_WithoutFontconfig_KeepsWeightAndSlant()
    {
        var typeface = SkiaFonts.Load("Helvetica", FontWeight.Bold, FontStyleKind.Italic, NoFontconfig);

        Assert.Same(Face("Liberation Sans", bold: true, italic: true), typeface);
    }

    // macOS: the generic names resolve to nothing and the default font (Helvetica) is a sans-serif.
    // A sans-serif family that isn't installed still gets the default, as before; a monospace or
    // serif one gets a typeface of its own kind instead of Helvetica.
    private static readonly SkiaFonts.SystemFontSource MacLike = Host(
        new Dictionary<string, string>
        {
            ["Helvetica"] = "Liberation Sans",
            ["Arial"] = "Liberation Sans",
            ["Courier New"] = "Liberation Mono",
            ["Times New Roman"] = "Liberation Serif"
        },
        "Helvetica");

    [Theory]
    [InlineData("Verdana", "Helvetica")]
    [InlineData("sans-serif", "Helvetica")]
    [InlineData("Consolas", "Courier New")]
    [InlineData("monospace", "Courier New")]
    [InlineData("Georgia", "Times New Roman")]
    public void Load_DefaultFontOfAnotherKind_IsNotUsedWhileOneOfTheRightKindExists(string requested, string expectedAlias)
    {
        var typeface = SkiaFonts.Load(requested, FontWeight.Normal, FontStyleKind.Normal, MacLike);

        Assert.Same(MacLike.MatchFamily(expectedAlias, SKFontStyle.Normal), typeface);
    }

    [Fact]
    public void Load_OnlyAFontOfAnotherKindInstalled_StillUsesIt()
    {
        var onlyMono = Host(new Dictionary<string, string> { ["Liberation Mono"] = "Liberation Mono" }, "Liberation Mono");

        var typeface = SkiaFonts.Load("Helvetica", FontWeight.Normal, FontStyleKind.Normal, onlyMono);

        Assert.Equal("Liberation Mono", typeface.FamilyName);
    }
}
