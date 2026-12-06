using JeInnovation.Web.Site.Seeding;
using JeInnovation.Web.Site.Settings;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.PublishedCache;
using Umbraco.Cms.Core.Services.Navigation;
using Umbraco.Cms.Core.Web;
using Umbraco.Extensions;

namespace JeInnovation.Web.Site.Seo;

/// <summary>
///     Serves <c>/llms.txt</c>: the company stated plainly for a language model, built from the same
///     root-node settings and page tree the site itself renders, so it cannot go stale.
/// </summary>
public static class DiscoveryEndpoints
{
    public static void MapLlmsTxt(this WebApplication app)
        => app.MapGet("/llms.txt", (
            IUmbracoContextFactory contextFactory,
            IDocumentNavigationQueryService navigation,
            IPublishedContentCache cache,
            HttpContext http) =>
        {
            // While the site is not open for indexing it is not open for models either.
            if (IndexingGate.IsOpen is false)
            {
                return Results.NotFound();
            }

            using var context = contextFactory.EnsureUmbracoContext();

            var root = IndexingGate.FindRoot(navigation, cache);
            if (root is null)
            {
                return Results.NotFound();
            }

            var settings = SiteSettings.For(root);

            var siteUrl = $"{http.Request.Scheme}://{http.Request.Host}/";
            var keyFacts = root.Value<string>(SiteSchema.Props.KeyFacts);

            return Results.Text(
                AiDiscovery.LlmsTxt(settings.Facts(siteUrl), keyFacts, Pages(root, navigation, cache)),
                "text/plain",
                System.Text.Encoding.UTF8);
        });

    /// <summary>
    ///     Serves <c>/sitemap.xml</c> from the published tree, so a page shows up the moment it is
    ///     published and drops out when it is unpublished or hidden. Which pages go in is decided by
    ///     <see cref="Sitemap" />. Like llms.txt it answers 404 while the site is closed to indexing.
    /// </summary>
    public static void MapSitemapXml(this WebApplication app)
        => app.MapGet("/sitemap.xml", (
            IUmbracoContextFactory contextFactory,
            IDocumentNavigationQueryService navigation,
            IPublishedContentCache cache,
            HttpContext http) =>
        {
            if (IndexingGate.IsOpen is false)
            {
                return Results.NotFound();
            }

            using var context = contextFactory.EnsureUmbracoContext();

            var root = IndexingGate.FindRoot(navigation, cache);
            if (root is null)
            {
                return Results.NotFound();
            }

            var siteUrl = $"{http.Request.Scheme}://{http.Request.Host}";

            return Results.Text(
                Sitemap.Xml(Sitemap.Entries(ToSitemapPage(root)), siteUrl),
                "application/xml",
                System.Text.Encoding.UTF8);
        });

    private static Sitemap.Page ToSitemapPage(IPublishedContent page)
        => new(
            DocType: page.ContentType.Alias,
            Path: page.Url(),
            HasTemplate: page.TemplateId is > 0,
            HideFromSearch: page.Value<bool>(SiteSchema.Props.HideFromSearch),
            HideFromNavigation: page.Value<bool>(SiteSchema.Props.HideFromNavigation),
            IsVisible: page.IsVisible(),
            LastModified: page.UpdateDate,
            Children: page.Children().Select(ToSitemapPage).ToArray());

    /// <summary>
    ///     The front page and every published page beneath it, each with whatever one-line summary its
    ///     own fields offer. Pages the editor hid from search are left out - hidden from a model for
    ///     the same reason - and so are the structural nodes a reader would never be sent to.
    /// </summary>
    private static IReadOnlyList<(string Title, string Url, string? Summary)> Pages(
        IPublishedContent root,
        IDocumentNavigationQueryService navigation,
        IPublishedContentCache cache)
    {
        if (navigation.TryGetDescendantsKeysOrSelfKeys(root.Key, out var keys) is false)
        {
            return [];
        }

        string[] skip =
        [
            SiteSchema.DocTypes.NotFoundPage,
            SiteSchema.DocTypes.FooterLinks,
        ];

        return keys
            .Select(key => cache.GetById(key))
            .Where(page => page is not null)
            .Select(page => page!)
            .Where(page => skip.Contains(page.ContentType.Alias, StringComparer.Ordinal) is false)
            .Where(page => page.Value<bool>(SiteSchema.Props.HideFromSearch) is false)
            .Select(page => (
                Title: page.Name,
                Url: page.Url(mode: UrlMode.Absolute),
                Summary: Summary(page)))
            .ToArray();
    }

    private static string? Summary(IPublishedContent page)
    {
        var description = page.Value<string>(SiteSchema.Props.MetaDescription);

        return string.IsNullOrWhiteSpace(description) ? null : description.Trim();
    }
}
