namespace JeInnovation.Web.Site.Settings;

/// <summary>
///     The property aliases on the Forside node's "Indstillinger" tab - the single place the
///     company's own data lives. The seeder creates these properties, <see cref="SiteSettings" /> reads them,
///     and the test suite fails if a view or a block reaches for one of them directly: a value that
///     exists in two places is a value that will drift.
/// </summary>
public static class SettingsAliases
{
    // ---- contact ----
    public const string Phone = "phone";
    public const string Email = "email";

    // ---- where the company is ----
    public const string Address = "address";
    public const string PostalCode = "postalCode";
    public const string City = "city";
    public const string Latitude = "latitude";
    public const string Longitude = "longitude";

    // ---- who it is ----
    public const string SiteName = "siteName";
    public const string LegalName = "legalName";
    public const string SiteDescription = "siteDescription";
    public const string Cvr = "cvr";

    // ---- social ----
    public const string InstagramUrl = "instagramUrl";
    public const string InstagramHandle = "instagramHandle";
    public const string FacebookUrl = "facebookUrl";

    // ---- the five colours at the top of the "Udseende" tab ----
    public const string ColorBackground = "colorBackground";
    public const string ColorText = "colorText";
    public const string ColorAccent = "colorAccent";
    public const string ColorSurface = "colorSurface";
    public const string ColorLink = "colorLink";

    // ---- search and sharing defaults ----
    public const string AllowIndexing = "allowIndexing";
    public const string TitleTemplate = "titleTemplate";
    public const string DefaultShareImage = "defaultShareImage";

    // ---- the round button at the right of the menu ("Book et møde") ----
    public const string HeaderButton = "headerButton";

    // ---- legal pages ----
    public const string PrivacyPage = "privacyPage";
    public const string CookiePage = "cookiePage";

    // ---- statistics and cookies ----
    public const string GoogleTagId = "googleTagId";
    public const string ConsentText = "consentText";

    /// <summary>Every alias above, for the tests that police the rule.</summary>
    public static readonly IReadOnlyList<string> All =
    [
        Phone, Email,
        Address, PostalCode, City, Latitude, Longitude,
        SiteName, LegalName, SiteDescription, Cvr,
        InstagramUrl, InstagramHandle, FacebookUrl,
        ColorBackground, ColorText, ColorAccent, ColorSurface, ColorLink,
        AllowIndexing, TitleTemplate, DefaultShareImage, HeaderButton,
        PrivacyPage, CookiePage,
        GoogleTagId, ConsentText,
    ];
}

/// <summary>
///     Property aliases on the review rows of the "Anmeldelser" block: a quote typed in by the
///     editor, who said it, and their company or role.
/// </summary>
public static class ReviewAliases
{
    public const string Text = "text";
    public const string Name = "name";
    public const string Role = "role";
}
