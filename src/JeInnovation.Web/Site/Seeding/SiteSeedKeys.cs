namespace JeInnovation.Web.Site.Seeding;

/// <summary>
///     Fixed keys for seeded content that is referenced from configuration or from the seeder's own
///     "ensure" steps. Because the key is assigned by the seeder it is identical on every install, so
///     <c>appsettings.json</c> can point at a node by key without anyone looking it up per environment.
/// </summary>
public static class SiteSeedKeys
{
    /// <summary>
    ///     Key of the 404 content node. Must match
    ///     <c>Umbraco:CMS:Content:Error404Collection[0]:ContentKey</c> in appsettings.json.
    /// </summary>
    public static readonly Guid NotFoundNode = new("b7e14a90-0000-4000-8000-000000000001");

    /// <summary>
    ///     Key of the "Footer-links" folder under Forside, whose pages are linked in the footer. The
    ///     seeder creates it once; what the editor puts in it stays as it is.
    /// </summary>
    public static readonly Guid FooterLinksFolder = new("b7e14a90-0000-4000-8000-000000000003");

    /// <summary>
    ///     Key of the "Cookie- og privatlivspolitik" page the seeder writes into Footer-links once. The
    ///     cookie popup's "Læs mere om cookies" links to it when no cookie page is picked on Forside.
    /// </summary>
    public static readonly Guid PolicyPage = new("b7e14a90-0000-4000-8000-000000000004");

    /// <summary>
    ///     Key of the "Henvendelser" folder under Forside, where every message from the contact form is
    ///     saved as an unpublished node. The seeder creates it, and the form recreates it if it was deleted.
    /// </summary>
    public static readonly Guid InquiriesFolder = new("b7e14a90-0000-4000-8000-000000000005");

    /// <summary>
    ///     Document type (and template) alias of the 404 page.
    /// </summary>
    public const string NotFoundDocTypeAlias = "notFoundPage";
}
