using JeInnovation.Web.Site.Seeding;
using JeInnovation.Web.Site.Seo;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Extensions;

namespace JeInnovation.Web.Site;

/// <summary>
///     The two links under a reference's case card: back to all references, and on to the next one.
///     A page is a reference when the page above it shows its children as reference cards (a
///     Kortgitter with the form "referencer"), so nothing has to be set on the page itself.
/// </summary>
public static class ReferenceNav
{
    public sealed record Links(string AllName, string AllUrl, string? NextName, string? NextUrl);

    public static Links? For(IPublishedContent? page)
    {
        if (page?.Parent is not { } parent || ShowsReferences(parent) is false)
        {
            return null;
        }

        var siblings = parent.Children.Where(c => c.IsPublished()).ToList();
        var at = siblings.FindIndex(c => c.Key == page.Key);
        var next = siblings.Count > 1 && at >= 0 ? siblings[(at + 1) % siblings.Count] : null;
        return new Links(parent.Name, parent.Url(), next?.Name, next?.Url());
    }

    private static bool ShowsReferences(IPublishedContent page)
        => PageSeo.Blocks(page).Any(b => b.Content.ContentType.Alias == "cardGridBlock"
                                          && b.Content.Value<string>("layout") == ReferencePages.Layout);
}
