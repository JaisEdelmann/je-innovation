namespace JeInnovation.Web.Site.Blocks;

/// <summary>
///     Which blocks bring their own outer element and their own spacing.
///     <para>
///         The mockup has two kinds of section. Most are <c>&lt;section class="section"&gt;</c>, whose
///         <c>padding-top: var(--section-gap)</c> supplies the air above them. A few - the quote band,
///         the full-width image band and the hero - are their own element with
///         <c>margin-top: var(--section-gap)</c> on it instead. Wrapping one of those in a
///         <c>.section</c> as well gives it the gap twice.
///     </para>
/// </summary>
public static class BlockSections
{
    /// <summary>
    ///     Blocks whose partial renders the mockup's own outer element, so the wrapper must not add
    ///     <c>.section</c> on top of it.
    /// </summary>
    private static readonly string[] SelfSpacing =
    [
        "heroBlock",
        "quoteBlock",
        "imageBandBlock",
        "anchorMenuBlock",
    ];

    /// <summary>Whether the block supplies its own outer element and spacing.</summary>
    public static bool IsSelfSpacing(string blockAlias)
        => SelfSpacing.Contains(blockAlias, StringComparer.Ordinal);

    /// <summary>
    ///     The class list for the <c>&lt;section&gt;</c> the wrapper renders around a block: empty for
    ///     a self-spacing block, and <c>section</c> plus any background flavour for the rest.
    /// </summary>
    public static string? SectionClass(string blockAlias, string? background, bool hideRule)
    {
        if (IsSelfSpacing(blockAlias))
        {
            return null;
        }

        var classes = new List<string> { "section" };

        switch (background)
        {
            case "tint":
                classes.Add("section--tint");
                break;
            case "accent":
                classes.Add("section--accent");
                break;
        }

        if (hideRule)
        {
            classes.Add("section--no-rule");
        }

        return string.Join(" ", classes);
    }
}
