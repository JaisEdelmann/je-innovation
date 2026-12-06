using JeInnovation.Web.Site.Settings;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Serialization;
using Umbraco.Cms.Core.Services;

namespace JeInnovation.Web.Site.Seeding;

/// <summary>
///     Writes the "Privatlivspolitik" page into the Footer-links folder - once, when the folder itself
///     is created, so a page the editor later edits or deletes is never written again.
///     <para>
///         The text is the approved design's privacy and cookie policy. The company's name, address,
///         CVR and e-mail are copied from the published Forside node at that moment. The list of
///         cookies is not text at all: it is the Cookieoversigt block, which reads
///         <see cref="Analytics.CookieCatalog" /> - the same list the cookie popup shows - so it stays
///         true when the site's cookies change. Its anchor is <c>#cookies</c>, which the footer's
///         "Cookiepolitik" link and the cookie popup point at.
///     </para>
/// </summary>
public class PolicyPage(IContentService contentService, IContentTypeService contentTypeService, IJsonSerializer json)
{
    public const string Name = "Privatlivspolitik";

    /// <summary>The anchor of the cookie section, linked from the footer and the cookie popup.</summary>
    public const string CookieAnchor = "cookies";

    public void Create(IContent home, IContent folder)
    {
        string Root(string alias, string fallback) =>
            home.GetValue<string>(alias, published: true) is { Length: > 0 } v ? v.Trim() : fallback;

        var name = Root(SettingsAliases.LegalName, Root(SettingsAliases.SiteName, "JE Innovation"));
        var cvr = Root(SettingsAliases.Cvr, "[CVR-NR]");
        var address = Root(SettingsAliases.Address, "[ADRESSE]");
        var email = Root(SettingsAliases.Email, "[E-MAIL]");

        var blocks = new BlockJson();

        blocks.Add(Key("heroBlock"), "heroBlock",
        [
            new Field("kicker", "Privatliv"),
            new Field("heading", "Privatlivs- og cookiepolitik."),
            new Field("headingHighlight", "cookiepolitik."),
            new Field("text", $"Sådan behandler {name} personoplysninger og bruger cookies på dette website. Kort, ærligt og uden småt."),
            new Field("height", Choice("halv")),
        ], Settings());

        blocks.Add(Key("timelineBlock"), "timelineBlock",
        [
            new Field("layout", Choice("afsnit")),
            new Field("items", Rows(SiteSchema.Rows.Timeline,
                Section("Dataansvarlig", "Hvem er vi",
                    $"{name}, CVR {cvr}, {address}. Har I spørgsmål til, hvordan vi behandler jeres oplysninger, kan I skrive til {email}."),
                Section("Oplysninger", "Hvad vi indsamler",
                    "Når I kontakter os via formularen, e-mail eller telefon, behandler vi de oplysninger, I selv giver os: navn, virksomhed, e-mail, telefonnummer og indholdet af jeres henvendelse. En henvendelse fra formularen gemmes med tidspunktet, den blev sendt, i websitets eget administrationssystem på serveren i Tyskland - den sendes ikke videre med e-mail eller til andre tjenester. Vi gemmer ikke jeres IP-adresse; den bruges kun et kvarter i serverens hukommelse til at bremse automatiseret spam. Vi indsamler ikke følsomme oplysninger."),
                Section("Formål", "Hvorfor og på hvilket grundlag",
                    "Vi bruger oplysningerne til at besvare jeres henvendelse, udarbejde tilbud og levere de aftalte ydelser. Grundlaget er vores legitime interesse i at besvare henvendelser og — når vi har en aftale — opfyldelse af kontrakten (GDPR art. 6, stk. 1, litra b og f)."),
                Section("Opbevaring", "Hvor længe",
                    "Henvendelser, der ikke fører til et samarbejde, sletter vi senest 6 måneder efter sidste kontakt. Oplysninger, der indgår i regnskabsmateriale, opbevarer vi efter bogføringslovens regler."),
                Section("Databehandlere", "Hvor data ligger",
                    "Websitet og dets data hostes på servere i Tyskland, inden for EU. Vi deler kun oplysninger med leverandører, der hjælper os med at drive sitet og virksomheden, og kun under en databehandleraftale. Vi overfører ikke personoplysninger til lande uden for EU/EØS."),
                Section("Rettigheder", "Jeres rettigheder",
                    $"I har ret til at få indsigt i de oplysninger, vi har om jer, og til at få dem rettet, slettet eller begrænset. I kan gøre indsigelse mod behandlingen og få jeres data udleveret. Skriv til {email}. I kan klage til Datatilsynet på datatilsynet.dk."))),
        ], Settings());

        blocks.Add(Key("cookieListBlock"), "cookieListBlock",
        [
            new Field("heading", "Cookiepolitik"),
            new Field("text", "Cookies er små tekstfiler, som gemmes i jeres browser. Vi sætter kun nødvendige cookies, indtil I selv har valgt andet. Statistik (Google Analytics) kræver jeres samtykke, og I kan til enhver tid trække det tilbage. Vi bruger ingen marketingcookies."),
            new Field("note", "Senest opdateret 6. december 2026."),
        ], Settings(label: "Cookies", anchorId: CookieAnchor));

        var page = contentService.Create(Name, folder.Key, SiteSchema.DocTypes.Page);
        page.Key = SiteSeedKeys.PolicyPage;
        page.SetValue(SiteSchema.Props.Blocks, blocks.ToJson(json));
        page.SetValue(SiteSchema.Props.MetaDescription,
            $"Sådan behandler {name} personoplysninger og bruger cookies: hvad vi indsamler, hvorfor, hvor længe og hvor data ligger.");
        contentService.Save(page);
        contentService.Publish(page, ["*"]);
    }

    private static Field[] Section(string label, string heading, string text) =>
    [
        new Field("period", label),
        new Field("heading", heading),
        new Field("text", text),
    ];

    private string Rows(string elementAlias, params Field[][] rows)
    {
        var list = new BlockJson();
        foreach (var row in rows)
        {
            list.Add(Key(elementAlias), elementAlias, row);
        }

        return list.ToJson(json);
    }

    /// <summary>A dropdown stores a JSON array even when it is single-select.</summary>
    private string Choice(string value) => json.Serialize(new[] { value });

    private BlockSettings Settings(string? label = null, string? anchorId = null)
        => new(Key(SiteSchema.BlockSettingsAlias), label, AnchorId: anchorId);

    private Guid Key(string alias)
        => contentTypeService.Get(alias)?.Key
           ?? throw new InvalidOperationException($"Element type '{alias}' is missing.");
}
