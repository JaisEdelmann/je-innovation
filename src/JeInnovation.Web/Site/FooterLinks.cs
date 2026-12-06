using JeInnovation.Web.Site.Seeding;
using JeInnovation.Web.Site.Seo;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.PublishedCache;
using Umbraco.Cms.Core.Routing;
using Umbraco.Cms.Core.Services.Navigation;
using Umbraco.Extensions;

namespace JeInnovation.Web.Site;

/// <summary>
///     The "Footer-links" folder under Forside. Every page the editor creates in it - privatlivspolitik,
///     handelsbetingelser, whatever she needs - is linked at the bottom of the footer, next to
///     "Cookieindstillinger", in her own order. The folder itself is never a page and never in a menu.
///     <para>
///         Its pages get a short address, <c>/privatlivspolitik/</c> rather than
///         <c>/footer-links/privatlivspolitik/</c>: the folder is a place to keep them, not part of the
///         site's structure. <see cref="FooterLinksUrlProvider" /> writes that address and
///         <see cref="FooterLinksContentFinder" /> answers it.
///     </para>
/// </summary>
public static class FooterLinks
{
    /// <summary>The folder directly under the front page, if the site has one.</summary>
    public static IPublishedContent? Folder(IPublishedContent home)
        => home.Children().FirstOrDefault(c => c.ContentType.Alias == SiteSchema.DocTypes.FooterLinks);

    /// <summary>The pages to link in the footer, in the editor's order.</summary>
    public static IReadOnlyList<IPublishedContent> Pages(IPublishedContent home)
        => Folder(home)?.Children().Where(c => c.IsVisible() && c.TemplateId is > 0).ToArray() ?? [];

    /// <summary>Whether <paramref name="content" /> lives directly in the folder and so gets a short address.</summary>
    public static bool IsFooterPage(IPublishedContent content)
        => content.Parent()?.ContentType.Alias == SiteSchema.DocTypes.FooterLinks;

    /// <summary>
    ///     The single segment of a request path such as <c>/privatlivspolitik/</c>, or null when the
    ///     path is the front page or has more than one segment - those are never footer pages.
    /// </summary>
    public static string? SingleSegment(string? path)
    {
        var trimmed = path?.Trim('/');
        return string.IsNullOrEmpty(trimmed) || trimmed.Contains('/') ? null : trimmed;
    }

    /// <summary>The short, site-relative address of a footer page.</summary>
    public static string ShortPath(string urlSegment) => "/" + urlSegment.Trim('/') + "/";
}

/// <summary>Gives the pages in the Footer-links folder their short address. Every other node is left to Umbraco.</summary>
public class FooterLinksUrlProvider : IUrlProvider
{
    public string Alias => nameof(FooterLinksUrlProvider);

    public UrlInfo? GetUrl(IPublishedContent content, UrlMode mode, string? culture, Uri current)
    {
        if (FooterLinks.IsFooterPage(content) is false || string.IsNullOrEmpty(content.UrlSegment))
        {
            return null;
        }

        var path = FooterLinks.ShortPath(content.UrlSegment);
        var url = mode == UrlMode.Absolute ? new Uri(current, path).ToString() : path;
        return UrlInfo.AsUrl(url, Alias, culture);
    }

    public IEnumerable<UrlInfo> GetOtherUrls(int id, Uri current) => [];

    public Task<UrlInfo?> GetPreviewUrlAsync(IContent content, string? culture, string? segment)
        => Task.FromResult<UrlInfo?>(null);
}

/// <summary>
///     Answers <c>/privatlivspolitik/</c> with the page of that name in the Footer-links folder. Runs
///     after Umbraco's own finders, so a page directly under Forside with the same name wins.
/// </summary>
public class FooterLinksContentFinder(
    IDocumentNavigationQueryService navigation,
    IPublishedContentCache cache) : IContentFinder
{
    public Task<bool> TryFindContent(IPublishedRequestBuilder request)
    {
        var segment = FooterLinks.SingleSegment(request.AbsolutePathDecoded);
        if (segment is null)
        {
            return Task.FromResult(false);
        }

        var home = IndexingGate.FindRoot(navigation, cache);
        var page = home is null
            ? null
            : FooterLinks.Pages(home).FirstOrDefault(p =>
                string.Equals(p.UrlSegment, segment, StringComparison.OrdinalIgnoreCase));

        if (page is null)
        {
            return Task.FromResult(false);
        }

        request.SetPublishedContent(page);
        return Task.FromResult(true);
    }
}

public class FooterLinksComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
    {
        builder.UrlProviders().Insert<FooterLinksUrlProvider>();
        builder.ContentFinders().Append<FooterLinksContentFinder>();
    }
}
