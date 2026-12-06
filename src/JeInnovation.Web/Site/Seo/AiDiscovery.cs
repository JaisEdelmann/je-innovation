using System.Text;

namespace JeInnovation.Web.Site.Seo;

/// <summary>
///     The two plain-text files search engines and generative engines look for. Both are generated
///     from the content, so neither can go stale, and both are gated on <see cref="IndexingGate" /> -
///     a temporary URL invites nobody.
/// </summary>
public static class AiDiscovery
{
    /// <summary>
    ///     The crawlers that train on or answer from web content. Each is named explicitly so the
    ///     site's permission is unambiguous rather than inherited from the wildcard rule.
    /// </summary>
    public static readonly IReadOnlyList<string> AiUserAgents =
    [
        "GPTBot",
        "OAI-SearchBot",
        "ChatGPT-User",
        "ClaudeBot",
        "Claude-User",
        "PerplexityBot",
        "Google-Extended",
        "Applebot-Extended",
        "CCBot",
        "Bingbot",
    ];

    /// <summary>
    ///     Document types llms.txt never lists: the 404 page, the Footer-links folder (its pages are
    ///     listed, the folder is not a page) and the henvendelser from the contact form.
    /// </summary>
    internal static readonly string[] NeverInLlmsTxt =
    [
        Seeding.SiteSchema.DocTypes.NotFoundPage,
        Seeding.SiteSchema.DocTypes.FooterLinks,
        .. Seeding.SiteSchema.PrivateDocTypes,
    ];

    /// <summary>Whether a published node of this document type may be listed in llms.txt.</summary>
    public static bool IsListedInLlmsTxt(string docTypeAlias)
        => NeverInLlmsTxt.Contains(docTypeAlias, StringComparer.Ordinal) is false;

    /// <summary>
    ///     robots.txt. While <paramref name="allowIndexing" /> is false the answer is a flat refusal
    ///     for everyone - no AI exception, no sitemap pointer - so a staging URL cannot be indexed or
    ///     scraped. LF line endings on every platform, because a CRLF robots.txt is parsed loosely by
    ///     some crawlers and strictly by others.
    /// </summary>
    public static string RobotsTxt(bool allowIndexing, string siteUrl)
    {
        if (allowIndexing is false)
        {
            return "User-agent: *\nDisallow: /\n";
        }

        var root = siteUrl.TrimEnd('/');
        var robots = new StringBuilder();

        robots.Append("User-agent: *\n");
        robots.Append("Disallow: /umbraco/\n");
        robots.Append("Disallow: /install/\n");
        robots.Append('\n');

        robots.Append("# Generative engines are welcome to read and cite the site's own pages.\n");
        foreach (var agent in AiUserAgents)
        {
            robots.Append($"User-agent: {agent}\n");
            robots.Append("Allow: /\n");
            robots.Append("Disallow: /umbraco/\n");
            robots.Append('\n');
        }

        // The sitemap is served by the same gate (DiscoveryEndpoints.MapSitemapXml), so this line
        // never points a crawler at a 404.
        robots.Append($"Sitemap: {root}/sitemap.xml\n");
        robots.Append($"# Oversigt for sprogmodeller: {root}/llms.txt\n");

        return robots.ToString();
    }

    /// <summary>
    ///     llms.txt: the company stated plainly, for a model that has one chance to get the facts
    ///     right. Everything comes from the Forside node and the page tree; a field the customer has
    ///     not filled in is left out rather than printed empty.
    /// </summary>
    public static string LlmsTxt(
        CompanyFacts facts,
        string? keyFacts,
        IReadOnlyList<(string Title, string Url, string? Summary)> pages)
    {
        var llms = new StringBuilder();

        llms.Append($"# {facts.Name}\n\n");

        if (Clean(facts.Description) is { } description)
        {
            llms.Append($"> {description}\n\n");
        }

        if (Clean(keyFacts) is { } key)
        {
            llms.Append($"{key}\n\n");
        }

        llms.Append("## Fakta\n\n");
        Fact(llms, "Adresse", Address(facts));
        Fact(llms, "Telefon", facts.Phone);
        Fact(llms, "E-mail", facts.Email);
        Fact(llms, "Hjemmeside", facts.Url);

        if (pages.Count > 0)
        {
            llms.Append("\n## Sider\n\n");
            foreach (var (title, url, summary) in pages)
            {
                llms.Append(Clean(summary) is { } text
                    ? $"- [{title}]({url}): {text}\n"
                    : $"- [{title}]({url})\n");
            }
        }

        return llms.ToString();
    }

    private static void Fact(StringBuilder llms, string label, string? value)
    {
        if (Clean(value) is { } text)
        {
            llms.Append($"- {label}: {text}\n");
        }
    }

    private static string? Address(CompanyFacts facts)
    {
        var street = Clean(facts.Street);
        if (street is null)
        {
            return null;
        }

        var town = string.Join(" ", new[] { Clean(facts.PostalCode), Clean(facts.City) }.Where(p => p is not null));

        return town.Length > 0 ? $"{street}, {town}" : street;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
