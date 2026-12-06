namespace JeInnovation.Web.Site.Seo;

/// <summary>
///     The "Søgning og AI" fields as one node carries them. Every field is optional; a blank one is
///     filled in by <see cref="SeoResolver" /> from somewhere further up, never overwritten.
/// </summary>
/// <param name="NodeName">
///     The node's name in the backoffice. Carried so the "Arvede værdier" panel can say which page a
///     value was inherited from.
/// </param>
public record SeoValues(
    string NodeName,
    string? MetaTitle,
    string? MetaDescription,
    string? ShareImage,
    string? CanonicalUrl,
    string? KeyFacts,
    bool HideFromSearch);

/// <summary>
///     What can be derived from the page itself and from the site root when every field in the chain
///     is blank - the last line of defence against a page going out with no title or description.
/// </summary>
/// <param name="NodeName">The page's own name, used as the title's raw material.</param>
/// <param name="NodeUrl">The page's absolute URL, used as the canonical.</param>
/// <param name="FirstTextBlock">The first text the page actually shows, if any.</param>
/// <param name="FirstImage">The first image the page actually shows, if any.</param>
/// <param name="TitleTemplate">The root's template, e.g. "{0} — JE Innovation".</param>
/// <param name="SiteDescription">The root's one-line description of the company.</param>
/// <param name="DefaultShareImage">The root's fallback Open Graph image.</param>
public record SeoDerived(
    string NodeName,
    string NodeUrl,
    string? FirstTextBlock,
    string? FirstImage,
    string? TitleTemplate,
    string? SiteDescription,
    string? DefaultShareImage,
    /// <summary>
    ///     A summary the editor wrote for THIS page (no page type passes one today). It beats an
    ///     inherited description, because every child page would otherwise carry its parent's
    ///     words: one snippet in Google and one answer for an AI crawler, ten times over.
    /// </summary>
    string? OwnSummary = null);

/// <summary>
///     What the page actually renders. <see cref="Title" /> and <see cref="CanonicalUrl" /> are never
///     empty; the rest may be when there is genuinely nothing to say.
/// </summary>
public record ResolvedSeo(
    string Title,
    string Description,
    string? ShareImage,
    string CanonicalUrl,
    string? KeyFacts,
    bool HideFromSearch);

/// <summary>
///     One row of the read-only "Arvede værdier" panel: what a field will resolve to, and where it
///     comes from, so the editor can tell "tomt" from "nedarvet" without a custom property editor.
/// </summary>
public record SeoExplanation(string Field, string Value, string Source);
