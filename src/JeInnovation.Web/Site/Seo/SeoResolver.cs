using System.Globalization;

namespace JeInnovation.Web.Site.Seo;

/// <summary>
///     Resolves the SEO/GEO fields for one page. The chain is the node itself, then its ancestors
///     nearest-first, then the site root. A value the editor typed is never overwritten; inheritance
///     only fills a blank.
///     <para>
///         Two fields deliberately do not inherit: the title, because every child would otherwise
///         carry its parent's words, and the canonical, because an inherited canonical points a page
///         at a different page. Both fall back to something derived from the page itself instead.
///     </para>
/// </summary>
public static class SeoResolver
{
    private const int DescriptionLength = 160;

    private const string FromSelf = "siden selv";
    private const string FromSummary = "sidens resumé";
    private const string FromContent = "udledt af indholdet";
    private const string Nothing = "(ingen)";

    public static ResolvedSeo Resolve(IReadOnlyList<SeoValues> chain, SeoDerived derived)
    {
        var node = chain.Count > 0 ? chain[0] : null;

        return new ResolvedSeo(
            Title: Title(node, derived),
            Description: Description(chain, derived) ?? string.Empty,
            ShareImage: ShareImage(chain, derived),
            CanonicalUrl: Clean(node?.CanonicalUrl) ?? derived.NodeUrl,
            KeyFacts: Inherited(chain, v => v.KeyFacts).Value,
            HideFromSearch: node?.HideFromSearch ?? false);
    }

    /// <summary>
    ///     What an "Arvede værdier" panel would print, in the order the fields appear on the tab:
    ///     each field's resolved value and where it comes from.
    ///     <para>
    ///         <b>Not surfaced in the backoffice yet.</b> The spec asked for a read-only panel on the
    ///         "Søgning og AI" tab; what ships instead is a description under every field saying what
    ///         a blank one inherits, because a real panel needs either a custom property editor (which
    ///         the no-frontend-build constraint rules out) or a save-time handler that resolves the
    ///         chain and writes it into a label property. This method is that panel's engine, kept and
    ///         tested so the remaining piece is wiring rather than logic.
    ///     </para>
    /// </summary>
    public static IReadOnlyList<SeoExplanation> Explain(IReadOnlyList<SeoValues> chain, SeoDerived derived)
    {
        var node = chain.Count > 0 ? chain[0] : null;

        var description = Inherited(chain, v => v.MetaDescription);
        var shareImage = Inherited(chain, v => v.ShareImage);
        var keyFacts = Inherited(chain, v => v.KeyFacts);

        return
        [
            new SeoExplanation("Titel", Title(node, derived),
                Clean(node?.MetaTitle) is not null ? FromSelf : FromContent),

            new SeoExplanation("Beskrivelse", Description(chain, derived) ?? Nothing,
                DescriptionSource(description.Source, node, derived)),

            new SeoExplanation("Delebillede", ShareImage(chain, derived) ?? Nothing,
                shareImage.Source ?? FromContent),

            new SeoExplanation("Canonical", Clean(node?.CanonicalUrl) ?? derived.NodeUrl,
                Clean(node?.CanonicalUrl) is not null ? FromSelf : FromContent),

            new SeoExplanation("Nøglefakta", keyFacts.Value ?? Nothing,
                keyFacts.Source ?? FromContent),
        ];
    }

    /// <summary>
    ///     Where the resolved description came from. The node's own field, then its summary, then
    ///     whatever the chain supplied, then the content - the same order <see cref="Description" />
    ///     resolves in, so the panel cannot disagree with the page.
    /// </summary>
    private static string DescriptionSource(string? chainSource, SeoValues? node, SeoDerived derived)
    {
        if (Clean(node?.MetaDescription) is not null)
        {
            return FromSelf;
        }

        return Clean(derived.OwnSummary) is not null ? FromSummary : chainSource ?? FromContent;
    }

    private static string Title(SeoValues? node, SeoDerived derived)
    {
        var own = Clean(node?.MetaTitle);
        if (own is not null)
        {
            return own;
        }

        var template = Clean(derived.TitleTemplate);
        if (template is null)
        {
            return derived.NodeName;
        }

        // A template without the {0} placeholder is used as written - the editor meant a fixed title.
        return template.Contains("{0}", StringComparison.Ordinal)
            ? string.Format(CultureInfo.InvariantCulture, template, derived.NodeName)
            : template;
    }

    private static string? Description(IReadOnlyList<SeoValues> chain, SeoDerived derived)
        => Clean(chain.Count > 0 ? chain[0].MetaDescription : null)
           ?? Shorten(Clean(derived.OwnSummary))
           ?? Inherited(chain, v => v.MetaDescription).Value
           ?? Shorten(Clean(derived.FirstTextBlock))
           ?? Clean(derived.SiteDescription);

    private static string? ShareImage(IReadOnlyList<SeoValues> chain, SeoDerived derived)
        => Inherited(chain, v => v.ShareImage).Value
           // The page's own first image says more about the page than a site-wide default does,
           // so it is preferred over defaultShareImage.
           ?? Clean(derived.FirstImage)
           ?? Clean(derived.DefaultShareImage);

    /// <summary>
    ///     The first non-blank value in the chain, and where it came from. The chain is already in
    ///     resolution order: the node, then ancestors nearest-first, then the root.
    /// </summary>
    private static (string? Value, string? Source) Inherited(
        IReadOnlyList<SeoValues> chain,
        Func<SeoValues, string?> field)
    {
        for (var i = 0; i < chain.Count; i++)
        {
            var value = Clean(field(chain[i]));
            if (value is not null)
            {
                return (value, i == 0 ? FromSelf : $"arvet fra {chain[i].NodeName}");
            }
        }

        return (null, null);
    }

    /// <summary>Trims, and treats whitespace-only as absent.</summary>
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>
    ///     Cuts a description to length on a word boundary and marks the cut, so a meta description
    ///     never ends mid-word.
    /// </summary>
    private static string? Shorten(string? text)
    {
        if (text is null || text.Length <= DescriptionLength)
        {
            return text;
        }

        var cut = text.LastIndexOf(' ', DescriptionLength);

        return (cut > 0 ? text[..cut] : text[..DescriptionLength]).TrimEnd(' ', ',', '.', ';') + "…";
    }
}
