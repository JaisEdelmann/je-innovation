using System.Text.Json;
using JeInnovation.Web.Site;
using JeInnovation.Web.Site.Seeding;
using JeInnovation.Web.Site.Seo;

namespace JeInnovation.Tests;

/// <summary>
///     What each page type puts in its head. The decisions live in <see cref="HeadModel" /> rather
///     than in Razor, so they can be tested without rendering a page - and so the one thing a
///     visitor never sees but every crawler reads cannot quietly go wrong.
/// </summary>
public class SeoHeadTests
{
    private static readonly CompanyFacts Facts = new(
        Name: "JE Innovation",
        LegalName: "JE Innovation ApS",
        Description: "Webbureau der bygger hjemmesider i Umbraco.",
        Url: "https://jeinnovation.dk/",
        Phone: "+45 12 34 56 78",
        Email: "info@jeinnovation.dk",
        Street: "Vejnavn 1",
        PostalCode: "1234",
        City: "By",
        Latitude: 55.4033m,
        Longitude: 11.3550m,
        ImageUrl: null,
        SocialUrls: []);

    private static ResolvedSeo Seo(bool hideFromSearch = false) => new(
        Title: "Ydelser — JE Innovation",
        Description: "Hjemmesider, hosting og support.",
        ShareImage: "https://jeinnovation.dk/media/share.jpg",
        CanonicalUrl: "https://jeinnovation.dk/ydelser/",
        KeyFacts: null,
        HideFromSearch: hideFromSearch);

    private static HeadModel Head(
        string docType,
        bool hideFromSearch = false,
        IReadOnlyList<(string, string)>? breadcrumb = null,
        IReadOnlyList<(string, string)>? faq = null)
        => HeadModel.For(new HeadInput(
            docType,
            Seo(hideFromSearch),
            Facts,
            breadcrumb ?? [],
            faq ?? []));

    private static IReadOnlyList<string> Types(HeadModel head) =>
        head.JsonLd
            .Select(json => JsonDocument.Parse(json).RootElement.GetProperty("@type").GetString()!)
            .ToArray();

    [Fact]
    public void HomeEmitsProfessionalServiceAndOrganization() =>
        Assert.Equal(["ProfessionalService", "Organization"], Types(Head(SiteSchema.DocTypes.Home)));

    [Fact]
    public void HomeEmitsNoBreadcrumb() =>
        Assert.DoesNotContain("BreadcrumbList", Types(Head(SiteSchema.DocTypes.Home,
            breadcrumb: [("Forside", "https://jeinnovation.dk/")])));

    [Fact]
    public void SubpagesEmitBreadcrumbListButNotProfessionalService()
    {
        var types = Types(Head(SiteSchema.DocTypes.Page, breadcrumb:
        [
            ("Forside", "https://jeinnovation.dk/"),
            ("Ydelser", "https://jeinnovation.dk/ydelser/"),
        ]));

        Assert.Contains("BreadcrumbList", types);
        Assert.DoesNotContain("ProfessionalService", types);
    }

    [Fact]
    public void APageWithAFaqBlockEmitsOneFaqPage()
    {
        var types = Types(Head(SiteSchema.DocTypes.Page, faq:
        [
            ("Hvor ligger serverne?", "I Tyskland."),
            ("Bygger I i Umbraco?", "Ja."),
        ]));

        Assert.Single(types, type => type == "FAQPage");
    }

    [Fact]
    public void APageWithoutAFaqEmitsNoFaqPage() =>
        Assert.DoesNotContain("FAQPage", Types(Head(SiteSchema.DocTypes.Page)));

    [Fact]
    public void HideFromSearchEmitsARobotsMetaTag() =>
        Assert.Equal("noindex, follow", Head(SiteSchema.DocTypes.Page, hideFromSearch: true).RobotsMeta);

    [Fact]
    public void AnOrdinaryPageEmitsNoRobotsMetaTag() =>
        Assert.Null(Head(SiteSchema.DocTypes.Page).RobotsMeta);

    [Fact]
    public void APageWithNoBlocksStillEmitsATitleCanonicalAndShareImage()
    {
        // Review Focus 1: the editor creates a page and saves it before adding anything.
        var head = HeadModel.For(new HeadInput(
            SiteSchema.DocTypes.Page,
            SeoResolver.Resolve(
                [new SeoValues("Ny side", null, null, null, null, null, false)],
                new SeoDerived("Ny side", "https://jeinnovation.dk/ny-side/", null, null,
                    "{0} — JE Innovation", "Webbureau der bygger hjemmesider i Umbraco.", "https://jeinnovation.dk/media/default.jpg")),
            Facts,
            [("Forside", "https://jeinnovation.dk/"), ("Ny side", "https://jeinnovation.dk/ny-side/")],
            []));

        Assert.Equal("Ny side — JE Innovation", head.Title);
        Assert.Equal("https://jeinnovation.dk/ny-side/", head.Canonical);
        Assert.Equal("Webbureau der bygger hjemmesider i Umbraco.", head.Description);
        Assert.Equal("https://jeinnovation.dk/media/default.jpg", head.ShareImage);
        Assert.Contains("BreadcrumbList", Types(head));
    }

    [Fact]
    public void EveryEmittedBlockIsValidJson() =>
        Assert.All(
            Head(SiteSchema.DocTypes.Home, faq: [("Q", "A")]).JsonLd,
            json => JsonDocument.Parse(json));

    [Fact]
    public void NoEmittedBlockCanCloseTheScriptTag() =>
        Assert.All(
            Head(SiteSchema.DocTypes.Page, faq: [("</script>", "A")]).JsonLd,
            json => Assert.DoesNotContain("</script>", json, StringComparison.OrdinalIgnoreCase));
}
