using System.Text.Encodings.Web;
using System.Text.Unicode;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace JeInnovation.Web.Site.Seo;

/// <summary>
///     Everything a crawler or a generative engine needs to know about the company, read once from
///     the Forside node. Nullable members are the fields the customer may not have filled in; they are
///     omitted from the output rather than emitted empty.
/// </summary>
public record CompanyFacts(
    string Name,
    string? LegalName,
    string? Description,
    string Url,
    string? Phone,
    string? Email,
    string? Street,
    string? PostalCode,
    string? City,
    decimal? Latitude,
    decimal? Longitude,
    string? ImageUrl,
    IReadOnlyList<string> SocialUrls);

/// <summary>
///     Builds the JSON-LD the pages embed. Each method returns the JSON object only - the caller
///     wraps it in a script tag - or null when there is nothing worth emitting.
/// </summary>
public static class StructuredData
{
    private const string Context = "https://schema.org";

    private static readonly JsonSerializerOptions Options = new()
    {
        // Danish letters are written as themselves: the page is UTF-8, and \u-escaped output is
        // harder to read when debugging. The encoder still escapes <, > and & so the JSON can
        // never close the surrounding <script> element.
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = false,
    };

    /// <summary>
    ///     The company as a <c>ProfessionalService</c> - the schema.org LocalBusiness subtype for a
    ///     business that sells expertise, which is what a web agency is.
    /// </summary>
    public static string ProfessionalService(CompanyFacts facts)
        => Serialise(new Dictionary<string, object?>
        {
            ["@context"] = Context,
            ["@type"] = "ProfessionalService",
            ["name"] = facts.Name,
            ["description"] = Clean(facts.Description),
            ["url"] = facts.Url,
            ["telephone"] = Clean(facts.Phone),
            ["email"] = Clean(facts.Email),
            ["image"] = Clean(facts.ImageUrl),
            ["address"] = Address(facts),
            ["geo"] = Geo(facts),
            ["sameAs"] = facts.SocialUrls.Count > 0 ? facts.SocialUrls : null,
        });

    public static string Organization(CompanyFacts facts)
        => Serialise(new Dictionary<string, object?>
        {
            ["@context"] = Context,
            ["@type"] = "Organization",
            ["name"] = facts.Name,
            ["legalName"] = Clean(facts.LegalName),
            ["url"] = facts.Url,
            ["logo"] = Clean(facts.ImageUrl),
            ["address"] = Address(facts),
            ["telephone"] = Clean(facts.Phone),
            ["email"] = Clean(facts.Email),
            ["sameAs"] = facts.SocialUrls.Count > 0 ? facts.SocialUrls : null,
        });

    /// <summary>Null when the page has no FAQ block, so no empty FAQPage is published.</summary>
    public static string? FaqPage(IReadOnlyList<(string Question, string Answer)> items)
    {
        if (items.Count == 0)
        {
            return null;
        }

        return Serialise(new Dictionary<string, object?>
        {
            ["@context"] = Context,
            ["@type"] = "FAQPage",
            ["mainEntity"] = items.Select(item => new Dictionary<string, object?>
            {
                ["@type"] = "Question",
                ["name"] = item.Question,
                ["acceptedAnswer"] = new Dictionary<string, object?>
                {
                    ["@type"] = "Answer",
                    ["text"] = item.Answer,
                },
            }).ToArray(),
        });
    }

    /// <summary>Null on the front page, which has no breadcrumb.</summary>
    public static string? BreadcrumbList(IReadOnlyList<(string Name, string Url)> crumbs)
        => crumbs.Count == 0 ? null : Serialise(new Dictionary<string, object?>
        {
            ["@context"] = Context,
            ["@type"] = "BreadcrumbList",
            ["itemListElement"] = crumbs.Select((crumb, i) => new Dictionary<string, object?>
            {
                ["@type"] = "ListItem",
                ["position"] = i + 1,
                ["name"] = crumb.Name,
                ["item"] = crumb.Url,
            }).ToArray(),
        });

    private static Dictionary<string, object?> Address(CompanyFacts facts) => new()
    {
        ["@type"] = "PostalAddress",
        ["streetAddress"] = Clean(facts.Street),
        ["postalCode"] = Clean(facts.PostalCode),
        ["addressLocality"] = Clean(facts.City),
        ["addressCountry"] = "DK",
    };

    /// <summary>A position needs both coordinates; one on its own is not a location.</summary>
    private static Dictionary<string, object?>? Geo(CompanyFacts facts)
        => facts.Latitude is null || facts.Longitude is null
            ? null
            : new Dictionary<string, object?>
            {
                ["@type"] = "GeoCoordinates",
                ["latitude"] = facts.Latitude,
                ["longitude"] = facts.Longitude,
            };

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string Serialise(Dictionary<string, object?> value)
        => JsonSerializer.Serialize(Strip(value), Options);

    /// <summary>
    ///     Drops null entries. <see cref="JsonIgnoreCondition.WhenWritingNull" /> does not apply to
    ///     dictionary values, so the nulls are removed before serialising.
    /// </summary>
    private static Dictionary<string, object?> Strip(Dictionary<string, object?> value)
    {
        var stripped = new Dictionary<string, object?>();

        foreach (var (key, item) in value)
        {
            switch (item)
            {
                case null:
                    continue;
                case Dictionary<string, object?> nested:
                    stripped[key] = Strip(nested);
                    break;
                case object[] array:
                    stripped[key] = array
                        .Select(element => element is Dictionary<string, object?> d ? Strip(d) : element)
                        .ToArray();
                    break;
                default:
                    stripped[key] = item;
                    break;
            }
        }

        return stripped;
    }
}
