using JeInnovation.Web.Site.Analytics;

namespace JeInnovation.Tests;

/// <summary>
///     The popup lists what the site actually sets, worked out from the Google tag - so it
///     can never claim less than the site does, or more.
/// </summary>
public class CookieCatalogTests
{
    [Fact]
    public void WithoutAGoogleTagOnlyTheNecessaryCookiesAreStored() =>
        Assert.Equal(["je_samtykke", "je_formular"], CookieCatalog.For(null).Select(c => c.Name));

    [Fact]
    public void TheContactFormsCookieIsListedUnderTheNameItIsGiven()
    {
        // ASP.NET's antiforgery cookie would otherwise be called ".AspNetCore.Antiforgery.<hash>",
        // which no cookie list could state in advance.
        var composer = File.ReadAllText(RepoPath.Combine("src/JeInnovation.Web/Site/Contact/InquiryComposer.cs"));

        Assert.Contains("options.Cookie.Name = CookieCatalog.FormCookie", composer, StringComparison.Ordinal);
        Assert.Equal(CookieCatalog.Necessary, CookieCatalog.For(null).Single(c => c.Name == CookieCatalog.FormCookie).Category);
    }

    [Fact]
    public void WithAnalyticsItListsTheConsentAnswerAndGooglesCookies()
    {
        var cookies = CookieCatalog.For(GoogleTag.Parse("G-AB12CD34EF"));

        Assert.Equal(["je_samtykke", "je_formular", "_ga", "_ga_AB12CD34EF"], cookies.Select(c => c.Name));
        Assert.Equal(CookieCatalog.Necessary, cookies.Single(c => c.Name == "je_samtykke").Category);
        Assert.All(cookies.Where(c => c.Name.StartsWith("_ga", StringComparison.Ordinal)),
            c => Assert.Equal(CookieCatalog.Statistics, c.Category));
    }

    [Fact]
    public void OnlyTheNecessaryCategoryIsLockedOn() =>
        Assert.Equal([CookieCatalog.Necessary], CookieCatalog.Categories.Where(c => c.Locked));

    [Fact]
    public void EveryOptionalCategoryIsOneTheScriptKnows()
    {
        // The popup's toggles carry the category key; site.js only stores keys it knows.
        var script = File.ReadAllText(RepoPath.Combine("src/JeInnovation.Web/wwwroot/js/site.js"));

        Assert.All(CookieCatalog.Categories.Where(c => !c.Locked),
            c => Assert.Contains($"'{c.Key}'", script, StringComparison.Ordinal));
    }

    [Fact]
    public void TheConsentCookieNamedOnThePageIsTheOneTheScriptSets()
    {
        var script = File.ReadAllText(RepoPath.Combine("src/JeInnovation.Web/wwwroot/js/site.js"));
        var name = CookieCatalog.For(null).Single(c => c.Name == CookieCatalog.ConsentCookie).Name;

        Assert.Contains($"'{name}'", script, StringComparison.Ordinal);
    }

    [Fact]
    public void ThePopupIsVisibleFromTheFirstPaintUntilAChoiceIsMade()
    {
        // Hidden only when the server sees a stored choice - never hidden unconditionally and left
        // to site.js to reveal, or a visitor whose script is slow or blocked is never asked.
        var popup = File.ReadAllText(RepoPath.Combine("src/JeInnovation.Web/Views/Partials/_Consent.cshtml"));

        Assert.Contains("CookieCatalog.ConsentCookie", popup, StringComparison.Ordinal);
        Assert.DoesNotContain("consent-title\" hidden>", popup, StringComparison.Ordinal);
    }
}
