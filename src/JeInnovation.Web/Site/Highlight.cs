using System.Net;
using Microsoft.AspNetCore.Html;

namespace JeInnovation.Web.Site;

/// <summary>
///     A heading with one part of it set off - the green gradient words on the dark hero ("der stiller
///     krav."), the green words on the light surface ("europæisk infrastruktur."). The editor writes
///     the whole heading in one field and repeats the words to set off in "Fremhævet del af
///     overskriften", so the heading reads as one sentence everywhere it is used (search results,
///     the backoffice list, a screen reader).
/// </summary>
public static class Highlight
{
    /// <summary>
    ///     The heading, HTML-encoded, with the last occurrence of <paramref name="part" /> wrapped in
    ///     <c>&lt;span class="hl"&gt;</c>. A blank part, or one that is not in the heading, leaves the
    ///     heading as it is - a typo never hides the heading.
    /// </summary>
    public static IHtmlContent Render(string? heading, string? part)
    {
        var text = heading ?? string.Empty;
        var mark = part?.Trim();
        var at = string.IsNullOrEmpty(mark) ? -1 : text.LastIndexOf(mark, StringComparison.Ordinal);

        if (at < 0)
        {
            return new HtmlString(WebUtility.HtmlEncode(text));
        }

        return new HtmlString(
            WebUtility.HtmlEncode(text[..at])
            + "<span class=\"hl\">" + WebUtility.HtmlEncode(mark) + "</span>"
            + WebUtility.HtmlEncode(text[(at + mark!.Length)..]));
    }
}
