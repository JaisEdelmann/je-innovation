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
    private static readonly string[] NeverInMenu =
    [
        SiteSchema.DocTypes.NotFoundPage,
        SiteSchema.DocTypes.FooterLinks,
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

    /// <summary>Whether this menu item is the current page or an ancestor of it.</summary>
    public static bool IsCurrent(IPublishedContent current, IPublishedContent item)
        => current.Key == item.Key || IsCurrent(current.Path, item.Id);
}
