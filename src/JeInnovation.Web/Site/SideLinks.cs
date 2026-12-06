using JeInnovation.Web.Site.Settings;

namespace JeInnovation.Web.Site;

/// <summary>
///     The link rows a block can show on its right-hand side (Citatbånd, Opfordring as "kort"). The
///     editor ticks which ones in "Links i højre side"; the addresses and numbers come from the
///     Forside node, so nothing is typed twice. A ticked row whose value is missing on Forside is
///     left out rather than drawn empty.
/// </summary>
public static class SideLinks
{
    /// <summary>The checkbox items, in the order the rows are drawn.</summary>
    public static readonly IReadOnlyList<string> Options = ["Instagram", "Facebook", "Telefon", "E-mail"];

    /// <param name="ButtonText">What a row says when drawn as a button: an e-mail address reads as a
    ///     call to action ("Send en mail") rather than the bare address.</param>
    public sealed record Row(string Label, string Value, string Href, bool External, string? ButtonText = null)
    {
        public string Button => ButtonText ?? Value;
    }

    public static IReadOnlyList<Row> For(IEnumerable<string>? ticked, SiteSettings settings)
    {
        var chosen = ticked?.ToHashSet(StringComparer.OrdinalIgnoreCase) ?? [];
        var rows = new List<Row>();

        foreach (var option in Options.Where(chosen.Contains))
        {
            Row? row = option switch
            {
                "Instagram" when settings.InstagramUrl is { } url
                    => new Row("Instagram", settings.InstagramHandle ?? "Instagram", url, External: true),
                "Facebook" when settings.FacebookUrl is { } url
                    => new Row("Facebook", settings.SiteName ?? "Facebook", url, External: true),
                "Telefon" when settings.Phone is { } phone
                    => new Row("Ring", phone, "tel:" + phone.Replace(" ", string.Empty), External: false),
                "E-mail" when settings.Email is { } email
                    => new Row("Skriv", email, "mailto:" + email, External: false, ButtonText: "Send en mail"),
                _ => null,
            };

            if (row is not null)
            {
                rows.Add(row);
            }
        }

        return rows;
    }
}
