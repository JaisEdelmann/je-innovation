namespace JeInnovation.Tests;

/// <summary>
///     Inter (text) and Inter Tight (headings) ship with the site instead of being fetched from
///     Google Fonts, so no request leaves the visitor's browser for a third party before consent.
///     Google serves one variable font per unicode subset - not one file per weight - so the site
///     carries the two subsets Danish copy needs, latin and latin-ext, of each family.
///     The design's HTML still uses the CDN; it is the design reference, not the site.
/// </summary>
public class SelfHostedFontTests
{
    private static readonly string[] Families = ["inter", "inter-tight"];
    private static readonly string[] Subsets = ["latin", "latin-ext"];
    private static readonly int Faces = Families.Length * Subsets.Length;

    private static string Css => File.ReadAllText(
        RepoPath.Combine("src/JeInnovation.Web/wwwroot/css/site.css"));

    [Theory]
    [InlineData("inter-latin")]
    [InlineData("inter-latin-ext")]
    [InlineData("inter-tight-latin")]
    [InlineData("inter-tight-latin-ext")]
    public void TheSubsetIsServedFromOurOwnFontsFolder(string file)
    {
        var path = RepoPath.Combine($"src/JeInnovation.Web/wwwroot/fonts/{file}.woff2");

        Assert.True(File.Exists(path), $"missing {Path.GetFileName(path)}");

        // wOF2 magic number: a truncated or HTML-error download would pass a size check alone.
        using var stream = File.OpenRead(path);
        var magic = new byte[4];
        Assert.Equal(4, stream.Read(magic));
        Assert.Equal("wOF2", System.Text.Encoding.ASCII.GetString(magic));
    }

    [Fact]
    public void TheStylesheetDeclaresEverySubsetAsAFontFace()
    {
        Assert.All(Families, family =>
            Assert.All(Subsets, subset => Assert.Contains($"/fonts/{family}-{subset}.woff2", Css)));
        Assert.Equal(Faces, Css.Split("@font-face").Length - 1);
    }

    [Fact]
    public void TheVariableFontsCoverEveryWeightTheDesignUses()
    {
        // Text is set at 400-600, headings at 500 (600 for the badges): one variable face spans each.
        Assert.Equal(Subsets.Length, Css.Split("font-weight: 400 600").Length - 1);
        Assert.Equal(Subsets.Length, Css.Split("font-weight: 500 600").Length - 1);
    }

    [Fact]
    public void TheStylesheetSwapsRatherThanBlockingOnTheFont()
    {
        Assert.Equal(Faces, Css.Split("font-display: swap").Length - 1);
    }

    [Fact]
    public void EachFaceIsLimitedToItsUnicodeRange()
    {
        // Without unicode-range the browser downloads both subsets for every page.
        Assert.Equal(Faces, Css.Split("unicode-range:").Length - 1);
    }

    [Fact]
    public void TheHeadPreloadsTheLatinSubsets()
    {
        var head = File.ReadAllText(RepoPath.Combine("src/JeInnovation.Web/Views/Partials/_Head.cshtml"));

        Assert.Contains("/fonts/inter-latin.woff2", head, StringComparison.Ordinal);
        Assert.Contains("/fonts/inter-tight-latin.woff2", head, StringComparison.Ordinal);
    }
}
