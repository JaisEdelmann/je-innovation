using System.Net;
using JeInnovation.Web.Site.Settings;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Serialization;
using Umbraco.Cms.Core.Services;

namespace JeInnovation.Web.Site.Seeding;

/// <summary>
///     Writes the "Cookie- og privatlivspolitik" page into the Footer-links folder - once, when the
///     folder itself is created, so a page the editor later edits or deletes is never written again.
///     <para>
///         The company's name, address, CVR and contact details are copied from the published Forside
///         node at that moment. The list of cookies is not text at all: it is the Cookieoversigt
///         block, which reads <see cref="Analytics.CookieCatalog" /> - the same list the cookie
///         popup shows - so it stays true when the site's cookies change.
///     </para>
/// </summary>
public class PolicyPage(IContentService contentService, IContentTypeService contentTypeService, IJsonSerializer json)
{
    public const string Name = "Cookie- og privatlivspolitik";

    public void Create(IContent home, IContent folder)
    {
        string? Root(string alias) => home.GetValue<string>(alias, published: true) is { Length: > 0 } v ? v.Trim() : null;

        var name = Root(SettingsAliases.LegalName) ?? Root(SettingsAliases.SiteName) ?? "JE Innovation";
        var email = Root(SettingsAliases.Email);
        var phone = Root(SettingsAliases.Phone);
        var contact = email is not null ? $"<a href=\"mailto:{E(email)}\">{E(email)}</a>" : "telefon";

        var controller = new List<string> { $"<strong>{E(name)}</strong>" };
        if (Root(SettingsAliases.Address) is { } address)
        {
            controller.Add(E(address));
        }

        if (Root(SettingsAliases.PostalCode) is { } postalCode || Root(SettingsAliases.City) is not null)
        {
            controller.Add(E($"{Root(SettingsAliases.PostalCode)} {Root(SettingsAliases.City)}".Trim()));
        }

        if (Root(SettingsAliases.Cvr) is { } cvr)
        {
            controller.Add("CVR " + E(cvr));
        }

        if (phone is not null)
        {
            controller.Add("Telefon " + E(phone));
        }

        if (email is not null)
        {
            controller.Add($"E-mail <a href=\"mailto:{E(email)}\">{E(email)}</a>");
        }

        var blocks = new BlockJson();

        // One block for the whole privacy text, so it reads as one document and the editor edits it in
        // one field; the cookies follow in a block of their own.
        Text(blocks, Name, "h1",
            "<p class=\"lead\">Her kan du læse, hvilke oplysninger vi behandler om dig, hvorfor vi gør det, og hvilke cookies hjemmesiden bruger.</p>"
            + "<h2>Dataansvarlig</h2>"
            + $"<p>{string.Join("<br>", controller)}</p>"
            + "<h2>Når du besøger hjemmesiden</h2>"
            + "<p>Hjemmesiden har ingen kontaktformular, intet login og ingen nyhedsbrev-tilmelding. For at kunne vise siden skal serveren kende din IP-adresse, mens du besøger den, og serveren kan gemme den i en teknisk log i en kort periode af hensyn til drift og sikkerhed. Grundlaget er vores interesse i at kunne vise siden og holde den sikker (databeskyttelsesforordningens artikel 6, stk. 1, litra f). Hjemmesiden ligger på servere hos Hetzner Online GmbH i Tyskland.</p>"
            + "<p>Billeder, skrifttyper og video hentes fra vores egen server – der hentes intet fra Google Maps, YouTube eller lignende.</p>"
            + "<h2>Når du kontakter os</h2>"
            + "<p>Ringer eller skriver du til os – også via Instagram eller Facebook – bruger vi oplysningerne til at svare dig. Grundlaget er vores interesse i at kunne svare på din henvendelse (artikel 6, stk. 1, litra f).</p>"
            + "<p>Skriver du til os på Instagram eller Facebook, er Meta selv ansvarlig for sin behandling af oplysningerne – se Metas privatlivspolitik. For statistikken på vores Facebook- og Instagram-side er vi ansvarlige sammen med Meta.</p>"
            + "<h2>Hvor længe vi gemmer oplysningerne</h2>"
            + "<p>Vi gemmer kun oplysninger, så længe vi har brug for dem til det formål, de blev givet til, eller så længe loven kræver det. Derefter sletter vi dem.</p>"
            + "<h2>Hvem får oplysningerne</h2>"
            + "<p>Vi sælger aldrig dine oplysninger. De behandles kun af os og af de leverandører, vi bruger til driften: Hetzner (hjemmesiden) og – hvis du siger ja til statistik – Google. Derudover giver vi kun oplysninger videre, når loven kræver det.</p>"
            + "<p>Vi bruger ikke dine oplysninger til automatiske afgørelser eller profilering.</p>"
            + "<h2>Dine rettigheder</h2>"
            + "<p>Du har ret til at få indsigt i de oplysninger, vi har om dig, og til at få forkerte oplysninger rettet. Du kan også bede om at få oplysninger slettet, få behandlingen begrænset, gøre indsigelse og i nogle tilfælde få dine oplysninger udleveret i et almindeligt format (dataportabilitet). Har du sagt ja til statistik, kan du altid trække samtykket tilbage under Cookieindstillinger nederst på siden.</p>"
            + $"<p>Kontakt os på {contact}, hvis du vil bruge dine rettigheder eller har spørgsmål.</p>"
            + "<p>Er du utilfreds med, hvordan vi behandler dine oplysninger, kan du klage til Datatilsynet, Carl Jacobsens Vej 35, 2500 Valby, <a href=\"https://www.datatilsynet.dk\" target=\"_blank\" rel=\"noopener\">datatilsynet.dk</a>.</p>"
            + $"<p>Senest opdateret {DateTime.Now.ToString("MMMM yyyy", new System.Globalization.CultureInfo("da-DK"))}.</p>");

        blocks.Add(
            Key("cookieListBlock"),
            "cookieListBlock",
            [new Field("heading", "Cookies på hjemmesiden")],
            Settings());

        var page = contentService.Create(Name, folder.Key, SiteSchema.DocTypes.Page);
        page.Key = SiteSeedKeys.PolicyPage;
        page.SetValue(SiteSchema.Props.Blocks, blocks.ToJson(json));
        contentService.Save(page);
        contentService.Publish(page, ["*"]);
    }

    private void Text(BlockJson blocks, string heading, string level, string html)
        => blocks.Add(
            Key("textImagesBlock"),
            "textImagesBlock",
            [
                new Field("heading", heading),
                new Field("headingLevel", json.Serialize(new[] { level })),
                new Field("text", html),
            ],
            Settings());

    private BlockSettings Settings() => new(Key(SiteSchema.BlockSettingsAlias), HideRule: true);

    private Guid Key(string alias)
        => contentTypeService.Get(alias)?.Key
           ?? throw new InvalidOperationException($"Element type '{alias}' is missing.");

    private static string E(string value) => WebUtility.HtmlEncode(value);
}
