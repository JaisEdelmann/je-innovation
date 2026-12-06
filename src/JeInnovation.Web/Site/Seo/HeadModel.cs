using JeInnovation.Web.Site.Seeding;

namespace JeInnovation.Web.Site.Seo;

/// <summary>
///     Everything the head of one page is decided from. Collected by the template, so the decisions
///     themselves can be tested without rendering Razor.
/// </summary>
public record HeadInput(
    string DocTypeAlias,
    ResolvedSeo Seo,
    CompanyFacts Facts,
    IReadOnlyList<(string Name, string Url)> Breadcrumb,
    IReadOnlyList<(string Question, string Answer)> Faq);

/// <summary>
///     What <c>_Head.cshtml</c> renders: the tags, and the JSON-LD blocks for this page type. The
///     Razor is a loop over this, which keeps the whole head testable.
/// </summary>
public record HeadModel(
    string Title,
    string Description,
    string? ShareImage,
    string Canonical,
    string? RobotsMeta,
    IReadOnlyList<string> JsonLd)
{
    /// <summary>
    ///     Decides the head for one page. The front page describes the company; every other page
    ///     describes itself and its place in the tree. A page the editor hid from search says so in a
    ///     robots meta tag of its own, without affecting any other page.
    /// </summary>
    public static HeadModel For(HeadInput input)
    {
        var jsonLd = new List<string>();

        if (input.DocTypeAlias == SiteSchema.DocTypes.Home)
        {
            jsonLd.Add(StructuredData.ProfessionalService(input.Facts));
            jsonLd.Add(StructuredData.Organization(input.Facts));
        }
        else
        {
            Add(jsonLd, StructuredData.BreadcrumbList(input.Breadcrumb));
        }

        // One FAQPage per page even when several FAQ blocks are present: a crawler reading two
        // FAQPage objects on one URL is being told the page is two things.
        Add(jsonLd, StructuredData.FaqPage(input.Faq));

        return new HeadModel(
            Title: input.Seo.Title,
            Description: input.Seo.Description,
            ShareImage: input.Seo.ShareImage,
            Canonical: input.Seo.CanonicalUrl,
            RobotsMeta: input.Seo.HideFromSearch ? "noindex, follow" : null,
            JsonLd: jsonLd);
    }

    private static void Add(List<string> jsonLd, string? json)
    {
        if (json is not null)
        {
            jsonLd.Add(json);
        }
    }
}
