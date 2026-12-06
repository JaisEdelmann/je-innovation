using System.Globalization;
using System.Security;
using System.Text;
using JeInnovation.Web.Site.Seeding;

namespace JeInnovation.Web.Site.Seo;

/// <summary>
///     The rules behind <c>/sitemap.xml</c>, kept apart from Umbraco so they can be tested. The
///     endpoint (DiscoveryEndpoints) turns the published tree into <see cref="Page" />s and asks
///     this class which of them a search engine should be sent to.
///     <para>
///         Only pages a visitor can reach from the site go in: the front page, the pages in the
///         menu (the same rules as the header, <see cref="SiteNavigation.ShowsInMenu" />) and the
///         pages beneath them that have an address of their own, and the pages in the Footer-links
///         folder. Left out: anything hidden from the menu or from search, the 404 page and every
///         node without a template, which is content and not a page.
///     </para>
/// </summary>
public static class Sitemap
{
    /// <summary>
    ///     Document types that are never sent to a search engine, nor anything beneath them: the 404
    ///     page answers missing URLs only, and the henvendelser from the contact form are private.
    /// </summary>
    internal static readonly string[] NeverListed =
    [
        SiteSchema.DocTypes.NotFoundPage,
        .. SiteSchema.PrivateDocTypes,
    ];

    /// <summary>A published node, as much of it as the rules need.</summary>
    /// <param name="Path">The site-relative URL, e.g. <c>/ydelser/</c>.</param>
    /// <param name="HasTemplate">False for a node that is content only and has no page to show.</param>
    public sealed record Page(
        string DocType,
        string Path,
        bool HasTemplate,
        bool HideFromSearch,
        bool HideFromNavigation,
        bool IsVisible,
        DateTime LastModified,
        IReadOnlyList<Page> Children);

    public sealed record Entry(string Path, DateTime LastModified);

    /// <summary>The pages to list, front page first, then the menu in the editor's order, each followed by its own pages.</summary>
    public static IReadOnlyList<Entry> Entries(Page home)
    {
        var entries = new List<Entry>();

        if (Listable(home))
        {
            entries.Add(new Entry(home.Path, home.LastModified));
        }

        foreach (var menuPage in home.Children.Where(child =>
                     SiteNavigation.ShowsInMenu(child.DocType, child.HideFromNavigation, child.IsVisible)))
        {
            AddBranch(menuPage, entries);
        }

        // The pages linked in the footer (privatlivspolitik and the like) are reachable from every
        // page, so they are listed too - the folder that holds them is not.
        foreach (var folder in home.Children.Where(child =>
                     child.DocType == SiteSchema.DocTypes.FooterLinks && child.IsVisible))
        {
            foreach (var footerPage in folder.Children)
            {
                AddBranch(footerPage, entries);
            }
        }

        return entries;
    }

    private static void AddBranch(Page page, List<Entry> entries)
    {
        if (NeverListed.Contains(page.DocType, StringComparer.Ordinal) || page.IsVisible is false)
        {
            return;
        }

        if (Listable(page))
        {
            entries.Add(new Entry(page.Path, page.LastModified));
        }

        foreach (var child in page.Children)
        {
            AddBranch(child, entries);
        }
    }

    private static bool Listable(Page page)
        => page.HasTemplate
           && page.HideFromSearch is false
           && NeverListed.Contains(page.DocType, StringComparer.Ordinal) is false;

    /// <summary>The sitemaps.org XML for <paramref name="entries" />, with absolute URLs on <paramref name="siteUrl" />.</summary>
    public static string Xml(IEnumerable<Entry> entries, string siteUrl)
    {
        var root = siteUrl.TrimEnd('/');
        var xml = new StringBuilder();

        xml.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n");
        xml.Append("<urlset xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\">\n");
        foreach (var entry in entries)
        {
            var path = entry.Path.StartsWith('/') ? entry.Path : "/" + entry.Path;
            xml.Append("  <url>\n");
            xml.Append($"    <loc>{SecurityElement.Escape(root + path)}</loc>\n");
            xml.Append($"    <lastmod>{entry.LastModified.ToUniversalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}</lastmod>\n");
            xml.Append("  </url>\n");
        }

        xml.Append("</urlset>\n");

        return xml.ToString();
    }
}
