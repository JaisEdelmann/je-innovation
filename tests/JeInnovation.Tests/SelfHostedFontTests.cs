namespace JeInnovation.Tests;

/// <summary>
///     Plus Jakarta Sans ships with the site instead of being fetched from Google Fonts, so no
///     request leaves the visitor's browser for a third party before consent. Google serves one
///     variable font per unicode subset covering weight 400-700 - not four static weights - so the
///     site carries the two subsets Danish copy needs: latin and latin-ext.
///     The mockup's HTML still uses the CDN; it is the design reference, not the site.
/// </summary>
public class SelfHostedFontTests
{
    private static readonly string[] Subsets = ["latin", "latin-ext"];

    private static string Css => File.ReadAllText(
        RepoPath.Combine("src/JeInnovation.Web/wwwroot/css/site.css"));

    [Theory]
    [InlineData("latin")]
    [InlineData("latin-ext")]
    public void TheSubsetIsServedFromOurOwnFontsFolder(string subset)
    {
        var path = RepoPath.Combine($"src/JeInnovation.Web/wwwroot/fonts/plus-jakarta-sans-{subset}.woff2");

        Assert.True(File.Exists(path), $"missing {Path.GetFileName(path)}");

        // wOF2 magic number: a truncated or HTML-error download would pass a size check alone.
        using var file = File.OpenRead(path);
        var magic = new byte[4];
        Assert.Equal(4, file.Read(magic));
        Assert.Equal("wOF2", System.Text.Encoding.ASCII.GetString(magic));
    }

    [Fact]
    public void TheStylesheetDeclaresEverySubsetAsAFontFace()
    {
        Assert.All(Subsets, s => Assert.Contains($"/fonts/plus-jakarta-sans-{s}.woff2", Css));
        Assert.Equal(Subsets.Length, Css.Split("@font-face").Length - 1);
    }

    [Fact]
    public void TheVariableFontCoversEveryWeightTheDesignUses()
    {
        // The mockup uses 400/500/600/700; one variable face must span them all.
        Assert.Equal(Subsets.Length, Css.Split("font-weight: 400 700").Length - 1);
    }

    [Fact]
    public void TheStylesheetSwapsRatherThanBlockingOnTheFont()
    {
        Assert.Equal(Subsets.Length, Css.Split("font-display: swap").Length - 1);
    }

    [Fact]
    public void EachFaceIsLimitedToItsUnicodeRange()
    {
        // Without unicode-range the browser downloads both subsets for every page.
        Assert.Equal(Subsets.Length, Css.Split("unicode-range:").Length - 1);
    }
}
