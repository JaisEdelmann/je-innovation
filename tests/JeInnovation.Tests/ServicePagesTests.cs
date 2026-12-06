using JeInnovation.Web.Site.Seeding;

namespace JeInnovation.Tests;

/// <summary>
///     The six service pages are written once onto the live site from <see cref="ServicePages.All" />.
///     The cards on Ydelser are matched to them by title and linked by URL, so those have to agree
///     with the names the Ydelser page and the mega-menu already use.
/// </summary>
public class ServicePagesTests
{
    /// <summary>The card titles on the Ydelser page, as ContentAuthor writes them.</summary>
    private static readonly string[] CardTitles =
    [
        "Webdesign", "Udvikling i Umbraco", "Webshop og integrationer",
        "Hosting og drift", "Support og videreudvikling", "SEO og GEO",
    ];

    [Fact]
    public void ThereIsOnePagePerCardOnYdelser() =>
        Assert.Equal(CardTitles, ServicePages.All.Select(s => s.Name));

    [Fact]
    public void EveryPageHasItsOwnFixedKey() =>
        Assert.Equal(ServicePages.All.Count, ServicePages.All.Select(s => s.Key).Distinct().Count());

    [Theory]
    [InlineData("Webdesign", "/ydelser/webdesign/")]
    [InlineData("Udvikling i Umbraco", "/ydelser/udvikling-i-umbraco/")]
    [InlineData("SEO og GEO", "/ydelser/seo-og-geo/")]
    public void TheUrlIsTheOneUmbracoMakesFromTheName(string name, string url) =>
        Assert.Equal(url, ServicePages.All.Single(s => s.Name == name).Url);

    [Fact]
    public void EachPageHasTheDesignsSections()
    {
        foreach (var s in ServicePages.All)
        {
            Assert.Equal(2, s.Intro.Length);
            Assert.Equal(4, s.Includes.Length);
            Assert.Equal(4, s.Steps.Length);
            Assert.Equal(4, s.Faq.Length);
            Assert.Contains(s.Highlight, s.Heading, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void NoPlaceholderIsLeftInTheCopy()
    {
        var text = string.Join(" ", ServicePages.All.SelectMany(s =>
            new[] { s.Heading, s.Lead }
                .Concat(s.Intro)
                .Concat(s.Includes.SelectMany(i => new[] { i.Title, i.Text }))
                .Concat(s.Steps.SelectMany(i => new[] { i.Title, i.Text }))
                .Concat(s.Faq.SelectMany(i => new[] { i.Question, i.Answer }))));

        Assert.DoesNotContain("[", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Webdesign", "webdesign")]
    [InlineData("SEO og GEO", "SEO og GEO")]
    public void TheNameReadsRightInsideASentence(string name, string expected) =>
        Assert.Equal(expected, ServicePages.All.Single(s => s.Name == name).InSentence);

    [Fact]
    public void EachPageLinksToAnotherServiceThatExists()
    {
        foreach (var s in ServicePages.All)
        {
            Assert.NotEqual(s.Name, s.Related);
            Assert.Contains(ServicePages.All, o => o.Name == s.Related);
        }
    }

    [Fact]
    public void HostingAndSupportExplainInsteadOfShowingAReference()
    {
        foreach (var name in new[] { "Hosting og drift", "Support og videreudvikling" })
        {
            var s = ServicePages.All.Single(o => o.Name == name);
            Assert.Null(s.Case);
            Assert.NotNull(s.Extra);
        }
    }

    [Fact]
    public void AReferenceIsUsedOnlyWhereItProvesTheService() =>
        Assert.Equal(
            ["Webdesign", "Udvikling i Umbraco", "Webshop og integrationer"],
            ServicePages.All.Where(s => s.Case is not null).Select(s => s.Name));
}
