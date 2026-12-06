using System.Text.RegularExpressions;

namespace JeInnovation.Web.Site.Analytics;

/// <summary>
///     The Google tag the editor pasted into the Forside node: a Google Analytics 4 measurement ID
///     ("G-…"), a Google tag ID ("GT-…") or a Google Tag Manager container ("GTM-…").
///     <para>
///         The ID ends up inside a script URL, so it is only accepted in the exact shape Google
///         issues - anything else is treated as no tag at all, which also means no statistics and no
///         cookie banner. Lower case and stray spaces from a copy-paste are forgiven.
///     </para>
/// </summary>
public sealed partial record GoogleTag(string Id, bool IsTagManager)
{
    public static GoogleTag? Parse(string? raw)
    {
        var id = raw?.Trim().ToUpperInvariant();

        if (string.IsNullOrEmpty(id) || Shape().IsMatch(id) is false)
        {
            return null;
        }

        return new GoogleTag(id, id.StartsWith("GTM-", StringComparison.Ordinal));
    }

    [GeneratedRegex("^(G|GT|GTM)-[A-Z0-9]{4,20}$")]
    private static partial Regex Shape();
}
