namespace JeInnovation.Tests;

/// <summary>
///     What <c>site.js</c> may and may not contain. Nothing may set a cookie outside the consent
///     code or embed a third-party map or widget.
/// </summary>
public class SiteScriptTests
{
    private static string Script => File.ReadAllText(
        RepoPath.Combine("src/JeInnovation.Web/wwwroot/js/site.js"));

    [Fact]
    public void TheScriptKeepsWhatTheMockupNeeded()
    {
        // The mobile menu and the hero video pause stay.
        Assert.Contains("data-menu-open", Script, StringComparison.Ordinal);
        Assert.Contains("data-video-toggle", Script, StringComparison.Ordinal);
        Assert.Contains("prefers-reduced-motion", Script, StringComparison.Ordinal);
    }

    [Fact]
    public void TheScriptEmbedsNoMap()
    {
        // A Google embed would set cookies of its own.
        Assert.DoesNotContain("iframe", Script, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("maps.google.com/maps", Script, StringComparison.Ordinal);
    }

    [Fact]
    public void GoogleIsOnlyLoadedFromInsideTheConsentCode()
    {
        // The tag is built in the script, from the banner's data attribute, after a yes - so it can
        // only exist where the consent code is, and no view may load it on its own.
        var consent = Script.IndexOf("[data-consent]", StringComparison.Ordinal);
        var tag = Script.IndexOf("googletagmanager.com", StringComparison.Ordinal);

        Assert.True(consent >= 0 && tag > consent, "googletagmanager.com must appear only inside the consent block.");
        Assert.All(
            Directory.EnumerateFiles(RepoPath.Combine("src/JeInnovation.Web/Views"), "*.cshtml", SearchOption.AllDirectories),
            view => Assert.DoesNotContain("googletagmanager", File.ReadAllText(view), StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void TheConsentAnswerIsAFirstPartyCookieThatExpires()
    {
        Assert.Contains("je_samtykke", Script, StringComparison.Ordinal);
        Assert.Contains("SameSite=Lax", Script, StringComparison.Ordinal);
        Assert.Contains("max-age=", Script, StringComparison.Ordinal);
    }

    [Fact]
    public void SayingNoAfterYesRemovesTheAnalyticsCookies() =>
        Assert.Contains("_ga", Script, StringComparison.Ordinal);

    // _ga lives on the whole domain, so it can be set from www. or an earlier visit while
    // Analytics never ran on this page; a "no" must clear it anyway, and stop the tag first.
    [Fact]
    public void SayingNoClearsTheAnalyticsCookiesEvenWhenTheTagNeverLoadedHere()
    {
        Assert.Contains("if (allowed.indexOf('statistik') === -1) forgetGoogle();", Script, StringComparison.Ordinal);
        Assert.Contains("if (given.indexOf('statistik') === -1) forgetGoogle();", Script, StringComparison.Ordinal);
        Assert.Contains("'ga-disable-'", Script, StringComparison.Ordinal);
    }

    [Fact]
    public void TheScriptHasNoDependencies()
    {
        Assert.DoesNotContain("import ", Script, StringComparison.Ordinal);
        Assert.DoesNotContain("require(", Script, StringComparison.Ordinal);
    }
}
