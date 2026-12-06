using JeInnovation.Web.Site.Theme;

namespace JeInnovation.Tests;

/// <summary>
///     The editor picks five colours and the palette mixes every other shade from them. Whatever they
///     pick, every token must be there, a blank or garbled field must fall back to sand rather than
///     an unstyled page, and no text may come out too pale to read.
/// </summary>
public class ColorPaletteTests
{
    /// <summary>
    ///     Picks to run the rules against: Skovgrøn, the design's other themes, and a few a hurried
    ///     editor might plausibly make.
    /// </summary>
    public static readonly TheoryData<string, string, string, string, string, string> Palettes = new()
    {
        { "skovgrøn", "#FFFFFF", "#0F1F1A", "#8BE6BC", "#F3F7F5", "#1E7A55" },
        { "dyb blå", "#FFFFFF", "#0B1A33", "#A9BEFF", "#F3F5FA", "#2F5BFF" },
        { "grafit og orange", "#FFFFFF", "#141414", "#FFB08A", "#F5F5F5", "#C2410C" },
        { "bordeaux", "#FFFFFF", "#1E1216", "#F6A9BA", "#F8F4F5", "#8C1D33" },
        { "sand", "#F6EFE6", "#2A241E", "#D9AE84", "#EFDFCB", "#74451A" },
        { "mint", "#F6F9F7", "#1E2924", "#8FCDAD", "#E3F3EA", "#2E6B52" },
        { "karamel", "#EADBC8", "#2A2320", "#B8885C", "#D9BF9F", "#55290A" },
        { "dueblaa", "#F5F8FA", "#1E2630", "#A9C2D4", "#E7F0F5", "#275168" },
        { "pale text and a bright link", "#FFFFFF", "#AAAAAA", "#FFC0CB", "#FFF0F5", "#FFAA00" },
        { "grey text on a strong accent", "#FFFFFF", "#777777", "#E07A5F", "#F4F1DE", "#81B29A" },
    };

    /// <summary>Every pair the design actually puts on screen.</summary>
    private static readonly (string Fg, string Bg)[] OnScreenPairs =
    [
        ("ink", "bg"), ("body", "bg"), ("muted", "bg"),
        ("ink", "tint"), ("body", "tint"), ("muted", "tint"),
        ("acc", "bg"), ("acc", "tint"),
        ("ink", "white"), ("white", "ink"),
        // The "Book et møde" pill and the badges: dark text on the light accent.
        ("ink", "acc2"),
        // The dark hero, the dark sections and the footer.
        ("white", "hero"), ("white", "deep"), ("acc2", "hero"), ("acc2", "deep"),
    ];

    private static ColorPalette Palette(string bg, string text, string accent, string surface, string link) =>
        ColorPalette.From(bg, text, accent, surface, link);

    [Theory]
    [MemberData(nameof(Palettes))]
    public void EveryPaletteDefinesEveryToken(string name, string bg, string text, string accent, string surface, string link) =>
        Assert.Equal(
            ColorPalette.TokenNames.OrderBy(n => n),
            Palette(bg, text, accent, surface, link).Tokens.Keys.OrderBy(n => n));

    [Theory]
    [MemberData(nameof(Palettes))]
    public void TextClearsWcagAa(string name, string bg, string text, string accent, string surface, string link)
    {
        var tokens = Palette(bg, text, accent, surface, link).Tokens;

        Assert.All(OnScreenPairs, pair =>
        {
            var ratio = Contrast.Ratio(tokens[pair.Fg], tokens[pair.Bg]);
            Assert.True(ratio >= 4.5, $"{name}: {pair.Fg} on {pair.Bg} = {ratio:0.00}:1");
        });
    }

