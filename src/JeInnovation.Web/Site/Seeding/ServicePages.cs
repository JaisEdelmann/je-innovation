using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Serialization;
using Umbraco.Cms.Core.Services;

namespace JeInnovation.Web.Site.Seeding;

/// <summary>
///     Writes one page per service under "Ydelser" - ONCE, and on a site that already has content.
///     <para>
///         The live site's content lives in its database, not in git, so new pages cannot arrive by
///         redeploying the content author (which only runs on an empty site). This step writes the six
///         pages the first time it finds the Ydelser page, points the Ydelser cards (and with them the
///         mega-menu, which reads the same cards) at them, and then records that it has run. A page the
///         editor later edits, moves or deletes is never written again.
///     </para>
///     <para>
///         The copy is the approved design's (<c>je-innovation/_kilde/ydelser_sider.py</c>), word for
///         word. Every page is: page top, "Kort fortalt" with what is included, the process in four
///         steps, a reference, four questions and answers (which also become FAQPage JSON-LD), links
///         to the other services, and the contact panel.
///     </para>
/// </summary>
public class ServicePages(
    IContentService contentService,
    IContentTypeService contentTypeService,
    IMediaService mediaService,
    IKeyValueService keyValueService,
    IJsonSerializer json,
    ILogger logger)
{
    /// <summary>Set once the pages have been written; the step never runs again after that.</summary>
    public const string DoneKey = "JeInnovation.Seed.ServicePages.v1";

    /// <summary>Set once the "Andre ydelser" grid has been taken off the pages already written.</summary>
    public const string NoOtherServicesKey = "JeInnovation.Seed.ServicePages.NoOtherServices";

    /// <summary>Set once the pages written before the review (2026-12-07) have been rewritten from <see cref="All" />.</summary>
    public const string ReviewedKey = "JeInnovation.Seed.ServicePages.Reviewed";

    public sealed record CaseRef(string Anchor, string Media, string Name, string Industry, string Delivery, string Text);

    /// <summary>The head of the four steps: its heading and the line beside it.</summary>
    public sealed record Process(string Heading, string Text);

    /// <summary>
    ///     A section in place of a reference: "fakta" is text with a list of facts beside it,
    ///     "kort" is a head with one card per item.
    /// </summary>
    public sealed record Section(string Kind, string Label, string Heading, string[] Text, (string Title, string Text)[] Items);

    public sealed record Service(
        Guid Key,
        string Name,
        string Heading,
        string Highlight,
        string Lead,
        string[] Intro,
        (string Title, string Text)[] Includes,
        (string Title, string Text)[] Steps,
        CaseRef? Case,
        (string Question, string Answer)[] Faq,
        Process Process,
        string Related,
        Section? Extra)
    {
        /// <summary>The page's address under /ydelser/, as Umbraco makes it from the name.</summary>
        public string Url => "/ydelser/" + Slug(Name) + "/";

        /// <summary>The name as it reads inside a sentence: "om webdesign", but "om SEO og GEO".</summary>
        public string InSentence => Name.StartsWith("SEO", StringComparison.Ordinal)
            ? Name
            : char.ToLowerInvariant(Name[0]) + Name[1..];
    }

    public static readonly IReadOnlyList<Service> All =
    [
        new(
            new Guid("b7e14a90-0000-4000-8000-000000000010"),
            "Webdesign",
            "Webdesign, der bygger på jeres brand.",
            "jeres brand.",
            "Vi designer alle sider på desktop og mobil ud fra jeres visuelle identitet. I ser og godkender designet som en klikbar prototype, før der bliver skrevet en linje kode.",
            [
                "Et godt design starter med jeres forretning: hvem I henvender jer til, hvad de skal kunne finde, og hvad de skal gøre, når de lander på sitet. Derfor begynder vi med sidestrukturen og indholdet, før vi taler farver og typografi.",
                "Derefter designer vi alle sider på desktop og mobil med udgangspunkt i jeres logo, farver og billeder. Har I ikke en færdig visuel profil, bygger vi videre på det, I har, så udtrykket hænger sammen på tværs af web, tryksager og sociale medier.",
            ],
            [
                ("Sidestruktur og indhold", "Et overblik over sider, menu og indhold, så alle ved, hvad der skal bygges."),
                ("Design af alle sider", "Hver side designet på desktop og mobil — ikke kun forsiden."),
                ("Klikbar prototype", "I klikker rundt i designet, som var det det færdige site, og giver jeres kommentarer."),
                ("Designsystem", "Farver, typografi og komponenter samlet ét sted, så nye sider ligner resten."),
            ],
            [
                ("Afklaring", "Vi gennemgår jeres brand, målgruppe og nuværende website og aftaler sidestrukturen."),
                ("Første udkast", "Forsiden og en typisk underside designes, så retningen kan godkendes tidligt."),
                ("Alle sider", "Resten af siderne designes på desktop og mobil og samles i en klikbar prototype."),
                ("Godkendelse", "Vi justerer, indtil I godkender. Først derefter går vi i gang med udviklingen."),
            ],
            new CaseRef("je", "je-performance", "JE Performance", "Motorsport og e-handel", "Nyt design · Webshop · Designsystem · Hosting og drift", "JE Performance fik et nyt design bygget på en ny visuel profil, med videohero, mega-menuer og et eget designsystem."),
            [
                ("Hvad hvis vi ikke har en visuel identitet?", "Så tager vi udgangspunkt i jeres logo og de farver og billeder, I bruger i dag, og samler dem i et designsystem. Det giver et ensartet udtryk, som også kan bruges uden for websitet."),
                ("Kan vi se designet, før det bliver udviklet?", "Ja. Alle sider bliver designet som en klikbar prototype på desktop og mobil, og udviklingen starter først, når I har godkendt den."),
                ("Bliver websitet tilpasset mobil?", "Ja. Hver side designes både til desktop og mobil, så mobilversionen ikke er en eftertanke."),
                ("Kan vi selv tilføje nye sider senere?", "Ja. Designet bygges som genbrugelige blokke i Umbraco, så nye sider kan sættes sammen i backoffice og stadig ligne resten af sitet."),
            ],
            new Process("Sådan foregår det", "Hver fase afsluttes med jeres godkendelse, så I altid ved, hvor projektet står."),
            "Udvikling i Umbraco",
            null),
        new(
            new Guid("b7e14a90-0000-4000-8000-000000000011"),
            "Udvikling i Umbraco",
            "Udvikling i Umbraco CMS.",
            "Umbraco CMS.",
            "Vi bygger jeres website i Umbraco med genbrugelige indholdsblokke, så jeres medarbejdere selv kan rette tekster, billeder og sider.",
            [
                "Umbraco er et dansk-udviklet open source-CMS på Microsoft .NET. Der er ingen licens at betale, og platformen bruges af virksomheder og organisationer verden over.",
                "Vi bygger designet som blokke — fx sidetop, tekst med billede, anmeldelser og kontaktpanel — som jeres redaktører sætter sammen til sider i backoffice. Kontaktoplysninger og lignende indtastes ét sted og vises overalt, hvor de bruges.",
            ],
            [
                ("Indholdsblokke", "Blokke tilpasset jeres design, som kan sættes sammen til nye sider."),
                ("Forhåndsvisning", "Se ændringerne på desktop og mobil, før de bliver udgivet."),
                ("Roller og rettigheder", "Bestem, hvem der må redigere, og hvem der må udgive."),
                ("Oplæring", "Vi gennemgår backoffice med jeres redaktører, før websitet går i luften."),
            ],
            [
                ("Blokke og sidetyper", "Det godkendte design oversættes til indholdsblokke og sidetyper i Umbraco."),
                ("Testmiljø", "Websitet bygges på et testmiljø, hvor I kan følge med og afprøve backoffice."),
                ("Indhold", "Indholdet lægges ind — af os, af jer eller i fællesskab."),
                ("Lancering", "Websitet går i luften, og jeres redaktører er klar til at overtage."),
            ],
            new CaseRef("stina", "stina-hair-studio", "Stina Hair Studio", "Frisørsalon", "Design · Udvikling · Booking · Hosting og drift", "Stina Hair Studio retter selv adresse, åbningstider, tekster og billeder i Umbraco."),
            [
                ("Hvad koster en Umbraco-licens?", "Ingenting. Umbraco er open source, så I betaler kun for udvikling og drift."),
                ("Kræver det tekniske evner at redigere sitet?", "Nej. I retter tekster og billeder i felter og sætter sider sammen af færdige blokke, med forhåndsvisning før I udgiver."),
                ("Kan flere medarbejdere redigere?", "Ja. I kan oprette flere redaktører med hver deres rettigheder, så det fx kun er nogle, der kan udgive."),
                ("Kan vi få hjælp, når vi sidder fast?", "Ja. I har en fast kontaktperson, som I kan skrive eller ringe til."),
            ],
            new Process("Sådan foregår det", "Hver fase afsluttes med jeres godkendelse, så I altid ved, hvor projektet står."),
            "Webdesign",
            null),
        new(
            new Guid("b7e14a90-0000-4000-8000-000000000012"),
            "Webshop og integrationer",
            "Webshop, booking og integrationer.",
            "integrationer.",
            "Vi kobler jeres website sammen med de systemer, I allerede bruger — fra webshop og onlinebooking til gavekort og andre eksterne løsninger.",
            [
                "Et website står sjældent alene. Kunderne skal kunne købe, booke tid eller købe et gavekort, og oplysningerne skal ende i de systemer, I allerede arbejder i.",
                "Vi starter med at kortlægge, hvad der skal hænge sammen, og vælger den løsning, der passer til jeres forretning: en webshop med varegrupper og filtre, en kobling til jeres bookingsystem eller en integration til et andet system.",
            ],
            [
                ("Webshop", "Varegrupper, filtre, producenter og søgning, så kunderne hurtigt finder varen."),
                ("Onlinebooking", "Booking direkte fra websitet via jeres bookingsystem."),
                ("Gavekort", "Salg af gavekort, så kunderne kan give jeres ydelser videre."),
                ("Integrationer", "Koblinger til de eksterne systemer, I allerede anvender."),
            ],
            [
                ("Kortlægning", "Vi gennemgår jeres nuværende systemer og aftaler, hvad der skal kobles sammen."),
                ("Løsning", "Vi vælger løsning og beskriver, hvordan data flytter mellem systemerne."),
                ("Udvikling og test", "Integrationen bygges og afprøves på et testmiljø, før den går i drift."),
                ("Drift", "Integrationen vedligeholdes som en del af driftsaftalen."),
            ],
            new CaseRef("je", "je-performance", "JE Performance", "Motorsport og e-handel", "Nyt design · Webshop · Designsystem · Hosting og drift", "JE Performance samler værksted og webshop i én løsning med varegrupper, filtre, producenter og søgning på tværs af produkter og indhold."),
            [
                ("Kan I koble til vores nuværende bookingsystem?", "Det afklarer vi på første møde, hvor vi ser på, hvilke muligheder jeres system giver."),
                ("Kan vi selv oprette og rette produkter?", "Ja. Produkter, priser, varegrupper og billeder vedligeholder I selv."),
                ("Hvad koster en integration?", "Det afhænger af omfanget. Når vi har afklaret, hvad der skal kobles sammen, får I en fast pris."),
                ("Hvad hvis vi skifter system senere?", "Så tilpasser vi integrationen. Det aftaler vi som videreudvikling, når behovet opstår."),
            ],
            new Process("Sådan foregår det", "Hver fase afsluttes med jeres godkendelse, så I altid ved, hvor projektet står."),
            "Udvikling i Umbraco",
            null),
        new(
            new Guid("b7e14a90-0000-4000-8000-000000000013"),
            "Hosting og drift",
            "Hosting og drift i Tyskland.",
            "i Tyskland.",
            "Vi hoster og drifter jeres website på servere i tyske datacentre, med SSL, backup og løbende opdateringer, så I ikke skal tænke på det.",
            [
                "Jeres website kører på servere i Tyskland, inden for EU og under europæisk lovgivning. Sammen med dansk udvikling og et dansk CMS betyder det, at hele kæden ligger på europæisk grund.",
                "Al kode er versionsstyret, og nye versioner rulles ud automatisk. Det gør opdateringer sikre og hurtige, og hver ændring kan spores.",
            ],
            [
                ("Hosting i Tyskland", "Servere i tyske datacentre, inden for EU."),
                ("SSL-certifikat", "Krypteret forbindelse på alle sider, fornyet automatisk."),
                ("Backup", "Backup af indhold, billeder og database."),
                ("Opdateringer", "Sikkerheds- og versionsopdateringer af Umbraco og platformen."),
            ],
            [
                ("Opsætning", "Vi sætter server, domæne og SSL op og flytter jeres website."),
                ("Udrulning", "Nye versioner rulles ud automatisk fra versionsstyringen."),
                ("Opdatering", "Umbraco og platformen holdes opdateret."),
                ("Support", "I har en fast kontaktperson, hvis noget driller."),
            ],
            null,
            [
                ("Hvad koster drift?", "Drift koster 500 kr. pr. måned ekskl. moms og dækker hosting i Tyskland, SSL, backup, opdateringer og support."),
                ("Hvorfor hosting i Tyskland?", "Servere i Tyskland ligger inden for EU og under europæisk lovgivning, hvilket gør det enklere at overholde GDPR."),
                ("Kan I hjælpe med vores domæne?", "Ja. Vi peger domænet på det nye website og sætter SSL op, når websitet går i luften."),
                ("Hvad sker der, hvis noget går galt?", "Vi tager backup og kan gendanne indhold og database. I kontakter jeres faste kontaktperson, som tager sig af det."),
            ],
            new Process("Fra opsætning til drift", "Vi sætter det hele op én gang. Derefter kører driften i baggrunden, og I har én at kontakte, hvis noget driller."),
            "Support og videreudvikling",
            new Section("fakta", "Driften", "Sådan fungerer driften",
                ["Al kode er versionsstyret, og nye versioner rulles automatisk ud til serverne i Tyskland. SSL-certifikatet fornys af sig selv, og vi tager backup af indhold, billeder og database, så vi kan gendanne, hvis noget går galt.", "Driften koster 500 kr. pr. måned ekskl. moms. Nye sider og funktioner aftales og prissættes for sig."],
                [
                    ("Pris", "500 kr. pr. måned ekskl. moms"),
                    ("Servere", "Tyske datacentre, inden for EU"),
                    ("Udrulning", "Automatisk fra versionsstyringen"),
                    ("SSL", "Fornyes automatisk"),
                    ("Backup", "Indhold, billeder og database"),
                    ("Kontakt", "Fast kontaktperson"),
                ])),
        new(
            new Guid("b7e14a90-0000-4000-8000-000000000014"),
            "Support og videreudvikling",
            "Support og videreudvikling.",
            "videreudvikling.",
            "Et website bliver aldrig helt færdigt. I har en fast kontaktperson, der kender jeres løsning, og som bygger videre, når jeres forretning udvikler sig.",
            [
                "Når websitet er i luften, fortsætter samarbejdet. Den samme kontaktperson, som har fulgt projektet, hjælper med spørgsmål, fejl og nye ønsker.",
                "Nye sider, blokke og funktioner bygges på den samme platform og i det samme design, så websitet kan vokse uden at blive rodet.",
            ],
            [
                ("Fast kontaktperson", "Én person, der kender jeres løsning og jeres forretning."),
                ("Fejlrettelser og opdateringer", "Fejl bliver rettet, og løsningen holdes opdateret."),
                ("Nye sider og blokke", "Nye indholdsblokke tilpasset jeres design, når behovet opstår."),
                ("Nye funktioner", "Integrationer og funktioner efter aftale."),
            ],
            [
                ("Henvendelse", "I skriver eller ringer til jeres faste kontaktperson."),
                ("Afklaring", "Vi afklarer opgaven og giver en pris, hvis den ligger uden for driftsaftalen."),
                ("Udvikling", "Ændringen bygges og afprøves på et testmiljø."),
                ("Udrulning", "Ændringen rulles ud, når I har godkendt den."),
            ],
            null,
            [
                ("Hvad er med i driftsaftalen?", "Hosting, SSL, backup, opdateringer og support. Nye sider og funktioner aftales og prissættes for sig."),
                ("Kan vi selv lave ændringer?", "Ja. Tekster, billeder og sider retter I selv i backoffice. Vi hjælper, når det kræver nye blokke eller funktioner."),
                ("Hvordan bestiller vi en ny funktion?", "Skriv eller ring til jeres kontaktperson. Vi afklarer opgaven og giver en pris, før vi går i gang."),
                ("Arbejder vi med den samme person hele vejen?", "Ja. Den samme kontaktperson følger jer fra første møde til drift."),
            ],
            new Process("Sådan foregår en opgave", "Hver ændring afklares med jer og godkendes, før den rulles ud."),
            "Hosting og drift",
            new Section("kort", "Aftalen", "Hvad er med, og hvad aftales for sig",
                ["Driftsaftalen dækker det løbende. Alt nyt får I en pris på, før vi går i gang."],
                [
                    ("Med i driftsaftalen", "Hosting i Tyskland, SSL, backup, opdateringer og support fra jeres faste kontaktperson — 500 kr. pr. måned ekskl. moms."),
                    ("Aftales og prissættes for sig", "Nye sider, blokke, funktioner og integrationer. I får en pris, før vi går i gang, og ændringen rulles først ud, når I har godkendt den."),
                ])),
        new(
            new Guid("b7e14a90-0000-4000-8000-000000000015"),
            "SEO og GEO",
            "Synlighed på Google og i AI-svar.",
            "i AI-svar.",
            "Synlighed er bygget ind fra første skitse: en klar struktur, hurtige sider og strukturerede data, som både søgemaskiner og AI-tjenester kan forstå.",
            [
                "SEO (søgemaskineoptimering) handler om at blive fundet på Google. GEO (Generative Engine Optimization) handler om at blive nævnt, når kunderne spørger ChatGPT, Perplexity eller Googles AI-oversigter.",
                "Begge dele starter i strukturen og ikke i teksten bagefter. Vi bygger hver side med en klar opbygning, rene adresser og strukturerede data, og I kan selv rette titler og beskrivelser i backoffice.",
            ],
            [
                ("Teknisk SEO", "Logisk sidestruktur, rene URL’er, metadata og sitemap."),
                ("Hastighed", "Hurtige sider og optimerede billeder."),
                ("Strukturerede data", "Schema.org-data om virksomhed, ydelser og spørgsmål, og en llms.txt, der beskriver sitet for AI-tjenester."),
                ("Statistik efter samtykke", "Google Analytics, så I kan følge effekten — kun med de besøgendes samtykke."),
            ],
            [
                ("Struktur", "Sidestruktur og adresser planlægges sammen med designet."),
                ("Opbygning", "Metadata, sitemap og strukturerede data bygges ind i løsningen."),
                ("Flytning", "Gamle adresser viderestilles til de nye, så I ikke mister placeringer."),
                ("Opfølgning", "Sitet tilmeldes Google Search Console, og I kan følge effekten i statistikken."),
            ],
            null,
            [
                ("Hvad er forskellen på SEO og GEO?", "SEO handler om placeringer i søgeresultaterne på fx Google. GEO handler om at blive brugt som kilde, når AI-tjenester som ChatGPT og Perplexity svarer på spørgsmål. Begge dele kræver en klar struktur og tydeligt indhold."),
                ("Kan I garantere en topplacering på Google?", "Nej, og det bør ingen love. Vi sørger for, at det tekniske grundlag er i orden, og at jeres indhold er let at forstå for både søgemaskiner og AI."),
                ("Mister vi vores placeringer, når vi skifter website?", "Ikke hvis flytningen planlægges. Vi viderestiller de gamle adresser til de nye sider, så de placeringer, I har i dag, følger med."),
                ("Kan vi selv rette titler og beskrivelser?", "Ja. Hver side har felter til titel og beskrivelse i backoffice. Udfylder I dem ikke, bruges sidens egen overskrift og tekst."),
            ],
            new Process("Sådan arbejder vi med synlighed", "Synligheden bygges ind i løsningen fra start og følges op, når sitet er i luften."),
            "Webdesign",
            null),
    ];

    /// <summary>Umbraco's URL segment for these names: lower case, spaces to dashes.</summary>
    internal static string Slug(string name) => name.ToLowerInvariant().Replace(' ', '-');

    public void Ensure(IContent home)
    {
        if (keyValueService.GetValue(DoneKey) is not null)
        {
            return;
        }

        var services = contentService.GetPagedChildren(home.Id, 0, 100, out _)
            .FirstOrDefault(c => c.ContentType.Alias == SiteSchema.DocTypes.Page
                                 && string.Equals(c.Name, "Ydelser", StringComparison.Ordinal));

        if (services is null)
        {
            // Nothing to hang them on yet; try again on the next start.
            return;
        }

        var media = MediaKeys();
        var written = 0;
        foreach (var service in All)
        {
            if (contentService.GetById(service.Key) is not null)
            {
                continue;
            }

            var page = contentService.Create(service.Name, services.Key, SiteSchema.DocTypes.Page);
            page.Key = service.Key;
            page.SetValue(SiteSchema.Props.Blocks, Blocks(service, media).ToJson(json));
            page.SetValue(SiteSchema.Props.MetaDescription, service.Lead);
            contentService.Save(page);
            var result = contentService.Publish(page, ["*"]);
            if (result.Success is false)
            {
                logger.LogWarning("Could not publish the service page '{Name}': {Status}.", service.Name, result.Result);
            }

            written++;
        }

        var linked = LinkServiceCards(services);
        if (linked)
        {
            contentService.Save(services);
            contentService.Publish(services, ["*"]);
        }

        keyValueService.SetValue(DoneKey, DateTime.UtcNow.ToString("O"));
        logger.LogInformation(
            "Wrote {Count} service pages under Ydelser; the Ydelser cards were {Linked}.",
            written,
            linked ? "linked to them" : "left as they were (no matching card without a link)");
    }

    /// <summary>
    ///     The first version of the pages ended with an "Andre ydelser" card grid. It was dropped;
    ///     this takes it off the pages that were already written, once.
    /// </summary>
    public void RemoveOtherServices()
    {
        if (keyValueService.GetValue(NoOtherServicesKey) is not null)
        {
            return;
        }

        var removed = 0;
        foreach (var service in All)
        {
            if (contentService.GetById(service.Key) is not { } page
                || page.GetValue<string>(SiteSchema.Props.Blocks) is not { Length: > 0 } raw
                || RemoveGridHeaded(raw, "Andre ydelser") is not { } changed)
            {
                continue;
            }

            page.SetValue(SiteSchema.Props.Blocks, changed);
            contentService.Save(page);
            if (page.Published)
            {
                contentService.Publish(page, ["*"]);
            }

            removed++;
        }

        keyValueService.SetValue(NoOtherServicesKey, DateTime.UtcNow.ToString("O"));
        logger.LogInformation("Took the 'Andre ydelser' grid off {Count} service pages.", removed);
    }

    /// <summary>
    ///     After the review on 2026-12-07 the pages changed shape: no reference on Hosting and Support
    ///     (a section on how it works instead), a process head of their own, and a link to a related
    ///     service. This writes the pages already on the site again from <see cref="All" />, once -
    ///     but leaves a page alone that has been saved since the last step touched it, since that
    ///     means someone has edited it in the backoffice.
    /// </summary>
    public void RewriteReviewedPages()
    {
        if (keyValueService.GetValue(ReviewedKey) is not null)
        {
            return;
        }

        var lastSeed = DateTime.TryParse(
            keyValueService.GetValue(NoOtherServicesKey) ?? keyValueService.GetValue(DoneKey),
            System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal,
            out var at)
            ? at
            : DateTime.MinValue;

        var media = MediaKeys();
        var written = new List<string>();
        var kept = new List<string>();
        foreach (var service in All)
        {
            if (contentService.GetById(service.Key) is not { } page)
            {
                continue;
            }

            if (page.UpdateDate.ToUniversalTime() > lastSeed.AddMinutes(5))
            {
                kept.Add(service.Name);
                continue;
            }

            page.SetValue(SiteSchema.Props.Blocks, Blocks(service, media).ToJson(json));
            contentService.Save(page);
            if (page.Published)
            {
                contentService.Publish(page, ["*"]);
            }

            written.Add(service.Name);
        }

        keyValueService.SetValue(ReviewedKey, DateTime.UtcNow.ToString("O"));
        logger.LogInformation(
            "Rewrote the service pages {Written}; left {Kept} as edited in the backoffice.",
            string.Join(", ", written),
            kept.Count == 0 ? "none" : string.Join(", ", kept));
    }

    /// <summary>
    ///     Removes every Kortgitter whose heading is <paramref name="heading" /> from a stored block list,
    ///     with its settings, layout entry and exposure. Null when there was none.
    /// </summary>
    internal string? RemoveGridHeaded(string raw, string heading)
    {
        if (JsonNode.Parse(raw) is not JsonObject root || root["contentData"] is not JsonArray content)
        {
            return null;
        }

        var gridKey = Key("cardGridBlock").ToString();
        var doomed = content.OfType<JsonObject>()
            .Where(b => string.Equals((string?)b["contentTypeKey"], gridKey, StringComparison.OrdinalIgnoreCase)
                        && b["values"] is JsonArray values
                        && values.OfType<JsonObject>().Any(x => (string?)x["alias"] == "heading"
                                                                && x["value"]?.ToString() == heading))
            .ToList();
        if (doomed.Count == 0)
        {
            return null;
        }

        var keys = doomed.Select(b => ((string?)b["key"])?.ToLowerInvariant()).ToHashSet();
        var settingsKeys = new HashSet<string?>();
        foreach (var b in doomed)
        {
            content.Remove(b);
        }

        if (root["layout"] is JsonObject layout)
        {
            foreach (var list in layout.Select(kv => kv.Value).OfType<JsonArray>())
            {
                foreach (var item in list.OfType<JsonObject>().Where(i => keys.Contains(((string?)i["contentKey"])?.ToLowerInvariant())).ToList())
                {
                    settingsKeys.Add(((string?)item["settingsKey"])?.ToLowerInvariant());
                    list.Remove(item);
                }
            }
        }

        if (root["settingsData"] is JsonArray settings)
        {
            foreach (var s in settings.OfType<JsonObject>().Where(s => settingsKeys.Contains(((string?)s["key"])?.ToLowerInvariant())).ToList())
            {
                settings.Remove(s);
            }
        }

        if (root["expose"] is JsonArray expose)
        {
            foreach (var e in expose.OfType<JsonObject>().Where(e => keys.Contains(((string?)e["contentKey"])?.ToLowerInvariant())).ToList())
            {
                expose.Remove(e);
            }
        }

        return root.ToJsonString();
    }

    // =====================================================================================
    //  The page
    // =====================================================================================

    private BlockJson Blocks(Service s, IReadOnlyDictionary<string, Guid> media)
    {
        var blocks = new BlockJson();
        var related = All.Single(o => o.Name == s.Related);

        Block(blocks, "heroBlock", null,
        [
            new Field("kicker", s.Name),
            new Field("heading", s.Heading),
            new Field("headingHighlight", s.Highlight),
            new Field("text", s.Lead),
            new Field("height", Choice("halv")),
        ]);

        Block(blocks, "showcaseBlock", "Kort fortalt",
        [
            new Field("heading", $"{s.Name} hos JE Innovation"),
            new Field("headingLevel", Choice("h2")),
            new Field("text", string.Concat(s.Intro.Select(p => $"<p>{p}</p>"))),
            new Field("facts", Rows(SiteSchema.Rows.Fact,
                s.Includes.Select(i => new[] { new Field("label", i.Title), new Field("value", i.Text) }).ToArray())),
            new Field("button", Link($"Læs om {related.InSentence}", related.Url)),
            new Field("buttonText", $"Læs om {related.InSentence}"),
        ]);

        Block(blocks, "cardGridBlock", "Forløb",
        [
            new Field("heading", s.Process.Heading),
            new Field("text", s.Process.Text),
            new Field("link", Link("Se hele arbejdsmetoden", "/arbejdsmetode/")),
            new Field("linkText", "Se hele arbejdsmetoden"),
            new Field("layout", Choice("gitter")),
            new Field("cards", Rows(SiteSchema.Rows.Card,
                s.Steps.Select((step, i) => new[]
                {
                    new Field("kicker", (i + 1).ToString("00", System.Globalization.CultureInfo.InvariantCulture)),
                    new Field("title", step.Title),
                    new Field("text", step.Text),
                }).ToArray())),
        ]);

        if (s.Case is { } c)
        {
            Block(blocks, "showcaseBlock", "Eksempel",
            [
                new Field("image", media.TryGetValue(c.Media, out var mediaKey)
                    ? json.Serialize(new[] { new { key = Guid.NewGuid(), mediaKey } })
                    : null),
                new Field("imageAlt", $"Forsiden af {c.Name}"),
                new Field("heading", c.Name),
                new Field("headingLevel", Choice("h2")),
                new Field("text", $"<p>{c.Text}</p>"),
                new Field("facts", Rows(SiteSchema.Rows.Fact,
                    [new Field("label", "Branche"), new Field("value", c.Industry)],
                    [new Field("label", "Leverance"), new Field("value", c.Delivery)])),
                new Field("button", Link("Se referencen", $"/referencer/#{c.Anchor}")),
                new Field("buttonText", "Se referencen"),
            ]);
        }

        if (s.Extra is { Kind: "fakta" } facts)
        {
            Block(blocks, "showcaseBlock", facts.Label,
            [
                new Field("heading", facts.Heading),
                new Field("headingLevel", Choice("h2")),
                new Field("text", string.Concat(facts.Text.Select(p => $"<p>{p}</p>"))),
                new Field("facts", Rows(SiteSchema.Rows.Fact,
                    facts.Items.Select(i => new[] { new Field("label", i.Title), new Field("value", i.Text) }).ToArray())),
            ]);
        }
        else if (s.Extra is { Kind: "kort" } cards)
        {
            Block(blocks, "cardGridBlock", cards.Label,
            [
                new Field("heading", cards.Heading),
                new Field("text", string.Join(" ", cards.Text)),
                new Field("layout", Choice("gitter")),
                new Field("cards", Rows(SiteSchema.Rows.Card,
                    cards.Items.Select(i => new[] { new Field("title", i.Title), new Field("text", i.Text) }).ToArray())),
            ]);
        }

        Block(blocks, "faqBlock", "Spørgsmål og svar",
        [
            new Field("heading", $"Ofte stillede spørgsmål om {s.InSentence}"),
            new Field("items", Rows(SiteSchema.Rows.Faq,
                s.Faq.Select(f => new[] { new Field("question", f.Question), new Field("answer", $"<p>{f.Answer}</p>") }).ToArray())),
        ], background: "accent");

        Block(blocks, "ctaBlock", "Kontakt",
        [
            new Field("heading", "Lad os tale om jeres næste website."),
            new Field("text", "Vi vender tilbage inden for én arbejdsdag med et forslag til forløb og pris."),
            new Field("button", Link("Book et møde", "/kontakt/")),
            new Field("buttonText", "Book et møde"),
            new Field("style", Choice("kort")),
            new Field("sideLinks", json.Serialize(new[] { "E-mail" })),
        ]);

        return blocks;
    }

    // =====================================================================================
    //  The Ydelser cards
    // =====================================================================================

    /// <summary>
    ///     Gives each card in the Ydelser page's first Kortgitter that has no link of its own a link to
    ///     its service page, matched by title. The mega-menu reads the same cards, so it follows.
    ///     Returns whether anything changed.
    /// </summary>
    internal bool LinkServiceCards(IContent services)
    {
        if (services.GetValue<string>(SiteSchema.Props.Blocks) is not { Length: > 0 } raw
            || JsonNode.Parse(raw) is not JsonObject root
            || root["contentData"] is not JsonArray content)
        {
            return false;
        }

        // Stored blocks carry their element type's key, not its alias.
        var gridKey = Key("cardGridBlock").ToString();
        var grid = content.OfType<JsonObject>()
            .FirstOrDefault(b => string.Equals((string?)b["contentTypeKey"], gridKey, StringComparison.OrdinalIgnoreCase));
        if (grid?["values"] is not JsonArray gridValues
            || gridValues.OfType<JsonObject>().FirstOrDefault(v => (string?)v["alias"] == "cards") is not { } cardsProp)
        {
            return false;
        }

        // A nested block list is stored as a JSON string by the seeder, as an object once the
        // backoffice has saved it. Both are read; it is written back the way it was found.
        var wasString = cardsProp["value"] is JsonValue v && v.TryGetValue<string>(out _);
        var cards = wasString ? JsonNode.Parse((string)cardsProp["value"]!) : cardsProp["value"];
        if (cards?["contentData"] is not JsonArray cardItems)
        {
            return false;
        }

        var changed = false;
        foreach (var card in cardItems.OfType<JsonObject>())
        {
            if (card["values"] is not JsonArray values)
            {
                continue;
            }

            var title = values.OfType<JsonObject>().FirstOrDefault(x => (string?)x["alias"] == "title")?["value"]?.ToString();
            var service = All.FirstOrDefault(s => string.Equals(s.Name, title, StringComparison.Ordinal));
            if (service is null || values.OfType<JsonObject>().Any(x => (string?)x["alias"] == "link" && x["value"] is not null))
            {
                continue;
            }

            values.Add(new JsonObject
            {
                ["alias"] = "link",
                ["value"] = Link($"Læs om {service.InSentence}", service.Url),
            });
            changed = true;
        }

        if (changed is false)
        {
            return false;
        }

        cardsProp["value"] = wasString ? cards.ToJsonString() : cards.DeepClone();
        services.SetValue(SiteSchema.Props.Blocks, root.ToJsonString());
        return true;
    }

    // =====================================================================================
    //  Small builders (the same shapes ContentAuthor writes)
    // =====================================================================================

    private void Block(BlockJson blocks, string alias, string? label, Field[] fields, string? background = null)
        => blocks.Add(Key(alias), alias, fields, new BlockSettings(Key(SiteSchema.BlockSettingsAlias), label, Background: background is null ? null : Choice(background)));

    private string Rows(string alias, params Field[][] rows)
    {
        var list = new BlockJson();
        foreach (var row in rows)
        {
            list.Add(Key(alias), alias, row);
        }

        return list.ToJson(json);
    }

    private string Choice(string value) => json.Serialize(new[] { value });

    private string Link(string name, string url) => json.Serialize(new[] { new { name, url, target = (string?)null } });

    private Guid Key(string alias)
        => contentTypeService.Get(alias)?.Key
           ?? throw new InvalidOperationException($"Element type '{alias}' is missing.");

    private Dictionary<string, Guid> MediaKeys()
    {
        var keys = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        var folder = mediaService.GetRootMedia().FirstOrDefault(m => m.Name == "JE Innovation");
        if (folder is null)
        {
            return keys;
        }

        foreach (var m in mediaService.GetPagedChildren(folder.Id, 0, 500, out _))
        {
            if (m.Name is not null)
            {
                keys[m.Name] = m.Key;
            }
        }

        return keys;
    }
}
