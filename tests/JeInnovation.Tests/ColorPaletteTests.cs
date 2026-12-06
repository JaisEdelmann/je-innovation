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
    ///     Picks to run the rules against: sand, the three other seasons the site used to ship, and
    ///     a few a hurried editor might plausibly make.
    /// </summary>
    public static readonly TheoryData<string, string, string, string, string, string> Palettes = new()
    {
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
        ("ink", "bg"), ("ink-2", "bg"), ("muted", "bg"),
        ("ink", "mint-tint"), ("ink-2", "mint-tint"), ("muted", "mint-tint"),
        ("mint-text", "mint-tint"), ("mint-text", "mint"),
        ("ink", "mint"), ("ink", "mint-bar"),
        ("mint-deep", "bg"), ("mint-deep", "mint-tint"),
        ("ink", "white"), ("white", "ink"),
        // The dark surfaces behind a hero video or a full-width image.
        ("on-dark", "dark"), ("white", "dark"),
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
        var tokens = ColorPalette.Sand.Tokens;

        Assert.Equal("#F6EFE6", tokens["bg"]);
        Assert.Equal("#2A241E", tokens["ink"]);
        Assert.Equal("#D9AE84", tokens["mint"]);
        Assert.Equal("#EFDFCB", tokens["mint-tint"]);
        Assert.Equal("#74451A", tokens["mint-deep"]);
    }

    [Fact]
    public void AnUnreadableTextPickIsDarkened()
    {
        var tokens = Palette("#FFFFFF", "#CCCCCC", "#D9AE84", "#EFDFCB", "#74451A").Tokens;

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
    public void ABlankOrGarbledFieldFallsBackToSand(string? value)
    {
        var palette = ColorPalette.From(value, value, value, value, value);

        Assert.Equal(ColorPalette.Sand, palette);
    }

    [Fact]
    public void OneGarbledFieldLeavesTheOthersAlone()
    {
        var palette = ColorPalette.From("#ffffff", "nonsense", "#abc", "#E3F3EAFF", null);

        Assert.Equal(new ColorPalette("#FFFFFF", "#2A241E", "#AABBCC", "#E3F3EA", "#74451A"), palette);
    }

    [Fact]
    public void TheCssVariablesCarryEveryToken()
    {
        var css = ColorPalette.Sand.CssVariables;

        Assert.All(ColorPalette.Sand.Tokens, token => Assert.Contains($"--{token.Key}: {token.Value};", css));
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
    public void TheStylesheetFallbackIsTheSandPalette() =>
        Assert.All(ColorPalette.Sand.Tokens, token => Assert.Contains($"--{token.Key}: {token.Value};", FallbackBlock()));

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
