using System.Text.RegularExpressions;
using JeInnovation.Web.Site.Seeding;
using JeInnovation.Web.Site.Settings;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Strings;
using Umbraco.Cms.Core.Models.Blocks;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Extensions;

namespace JeInnovation.Web.Site.Seo;

/// <summary>
///     The glue between a published page and the pure SEO logic: collects the inheritance chain, the
///     breadcrumb, the page's own first text and image, and the FAQ questions, then hands them to
///     <see cref="SeoResolver" /> and <see cref="HeadModel" />.
/// </summary>
public static class PageSeo
{
    private static readonly Regex Tags = new("<.*?>", RegexOptions.Singleline);

    /// <summary>
    ///     The page itself, then its ancestors nearest-first, then the root - exactly the order
    ///     <see cref="SeoResolver" /> resolves in.
    /// </summary>
    public static IReadOnlyList<SeoValues> Chain(IPublishedContent page)
        => new[] { page }
            .Concat(page.Ancestors())
            .Select(node => new SeoValues(
                NodeName: node.Name,
                MetaTitle: node.Value<string>(SiteSchema.Props.MetaTitle),
                MetaDescription: node.Value<string>(SiteSchema.Props.MetaDescription),
                ShareImage: node.Value<MediaWithCrops>(SiteSchema.Props.ShareImage)?.Url(mode: UrlMode.Absolute),
                CanonicalUrl: node.Value<string>(SiteSchema.Props.CanonicalUrl),
                KeyFacts: node.Value<string>(SiteSchema.Props.KeyFacts),
                HideFromSearch: node.Value<bool>(SiteSchema.Props.HideFromSearch)))
            .ToArray();

    /// <summary>
    ///     "Forside / Ydelser / Hosting" for the page itself - relative URLs, so the host name
    ///     is not baked into the markup. Empty on the front page, which is its own root.
    /// </summary>
    public static IReadOnlyList<(string Name, string Url)> Breadcrumb(IPublishedContent page)
        => Crumbs(page, UrlMode.Relative);

    /// <summary>
    ///     The same trail with absolute URLs, which is what <c>BreadcrumbList</c> JSON-LD requires.
    /// </summary>
    public static IReadOnlyList<(string Name, string Url)> BreadcrumbAbsolute(IPublishedContent page)
        => Crumbs(page, UrlMode.Absolute);

    private static IReadOnlyList<(string Name, string Url)> Crumbs(IPublishedContent page, UrlMode mode)
        => page.Level <= 1
            ? []
            : page.Ancestors()
                // The Footer-links folder only holds pages; it has no address of its own to link to.
                .Where(node => node.ContentType.Alias != SiteSchema.DocTypes.FooterLinks)
                .Reverse()
                .Concat([page])
                .Select(node => (node.Name, node.Url(mode: mode)))
                .ToArray();

    /// <summary>Every question and answer on the page, from every FAQ block it carries.</summary>
    public static IReadOnlyList<(string Question, string Answer)> FaqItems(IPublishedContent page)
        => Blocks(page)
            .Where(block => block.Content.ContentType.Alias == "faqBlock")
            .SelectMany(block => Rows(block.Content, "items"))
            .Select(row => (
                Question: row.Content.Value<string>("question") ?? string.Empty,
                Answer: Plain(row.Content.Value<IHtmlEncodedString>("answer")?.ToHtmlString())))
            .Where(item => item.Question.Length > 0)
            .ToArray();

    /// <summary>The head for one page, ready for <c>_Head.cshtml</c> to render.</summary>
    public static HeadModel Head(
        IPublishedContent page,
        SiteSettings settings,
        string siteUrl,
        string? ownSummary = null)
    {
        var derived = new SeoDerived(
            NodeName: page.Name,
            NodeUrl: page.Url(mode: UrlMode.Absolute),
            FirstTextBlock: FirstText(page),
            FirstImage: FirstImage(page),
            TitleTemplate: settings.TitleTemplate,
            SiteDescription: settings.SiteDescription,
            DefaultShareImage: settings.DefaultShareImage?.Url(mode: UrlMode.Absolute),
            OwnSummary: ownSummary);

        return HeadModel.For(new HeadInput(
            DocTypeAlias: page.ContentType.Alias,
            Seo: SeoResolver.Resolve(Chain(page), derived),
            Facts: settings.Facts(siteUrl),
            Breadcrumb: BreadcrumbAbsolute(page),
            Faq: FaqItems(page)));
    }

    /// <summary>Every block on the page, in reading order.</summary>
    public static IEnumerable<BlockListItem> Blocks(IPublishedContent page)
        => (IEnumerable<BlockListItem>?)page.Value<BlockListModel>(SiteSchema.Props.Blocks) ?? [];

    /// <summary>The rows of a nested block list inside a block.</summary>
    public static IEnumerable<BlockListItem> Rows(IPublishedElement block, string alias)
        => (IEnumerable<BlockListItem>?)block.Value<BlockListModel>(alias) ?? [];

    /// <summary>
    ///     The first words the page actually shows, used as the meta description when nothing better
    ///     has been written. Markup is stripped, because a description is text, not HTML.
    /// </summary>
    private static string? FirstText(IPublishedContent page)
        => Blocks(page)
            .Select(block => Plain(
                block.Content.Value<IHtmlEncodedString>("text")?.ToHtmlString()
                ?? block.Content.Value<string>("text")
                ?? block.Content.Value<string>("quote")))
            .FirstOrDefault(text => text.Length > 0);

    /// <summary>The first picture the page actually shows, used as the sharing image.</summary>
    private static string? FirstImage(IPublishedContent page)
    {
        foreach (var block in Blocks(page))
        {
            var single = block.Content.Value<MediaWithCrops>("image")?.Url(mode: UrlMode.Absolute);
            if (single is not null)
            {
                return single;
            }

            var many = block.Content.Value<IEnumerable<MediaWithCrops>>("images")?.FirstOrDefault();
            if (many is not null)
            {
                return many.Url(mode: UrlMode.Absolute);
            }
        }

        return null;
    }

    private static string Plain(string? html)
        => string.IsNullOrWhiteSpace(html)
            ? string.Empty
            : System.Net.WebUtility.HtmlDecode(Tags.Replace(html, " ")).Replace(' ', ' ').Trim();
}
