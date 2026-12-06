using JeInnovation.Web.Site.Seeding;
using JeInnovation.Web.Site.Seo;

namespace JeInnovation.Tests;

/// <summary>
///     /sitemap.xml lists the pages a visitor can reach from the site - the front page, the menu and
///     the pages under it - and nothing that is content only, hidden, or the 404 page.
/// </summary>
public class SitemapTests
{
    private const string Site = "https://jeinnovation.dk";
    private static readonly DateTime When = new(2026, 11, 27, 10, 0, 0, DateTimeKind.Utc);

    private static Sitemap.Page P(
        string path,
        string docType = SiteSchema.DocTypes.Page,
        bool hasTemplate = true,
        bool hideFromSearch = false,
        bool hideFromNavigation = false,
        bool isVisible = true,
        params Sitemap.Page[] children)
        => new(docType, path, hasTemplate, hideFromSearch, hideFromNavigation, isVisible, When, children);

    private static string[] Paths(Sitemap.Page home) => Sitemap.Entries(home).Select(e => e.Path).ToArray();

    [Fact]
    public void ListsTheFrontPageAndTheMenuInOrder()
    {
        var home = P("/", SiteSchema.DocTypes.Home, children:
        [
            P("/ydelser/"),
            P("/om-os/"),
            P("/kontakt/"),
        ]);

        Assert.Equal(["/", "/ydelser/", "/om-os/", "/kontakt/"], Paths(home));
    }

    [Fact]
    public void IncludesThePagesUnderAMenuPage()
    {
        var home = P("/", SiteSchema.DocTypes.Home, children:
        [
            P("/ydelser/", children:
            [
                P("/ydelser/hosting/"),
            ]),
        ]);

        Assert.Equal(["/", "/ydelser/", "/ydelser/hosting/"], Paths(home));
    }

    [Fact]
    public void ListsTheFooterPagesButNotTheirFolder()
    {
        var home = P("/", SiteSchema.DocTypes.Home, children:
        [
            P("/kontakt/"),
            P("/footer-links/", SiteSchema.DocTypes.FooterLinks, hasTemplate: false, children:
            [
                P("/privatlivspolitik/"),
                P("/handelsbetingelser/", hideFromSearch: true),
            ]),
        ]);

        Assert.Equal(["/", "/kontakt/", "/privatlivspolitik/"], Paths(home));
    }

    [Fact]
    public void LeavesOutPagesHiddenFromTheMenuAndEverythingUnderThem()
    {
        var home = P("/", SiteSchema.DocTypes.Home, children:
        [
            P("/kampagne/", hideFromNavigation: true, children: [P("/kampagne/tilbud/")]),
            P("/skjult/", isVisible: false),
        ]);

        Assert.Equal(["/"], Paths(home));
    }

    [Fact]
    public void LeavesOutTheNotFoundPage()
    {
        var home = P("/", SiteSchema.DocTypes.Home, children:
        [
            P("/siden-findes-ikke/", SiteSchema.DocTypes.NotFoundPage),
            P("/ydelser/"),
        ]);

        Assert.Equal(["/", "/ydelser/"], Paths(home));
    }

    [Fact]
    public void LeavesOutContentNodesWithoutATemplate()
    {
        var home = P("/", SiteSchema.DocTypes.Home, children:
        [
            P("/ydelser/", children: [P("/ydelser/data/", "dataFolder", hasTemplate: false)]),
        ]);

        Assert.Equal(["/", "/ydelser/"], Paths(home));
    }

    [Fact]
    public void LeavesOutAPageHiddenFromSearchButKeepsItsOwnPages()
    {
        var home = P("/", SiteSchema.DocTypes.Home, children:
        [
            P("/cases/", hideFromSearch: true, children:
            [
                P("/cases/webshop/"),
                P("/cases/kladde/", hideFromSearch: true),
            ]),
        ]);

        Assert.Equal(["/", "/cases/webshop/"], Paths(home));
    }

    [Fact]
    public void WritesAbsoluteUrlsInTheSitemapsOrgFormat()
    {
        var xml = Sitemap.Xml([new Sitemap.Entry("/ydelser/", When)], Site + "/");

        Assert.StartsWith("<?xml version=\"1.0\" encoding=\"UTF-8\"?>", xml, StringComparison.Ordinal);
        Assert.Contains("<urlset xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\">", xml, StringComparison.Ordinal);
        Assert.Contains($"<loc>{Site}/ydelser/</loc>", xml, StringComparison.Ordinal);
        Assert.Contains("<lastmod>2026-11-27</lastmod>", xml, StringComparison.Ordinal);
    }

    [Fact]
    public void EscapesCharactersThatWouldBreakTheXml() =>
        Assert.Contains("/a?b=1&amp;c=2", Sitemap.Xml([new Sitemap.Entry("/a?b=1&c=2", When)], Site), StringComparison.Ordinal);
}
