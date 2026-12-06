using JeInnovation.Web.Site.Seeding;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Extensions;

namespace JeInnovation.Web.Site;

/// <summary>
///     The rules behind the generated header and footer menus. The menu is built from the front
///     page's children so that creating a page puts it in the menu with no developer involved - which
///     also means anything published under Forside would show up unless it is ruled out here.
/// </summary>
public static class SiteNavigation
{
    /// <summary>
    ///     Document types that are never menu items, whatever the editor does. The 404 page is the
    ///     one that matters: it lives under Forside like any other page, it carries no
    ///     <c>hideFromNavigation</c> property, and a missing boolean property reads as false - so
    ///     without this it appears in every menu on the site as a link to a 404.
    /// </summary>
    internal static readonly string[] NeverInMenu =
    [
        SiteSchema.DocTypes.NotFoundPage,
        SiteSchema.DocTypes.FooterLinks,
        .. SiteSchema.PrivateDocTypes,
    ];

    /// <summary>Whether a node belongs in the header and footer menus.</summary>
    /// <param name="docTypeAlias">The node's document type.</param>
    /// <param name="hideFromNavigation">The editor's own toggle.</param>
    /// <param name="isVisible">Umbraco's <c>umbracoNaviHide</c> convention.</param>
    public static bool ShowsInMenu(string docTypeAlias, bool hideFromNavigation, bool isVisible)
        => isVisible
           && hideFromNavigation is false
           && NeverInMenu.Contains(docTypeAlias, StringComparer.Ordinal) is false;

    /// <summary>
    ///     Whether a menu item is the page the visitor is on, or one of its ancestors.
    ///     <para>
    ///         The path is compared segment by segment. A substring check would mark node 105 as
    ///         current on a page whose path contains 1057.
    ///     </para>
    /// </summary>
    public static bool IsCurrent(string? path, int itemId)
        => string.IsNullOrEmpty(path) is false
           && path.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
               .Contains(itemId.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparer.Ordinal);

    /// <summary>The menu items under the front page, in the editor's own order.</summary>
    public static IReadOnlyList<IPublishedContent> MenuItems(IPublishedContent home)
        => home.Children()
            .Where(child => ShowsInMenu(
                child.ContentType.Alias,
                child.Value<bool>(SiteSchema.Props.HideFromNavigation),
                child.IsVisible()))
            .ToArray();

    /// <summary>
    ///     What drops down under a menu item: the cards of the page's first Kortgitter, and the page
    ///     picked as the dark card on the right. Null when the page has not ticked "Vis mega-menu" or
    ///     has no cards to show - the item is then an ordinary link.
    /// </summary>
    public static MegaMenu? MegaMenuFor(IPublishedContent item)
    {
        if (item.Value<bool>(SiteSchema.Props.ShowMegaMenu) is false)
        {
            return null;
        }

        var grid = Seo.PageSeo.Blocks(item).FirstOrDefault(b => b.Content.ContentType.Alias == "cardGridBlock");
        var cards = grid is null
            ? []
            : Seo.PageSeo.Rows(grid.Content, "cards")
                .Select(row => new MegaMenuCard(
                    row.Content.Value<string>("kicker"),
                    row.Content.Value<string>("title") ?? string.Empty,
                    row.Content.Value<string>("text"),
                    row.Content.Value<Umbraco.Cms.Core.Models.Link>("link")?.Url ?? item.Url()))
                .ToArray();

        if (cards.Length == 0)
        {
            return null;
        }

        var feature = item.Value<IPublishedContent>(SiteSchema.Props.MenuFeature);

        return new MegaMenu(cards, feature, FeatureTitle(feature), item.Value<string>(SiteSchema.Props.MenuFeatureText));
    }

    /// <summary>The dark card's title: the picked page's hero heading without its full stop, or its name.</summary>
    private static string? FeatureTitle(IPublishedContent? page)
    {
        if (page is null)
        {
            return null;
        }

        var heading = Seo.PageSeo.Blocks(page)
            .Where(b => b.Content.ContentType.Alias == "heroBlock")
            .Select(b => b.Content.Value<string>("heading"))
            .FirstOrDefault(h => string.IsNullOrWhiteSpace(h) is false);

        return heading?.Trim().TrimEnd('.') ?? page.Name;
    }

    /// <summary>Whether this menu item is the current page or an ancestor of it.</summary>
    public static bool IsCurrent(IPublishedContent current, IPublishedContent item)
        => current.Key == item.Key || IsCurrent(current.Path, item.Id);
}

/// <summary>A mega-menu: its cards, and the page shown as the dark card on the right (if any).</summary>
public sealed record MegaMenu(
    IReadOnlyList<MegaMenuCard> Cards,
    IPublishedContent? Feature,
    string? FeatureTitle,
    string? FeatureLinkText);

/// <summary>One card in a mega-menu, taken from a card in the page's Kortgitter.</summary>
public sealed record MegaMenuCard(string? Kicker, string Title, string? Text, string Url);
