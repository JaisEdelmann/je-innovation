using JeInnovation.Web.Site;
using JeInnovation.Web.Site.Seo;

namespace JeInnovation.Tests;

/// <summary>
///     robots.txt and llms.txt are generated from the content and from the indexing gate, so there
///     is no file to forget to update. While "Vis sitet i Google og AI" is off, nothing - not even an AI
///     crawler - is invited in.
/// </summary>
public class AiDiscoveryTests
{
    private const string Site = "https://jeinnovation.dk";

    private static readonly CompanyFacts Facts = new(
        Name: "JE Innovation",
        LegalName: null,
        Description: "Webbureau der bygger hjemmesider i Umbraco.",
        Url: Site + "/",
        Phone: "+45 12 34 56 78",
        Email: "info@jeinnovation.dk",
        Street: "Vejnavn 1",
        PostalCode: "1234",
        City: "By",
        Latitude: null,
        Longitude: null,
        ImageUrl: null,
        SocialUrls: []);

    private static readonly (string Title, string Url, string? Summary)[] Pages =
    [
        ("Forside", Site + "/", "Hjemmesider, hosting og support."),
        ("Ydelser", Site + "/ydelser/", "Umbraco, hosting i Tyskland, drift."),
        ("Kontakt", Site + "/kontakt/", null),
    ];

    // ---- robots.txt -----------------------------------------------------------------------

    [Fact]
    public void IndexingOffDisallowsEverythingForEveryone() =>
        Assert.Equal("User-agent: *\nDisallow: /\n", AiDiscovery.RobotsTxt(false, Site));

    [Fact]
    public void IndexingOffDoesNotInviteAiCrawlersEither() =>
        Assert.DoesNotContain("GPTBot", AiDiscovery.RobotsTxt(false, Site), StringComparison.Ordinal);

    [Fact]
    public void IndexingOffLinksNoSitemap() =>
        Assert.DoesNotContain("Sitemap", AiDiscovery.RobotsTxt(false, Site), StringComparison.Ordinal);

    [Fact]
    public void IndexingOnAllowsEveryAiCrawler()
    {
        var robots = AiDiscovery.RobotsTxt(true, Site);

        Assert.All(AiDiscovery.AiUserAgents, ua => Assert.Contains($"User-agent: {ua}\n", robots));
    }

    [Fact]
    public void IndexingOnStillKeepsTheBackofficeOut()
    {
        var robots = AiDiscovery.RobotsTxt(true, Site);

        Assert.Contains("User-agent: *\n", robots);
        Assert.Contains("Disallow: /umbraco/\n", robots);
        Assert.DoesNotContain("Disallow: /\n", robots);
    }

    [Fact]
    public void IndexingOnPointsCrawlersAtTheSitemap() =>
        // Served behind the same gate as this branch (DiscoveryEndpoints.MapSitemapXml), so the
        // line never points at a 404.
        Assert.Contains($"Sitemap: {Site}/sitemap.xml\n", AiDiscovery.RobotsTxt(true, Site));

    [Fact]
    public void IndexingOnPointsModelsAtTheLlmsFile() =>
        Assert.Contains($"{Site}/llms.txt", AiDiscovery.RobotsTxt(true, Site));

    [Fact]
    public void RobotsUsesUnixLineEndingsOnEveryPlatform()
    {
        Assert.DoesNotContain("\r", AiDiscovery.RobotsTxt(true, Site), StringComparison.Ordinal);
        Assert.EndsWith("\n", AiDiscovery.RobotsTxt(true, Site), StringComparison.Ordinal);
    }

    [Fact]
    public void ATrailingSlashOnTheSiteUrlIsNotDoubled() =>
        Assert.Contains($"{Site}/llms.txt", AiDiscovery.RobotsTxt(true, Site + "/"));

    // ---- llms.txt -------------------------------------------------------------------------

    [Fact]
    public void LlmsTxtLeadsWithTheCompanyAndItsDescription()
    {
        var llms = AiDiscovery.LlmsTxt(Facts, null, Pages);

        Assert.StartsWith("# JE Innovation\n", llms, StringComparison.Ordinal);
        Assert.Contains("> Webbureau der bygger hjemmesider i Umbraco.", llms, StringComparison.Ordinal);
    }

    [Fact]
    public void LlmsTxtCarriesTheKeyFactsVerbatim()
    {
        var llms = AiDiscovery.LlmsTxt(Facts, "Vi hoster i Tyskland.", Pages);

        Assert.Contains("Vi hoster i Tyskland.", llms, StringComparison.Ordinal);
    }

    [Fact]
    public void LlmsTxtStatesTheFactsAnAiIsAskedFor()
    {
        var llms = AiDiscovery.LlmsTxt(Facts, null, Pages);

        Assert.Contains("Vejnavn 1, 1234 By", llms, StringComparison.Ordinal);
        Assert.Contains("+45 12 34 56 78", llms, StringComparison.Ordinal);
        Assert.Contains("info@jeinnovation.dk", llms, StringComparison.Ordinal);
    }

    [Fact]
    public void LlmsTxtListsEveryPageOnceAsAMarkdownLink()
    {
        var llms = AiDiscovery.LlmsTxt(Facts, null, Pages);

        Assert.Contains($"- [Forside]({Site}/): Hjemmesider, hosting og support.", llms, StringComparison.Ordinal);
        Assert.Contains($"- [Kontakt]({Site}/kontakt/)", llms, StringComparison.Ordinal);
        Assert.Equal(3, llms.Split("- [").Length - 1);
    }

    [Fact]
    public void APageWithNoSummaryGetsNoDanglingColon() =>
        Assert.Contains($"- [Kontakt]({Site}/kontakt/)\n", AiDiscovery.LlmsTxt(Facts, null, Pages), StringComparison.Ordinal);

    [Fact]
    public void LlmsTxtWithNoPagesIsStillValid()
    {
        var llms = AiDiscovery.LlmsTxt(Facts, null, []);

        Assert.StartsWith("# JE Innovation\n", llms, StringComparison.Ordinal);
        Assert.DoesNotContain("- [", llms, StringComparison.Ordinal);
    }

    [Fact]
    public void LlmsTxtOmitsFactsTheCustomerHasNotFilledIn()
    {
        var bare = Facts with { Phone = null, Street = null, Description = null };
        var llms = AiDiscovery.LlmsTxt(bare, null, []);

        Assert.DoesNotContain("Telefon:", llms, StringComparison.Ordinal);
        Assert.DoesNotContain("Adresse:", llms, StringComparison.Ordinal);
        Assert.DoesNotContain(">", llms, StringComparison.Ordinal);
        Assert.StartsWith("# JE Innovation\n", llms, StringComparison.Ordinal);
    }

    [Fact]
    public void LlmsTxtUsesUnixLineEndings() =>
        Assert.DoesNotContain("\r", AiDiscovery.LlmsTxt(Facts, "Fakta.", Pages), StringComparison.Ordinal);
}
