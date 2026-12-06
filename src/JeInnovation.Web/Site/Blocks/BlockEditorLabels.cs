using JeInnovation.Web.Site.Seeding;

namespace JeInnovation.Web.Site.Blocks;

/// <summary>
///     What each block is called in the backoffice list: the kind of block, then the words that tell
///     one block of that kind from the next - "Kort · Hosting", "Billedbånd · Hjemmesider der
///     holder". Without it Umbraco shows only the type's name, and a card grid reads "Kort"
///     eight times.
///     <para>
///         The templates are Umbraco Flavoured Markdown: <c>{=alias}</c> is the value of that
///         property on the block, and <c>| truncate:n</c> keeps a long quote to one line. The seeder
///         writes a label only onto a block that has none, so one the editor changed in the
///         backoffice stays hers.
///     </para>
/// </summary>
public static class BlockEditorLabels
{
    private const string Separator = " · ";

    private static readonly IReadOnlyDictionary<string, string> Details = new Dictionary<string, string>
    {
        // Rows inside a block
        [SiteSchema.Rows.Button] = "{=text}",
        [SiteSchema.Rows.Bullet] = "{=text}",
        [SiteSchema.Rows.Card] = "{=kicker} {=title}",
        [SiteSchema.Rows.Review] = "{=name} – {=text | truncate:40}",
        [SiteSchema.Rows.Gallery] = "{=imageAlt}{=quote | truncate:40}",
        [SiteSchema.Rows.Timeline] = "{=period} {=heading}",
        [SiteSchema.Rows.Value] = "{=title}",
        [SiteSchema.Rows.Faq] = "{=question}",
        [SiteSchema.Rows.Anchor] = "{=text}",
        [SiteSchema.Rows.Fact] = "{=label}: {=value}",
        [SiteSchema.Rows.Price] = "{=label} – {=amount}",

        // The page's blocks
        ["heroBlock"] = "{=heading}",
        ["textImagesBlock"] = "{=heading}",
        ["showcaseBlock"] = "{=heading}",
        ["featureSplitBlock"] = "{=heading}",
        ["cardGridBlock"] = "{=heading}",
        ["priceCardsBlock"] = "{=heading}",
        ["quoteBlock"] = "{=quote | truncate:50}",
        ["imageBandBlock"] = "{=text | truncate:50}",
        ["reviewsBlock"] = "{=heading}",
        ["galleryBlock"] = "{=heading}",
        ["timelineBlock"] = "{=heading}",
        ["valuesBlock"] = "{=heading}",
        ["faqBlock"] = "{=heading}",
        ["contactBlock"] = "{=infoHeading}",
        ["ctaBlock"] = "{=heading}",
        ["cookieListBlock"] = "{=heading}",
    };

    /// <summary>
    ///     The label for a block of this element type, e.g. <c>"Kort · {=title}"</c>, or just the
    ///     name for a block with nothing to tell it apart (the anchor menu).
    /// </summary>
    public static string For(string elementAlias, string elementName) =>
        Details.TryGetValue(elementAlias, out var detail) ? elementName + Separator + detail : elementName;

    /// <summary>The element aliases that carry a detail, for the test that keeps this list complete.</summary>
    public static IReadOnlyCollection<string> Aliases => Details.Keys.ToArray();
}