    [Fact]
    public void AReadablePickIsUsedExactlyAsPicked()
    {
        var tokens = ColorPalette.Forest.Tokens;

        Assert.Equal("#FFFFFF", tokens["bg"]);
        Assert.Equal("#0F1F1A", tokens["ink"]);
        Assert.Equal("#8BE6BC", tokens["acc2"]);
        Assert.Equal("#F3F7F5", tokens["tint"]);
        Assert.Equal("#1E7A55", tokens["acc"]);
    }

    [Fact]
    public void AnUnreadableTextPickIsDarkened()
    {
        var tokens = Palette("#FFFFFF", "#CCCCCC", "#8BE6BC", "#F3F7F5", "#1E7A55").Tokens;

        Assert.NotEqual("#CCCCCC", tokens["ink"]);
        Assert.True(Contrast.Ratio(tokens["ink"], "#FFFFFF") >= 4.5);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("sand")]
    [InlineData("#12345")]
    [InlineData("#GGGGGG")]
    public void ABlankOrGarbledFieldFallsBackToSkovgroen(string? value)
    {
        var palette = ColorPalette.From(value, value, value, value, value);

        Assert.Equal(ColorPalette.Forest, palette);
    }

    [Fact]
    public void OneGarbledFieldLeavesTheOthersAlone()
    {
        var palette = ColorPalette.From("#ffffff", "nonsense", "#abc", "#E3F3EAFF", null);

        Assert.Equal(new ColorPalette("#FFFFFF", "#0F1F1A", "#AABBCC", "#E3F3EA", "#1E7A55"), palette);
    }

    [Fact]
    public void TheCssVariablesCarryEveryToken()
    {
        var css = ColorPalette.Forest.CssVariables;

        Assert.All(ColorPalette.Forest.Tokens, token => Assert.Contains($"--{token.Key}: {token.Value};", css));
        Assert.DoesNotContain("\"", css);
    }

    [Theory]
    [InlineData("#000000", "#FFFFFF", 21.0)]
    [InlineData("#FFFFFF", "#FFFFFF", 1.0)]
    [InlineData("#777777", "#FFFFFF", 4.48)]
    public void ContrastRatioMatchesTheWcagFormula(string a, string b, double expected) =>
        Assert.Equal(expected, Contrast.Ratio(a, b), 2);

    [Fact]
    public void ContrastRatioIsSymmetric() =>
        Assert.Equal(Contrast.Ratio("#1E2924", "#F6F9F7"), Contrast.Ratio("#F6F9F7", "#1E2924"), 10);

    /// <summary>The stylesheet's own colour block: what applies if the inline style is ever missing.</summary>
    private static string FallbackBlock()
    {
        var css = File.ReadAllText(RepoPath.Combine("src/JeInnovation.Web/wwwroot/css/site.css"));
        var start = css.IndexOf("--ink:", StringComparison.Ordinal);

        return css[css.LastIndexOf('{', start)..(css.IndexOf('}', start) + 1)];
    }

    [Fact]
    public void TheStylesheetFallbackIsTheSkovgroenPalette() =>
        Assert.All(ColorPalette.Forest.Tokens, token => Assert.Contains($"--{token.Key}: {token.Value};", FallbackBlock()));

    [Fact]
    public void NoColourIsHardCodedOutsideTheFallbackBlock()
    {
        // A colour written into a component rule cannot follow the editor's picks: it keeps whatever
        // hue it was typed as. The token block is the only place a colour may appear.
        var css = File.ReadAllText(RepoPath.Combine("src/JeInnovation.Web/wwwroot/css/site.css"));
        var rest = css.Replace(FallbackBlock(), string.Empty, StringComparison.Ordinal);

        var offenders = rest
            .Split('\n')
            .Select(line => line.Trim())
            .Where(line => System.Text.RegularExpressions.Regex.IsMatch(line, @"#[0-9a-fA-F]{3,8}\b")
                           || System.Text.RegularExpressions.Regex.IsMatch(line, @"\brgba?\s*\("))
            .ToArray();

        Assert.Empty(offenders);
    }
}
