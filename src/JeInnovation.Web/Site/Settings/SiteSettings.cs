using JeInnovation.Web.Site.Analytics;
using JeInnovation.Web.Site.Seeding;
using JeInnovation.Web.Site.Seo;
using JeInnovation.Web.Site.Theme;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Extensions;

namespace JeInnovation.Web.Site.Settings;

/// <summary>
///     Everything the company enters once, read from the Forside node. Every page, partial and block
///     reaches the company's data through here and never through a property alias of its own, so the
///     phone number, the address and the e-mail cannot end up in two places that drift apart.
///     <para>
///         Every string member returns null rather than "" for a field the customer has not filled
///         in, so a template can use <c>is not null</c> as its "render this element" test and a blank
///         field means a missing element rather than an empty one.
///     </para>
/// </summary>
public class SiteSettings
{
    private readonly IPublishedContent _root;

    private SiteSettings(IPublishedContent root) => _root = root;

    /// <summary>
    ///     The settings for whichever page is being rendered. Walks to the site root, which is an
    ///     in-memory lookup in Umbraco's published cache - no caching layer of our own.
    /// </summary>
    public static SiteSettings For(IPublishedContent node) => new(node.Root());

    /// <summary>The Forside node itself, for templates that need its URL or children.</summary>
    public IPublishedContent Root => _root;

    public string? Phone => Text(SettingsAliases.Phone);
    public string? Email => Text(SettingsAliases.Email);

    public string? Address => Text(SettingsAliases.Address);
    public string? PostalCode => Text(SettingsAliases.PostalCode);
    public string? City => Text(SettingsAliases.City);
    public decimal? Latitude => Number(SettingsAliases.Latitude);
    public decimal? Longitude => Number(SettingsAliases.Longitude);

    public string? SiteName => Text(SettingsAliases.SiteName) ?? _root.Name;
    public string? LegalName => Text(SettingsAliases.LegalName);
    public string? SiteDescription => Text(SettingsAliases.SiteDescription);
    public string? Cvr => Text(SettingsAliases.Cvr);

    public string? InstagramUrl => Text(SettingsAliases.InstagramUrl);
    public string? InstagramHandle => Text(SettingsAliases.InstagramHandle);
    public string? FacebookUrl => Text(SettingsAliases.FacebookUrl);

    /// <summary>"Vis sitet i Google og AI": off until ticked, so a test URL is never indexed.</summary>
    public bool AllowIndexing => _root.Value<bool>(SettingsAliases.AllowIndexing);

    public string? TitleTemplate => Text(SettingsAliases.TitleTemplate);
    public MediaWithCrops? DefaultShareImage => _root.Value<MediaWithCrops>(SettingsAliases.DefaultShareImage);

    /// <summary>The round button at the right of the menu, e.g. "Book et møde" to Kontakt. Null = no button.</summary>
    public Link? HeaderButton => _root.Value<Link>(SettingsAliases.HeaderButton);

    public IPublishedContent? PrivacyPage => _root.Value<IPublishedContent>(SettingsAliases.PrivacyPage);

    /// <summary>
    ///     Where the contact form's privacy line links: the page picked on Forside, or else the cookie
    ///     and privacy policy the seeder wrote into Footer-links, while it is still there.
    /// </summary>
    public IPublishedContent? PrivacyInfoPage =>
        PrivacyPage ?? FooterLinks.Pages(_root).FirstOrDefault(page => page.Key == SiteSeedKeys.PolicyPage);
    /// <summary>An optional cookie policy page; the popup's "Vis detaljer" lists the cookies either way.</summary>
    public IPublishedContent? CookiePage => _root.Value<IPublishedContent>(SettingsAliases.CookiePage);

    /// <summary>
    ///     Where the cookie popup's "Læs mere om cookies" goes: the page picked on Forside, or else the
    ///     cookie and privacy policy the seeder wrote into Footer-links, while it is still there.
    /// </summary>
    public IPublishedContent? CookieInfoPage =>
        CookiePage ?? FooterLinks.Pages(_root).FirstOrDefault(page => page.Key == SiteSeedKeys.PolicyPage);

    /// <summary>
    ///     The Google Analytics / Tag Manager ID, or null when none (or none in a valid shape) is set.
    ///     Null means no statistics yet; the cookie banner is shown either way.
    /// </summary>
    public GoogleTag? GoogleTag => GoogleTag.Parse(Text(SettingsAliases.GoogleTagId));

    /// <summary>What the cookie banner says. The editor can word it; this is the default.</summary>
    public string ConsentText => Text(SettingsAliases.ConsentText)
        ?? "Nødvendige cookies får sitet til at virke. Med jeres samtykke bruger vi også Google Analytics "
           + "til statistik. Vælg selv, hvad I vil tillade — I kan altid ændre det under Cookieindstillinger "
           + "nederst på siden.";

    /// <summary>
    ///     The five colours from the "Udseende" tab. A blank or unreadable field is the Skovgrøn colour, so
    ///     a fresh install and a typo both render the design the customer approved.
    /// </summary>
    public ColorPalette Colors => ColorPalette.From(
        Text(SettingsAliases.ColorBackground),
        Text(SettingsAliases.ColorText),
        Text(SettingsAliases.ColorAccent),
        Text(SettingsAliases.ColorSurface),
        Text(SettingsAliases.ColorLink));

    /// <summary>"Vejnavn 1, 1234 By", or as much of it as has been filled in.</summary>
    public string? FullAddress
    {
        get
        {
            var town = string.Join(" ", new[] { PostalCode, City }.Where(part => part is not null));
            var parts = new[] { Address, town.Length > 0 ? town : null }.Where(part => part is not null);
            var full = string.Join(", ", parts);

            return full.Length > 0 ? full : null;
        }
    }

    /// <summary>
    ///     The company as the structured-data and llms.txt builders want it. <paramref name="siteUrl" />
    ///     is the absolute site root, which only the request knows.
    /// </summary>
    public CompanyFacts Facts(string siteUrl) => new(
        Name: SiteName ?? "JE Innovation",
        LegalName: LegalName,
        Description: SiteDescription,
        Url: siteUrl,
        Phone: Phone,
        Email: Email,
        Street: Address,
        PostalCode: PostalCode,
        City: City,
        Latitude: Latitude,
        Longitude: Longitude,
        ImageUrl: DefaultShareImage?.Url(mode: UrlMode.Absolute),
        SocialUrls: new[] { InstagramUrl, FacebookUrl }.Where(u => u is not null).Select(u => u!).ToArray());

    private string? Text(string alias)
    {
        var value = _root.Value<string>(alias);

        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    /// <summary>
    ///     Coordinates are stored as text: they are pasted out of Google Maps, and a text field needs
    ///     no data type of its own. Both "55.4033" and the Danish "55,4033" parse, so an editor who
    ///     types the comma their keyboard gives them is not silently wrong.
    /// </summary>
    private decimal? Number(string alias)
    {
        var raw = Text(alias)?.Replace(',', '.');

        return decimal.TryParse(
            raw,
            System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture,
            out var value) && value != 0m
            ? value
            : null;
    }
}
