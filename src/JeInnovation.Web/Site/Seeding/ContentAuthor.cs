using JeInnovation.Web.Site.Settings;
using JeInnovation.Web.Site.Theme;
using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Serialization;
using Umbraco.Cms.Core.Services;

namespace JeInnovation.Web.Site.Seeding;

/// <summary>
///     A ONE-OFF that writes the site's pages and settings from code, so a uSync snapshot can be
///     exported from a real install. It runs only when <c>Site:AuthorMockupContent</c> is true, and
///     only when the site has no content at all.
///     <para>
///         This is not how content reaches a fresh install - a committed uSync snapshot is. This type
///         exists so the content can be authored once without a human clicking through several
///         hundred backoffice fields. The copy is the approved JE Innovation design's
///         (<c>je-innovation/_kilde/build.py</c>), word for word.
///     </para>
///     <para>
///         The company's contact data is NOT known yet: phone, e-mail, address and CVR are written as
///         the design's placeholders ([TELEFON], [E-MAIL], [ADRESSE], [CVR-NR]) and must be replaced on
///         the Forside node before launch. The three reviews are drafts - company and industry only,
///         to be replaced by the customers' own words.
///     </para>
///     <para>
///         The privacy and cookie policy is not written here: the seeder's skeleton step writes it into
///         the Footer-links folder (<see cref="PolicyPage" />), right after this has run.
///     </para>
/// </summary>
public class ContentAuthor
{
    private readonly IContentService _contentService;
    private readonly IContentTypeService _contentTypeService;
    private readonly IMediaService _mediaService;
    private readonly IJsonSerializer _json;
    private readonly ILogger _logger;
    private readonly Dictionary<string, Guid> _elementKeys = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Guid> _mediaKeys = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The media library folder the author looks up images in, by name.</summary>
    private const string MediaFolderName = "JE Innovation";

    public ContentAuthor(
        IContentService contentService,
        IContentTypeService contentTypeService,
        IMediaService mediaService,
        IJsonSerializer json,
        ILogger logger)
    {
        _contentService = contentService;
        _contentTypeService = contentTypeService;
        _mediaService = mediaService;
        _json = json;
        _logger = logger;
    }

    public void Author()
    {
        if (_contentService.GetRootContent().Any())
        {
            _logger.LogInformation("Content already exists; the content author did nothing.");
            return;
        }

        LoadKeys();

        var home = Create("Forside", null, SiteSchema.DocTypes.Home);
        Settings(home);
        home.SetValue(SiteSchema.Props.Blocks, ToJson(FrontPage()));
        home.SetValue(SiteSchema.Props.MetaTitle, "JE Innovation – Professionelle websites på Umbraco CMS");
        home.SetValue(SiteSchema.Props.MetaDescription,
            "JE Innovation designer, udvikler og drifter skræddersyede websites på Umbraco CMS – løsninger, der afspejler jeres brand, og som I selv kan vedligeholde.");
        home.SetValue(SiteSchema.Props.KeyFacts,
            "Umbraco CMS: dansk open source-CMS på Microsoft .NET.\n"
            + "Hosting i Tyskland: europæisk forsyningskæde.\n"
            + "GDPR: cookie-samtykke og privatlivspolitik.\n"
            + "Fast kontaktperson: fra første møde til drift.\n"
            + "Websites fra 10.000 kr. ekskl. moms; drift 500 kr. pr. måned ekskl. moms.");
        Publish(home);

        Page(home, "Referencer", ReferencesPage(),
            "Et udvalg af de virksomheder, vi har designet, udviklet og drifter websites for – hver med sit eget udtryk og et CMS, de selv kan styre.");

        var services = Page(home, "Ydelser", ServicesPage(),
            "Én leverandør – fra design til drift: webdesign, udvikling i Umbraco, webshop og integrationer, hosting i Tyskland, support samt SEO og GEO. Fra 10.000 kr. ekskl. moms.");

        Page(home, "Arbejdsmetode", MethodPage(),
            "En gennemskuelig proces i fem faser: afklaring, design, udvikling, lancering og drift. I godkender hver fase, før vi går videre.");

        var technology = Page(home, "Teknologi", TechnologyPage(),
            "Vi bygger på Umbraco – et dansk-udviklet open source-CMS på Microsoft .NET – og hoster i datacentre i Tyskland under GDPR.");

        Page(home, "Kontakt", ContactPage(),
            "Fortæl kort om jeres virksomhed og behov, så vender vi tilbage inden for én arbejdsdag med et forslag til forløb og pris.");

        // The services' cards drop down from "Ydelser" in the menu, with Teknologi as the dark card.
        services.SetValue(SiteSchema.Props.ShowMegaMenu, "1");
        services.SetValue(SiteSchema.Props.MenuFeature, DocumentUdi(technology));
        services.SetValue(SiteSchema.Props.MenuFeatureText, "Læs om platformen");
        Publish(services);

        var notFound = Create("Siden findes ikke", home, SiteSchema.DocTypes.NotFoundPage);
        notFound.Key = SiteSeedKeys.NotFoundNode;
        notFound.SetValue(SiteSchema.Props.Blocks, ToJson(NotFoundPage()));
        notFound.SetValue(SiteSchema.Props.HideFromSearch, "1");
        Publish(notFound);

        _logger.LogInformation(
            "Authored JE Innovation's content ({Pages} pages under Forside, {Media} media items). Export uSync now, then turn the flag off.",
            6,
            _mediaKeys.Count);
    }

    // =====================================================================================
    //  The root's settings - entered once, read everywhere
    // =====================================================================================

    private void Settings(IContent home)
    {
        // JE Innovation's own contact data.
        home.SetValue(SettingsAliases.Phone, "+45 78791675");
        home.SetValue(SettingsAliases.Email, "info@jeinnovation.com");
        home.SetValue(SettingsAliases.Address, "Rislevvej 47");
        home.SetValue(SettingsAliases.PostalCode, "4700");
        home.SetValue(SettingsAliases.City, "Næstved");
        home.SetValue(SettingsAliases.Cvr, "30852990");

        home.SetValue(SettingsAliases.SiteName, "JE Innovation");
        home.SetValue(SettingsAliases.SiteDescription,
            "Professionelle websites på Umbraco CMS — design, udvikling, hosting og drift.");
        home.SetValue(SettingsAliases.TitleTemplate, "{0} – JE Innovation");
        home.SetValue(SettingsAliases.HeaderButton, InternalLink("Book et møde", "/kontakt/"));

        home.SetValue(SettingsAliases.ColorBackground, ColorPalette.Forest.Background);
        home.SetValue(SettingsAliases.ColorText, ColorPalette.Forest.Text);
        home.SetValue(SettingsAliases.ColorAccent, ColorPalette.Forest.Accent);
        home.SetValue(SettingsAliases.ColorSurface, ColorPalette.Forest.Surface);
        home.SetValue(SettingsAliases.ColorLink, ColorPalette.Forest.Link);
    }

    // =====================================================================================
    //  Forside
    // =====================================================================================

    private BlockJson FrontPage()
    {
        var blocks = new BlockJson();

        Block(blocks, "heroBlock", null,
        [
            new Field("kicker", "Professionel website-leverandør · Umbraco CMS"),
            new Field("heading", "Professionelle websites til virksomheder, der stiller krav."),
            new Field("headingHighlight", "der stiller krav."),
            new Field("text", "JE Innovation designer, udvikler og drifter skræddersyede websites på Umbraco CMS — løsninger, der afspejler jeres brand, og som I selv kan vedligeholde."),
            new Field("height", Choice("fuld")),
            new Field("illustration", Choice("cms")),
            new Field("buttons", Rows(SiteSchema.Rows.Button,
                Button("Se referencer", "/referencer/", "mint"),
                Button("Book et møde", "/kontakt/", "lys"))),
        ]);

        Block(blocks, "cardGridBlock", "Fortællingen bag",
        [
            new Field("heading", "Dansk software, europæisk infrastruktur."),
            new Field("headingHighlight", "europæisk infrastruktur."),
            new Field("layout", Choice("gitter")),
            new Field("cards", Rows(SiteSchema.Rows.Card,
                Card(
                    kicker: "Kapitel 1 · CMS",
                    title: "Dansk software i kernen",
                    text: "Vi bygger alle websites på Umbraco — et modent open source-CMS på Microsoft .NET, skabt i Odense og brugt verden over. Backoffice er lavet til redaktører, ikke udviklere.",
                    illustration: "umbraco",
                    bulletsLabel: "Det betyder for jer",
                    bullets: ["Ingen licens — I ejer selv koden og indholdet", "Single sign-on med jeres Microsoft- eller Google-konto"]),
                Card(
                    kicker: "Kapitel 2 · Hosting",
                    title: "Jeres website kører i Tyskland",
                    text: "Vores servere står i datacentre i Tyskland, under europæisk databeskyttelse. Det giver kort vej til jeres danske besøgende — og vished for, hvor jeres website og indhold ligger.",
                    illustration: "hosting",
                    bulletsLabel: "Det betyder for jer",
                    bullets: ["Website og indhold ligger i EU, driftet under GDPR", "SSL, backup og løbende opdateringer"]))),
        ]);

        Block(blocks, "featureSplitBlock", "Synlighed",
        [
            new Field("heading", "Vi lægger altid vægt på SEO og GEO."),
            new Field("headingHighlight", "SEO og GEO."),
            new Field("text", "Et smukt website gør ingen forskel, hvis ingen finder det. Derfor er synlighed bygget ind i alt, vi laver — på Google og i de AI-tjenester, jeres kunder spørger."),
            new Field("illustration", Choice("seo")),
            new Field("columns", Rows(SiteSchema.Rows.Card,
                Card(
                    kicker: "SEO",
                    title: "Fundet på Google",
                    text: "Søgemaskineoptimering starter i strukturen, ikke i teksten bagefter. Vi bygger hver side med en klar opbygning, rene adresser og hurtige sider — og I kan selv rette titler og beskrivelser i backoffice.",
                    bullets: ["Sidestruktur, metadata og redirects fra jeres gamle site", "Hurtige sider og optimerede billeder"]),
                Card(
                    kicker: "GEO",
                    title: "Nævnt i AI-svar",
                    text: "Flere og flere spørger ChatGPT, Perplexity eller Googles AI frem for at søge. Generative Engine Optimization gør jeres indhold let for AI at forstå, stole på og henvise til.",
                    bullets: ["Strukturerede data (schema.org) om virksomhed og ydelser", "Indhold skrevet som klare svar på kundernes spørgsmål"]))),
        ]);

        // DRAFTS: company and industry only, until the customers have given their own words.
        Block(blocks, "reviewsBlock", "Hvad siger kunderne",
        [
            new Field("reviews", Rows(SiteSchema.Rows.Review,
                Review("Vi har fået et website, der ligner salonen — roligt og indbydende. Kunderne finder let vej til booking, og jeg retter selv åbningstider og priser, når der sker noget nyt.", "Stina Hair Studio", "Frisørsalon"),
                Review("De forstod mit logo og mit brand fra første møde. Det nye site føles som klinikken, og kunderne finder nemt behandlinger, priser og gavekort.", "ChaiChai Studio", "Skønhedsklinik"),
                Review("Vi fik samlet værksted og webshop i én løsning med et designsystem, der holder hele vejen. Og når vi skal have noget nyt, er der en fast kontaktperson, der kender sitet.", "JE Performance", "Motorsport og e-handel"))),
            new Field("linkText", "Se alle referencer"),
            new Field("link", InternalLink("Referencer", "/referencer/")),
        ]);

        Cta(blocks, "Én leverandør — fra design til drift. Websites fra 10.000 kr. ekskl. moms, og vi vender tilbage inden for én arbejdsdag med et forslag til forløb og pris.", withPricesLink: true);

        return blocks;
    }

    // =====================================================================================
    //  Referencer
    // =====================================================================================

    private BlockJson ReferencesPage()
    {
        var blocks = new BlockJson();

        PageHead(blocks, "Referencer", "Websites, vi har udviklet.", "vi har udviklet.",
            "Et udvalg af de virksomheder, vi har designet, udviklet og drifter websites for — hver med sit eget udtryk og et CMS, de selv kan styre.");

        Case(blocks, "01 · Frisørsalon", "stina", "stina-hair-studio", "Stina Hair Studio",
            "En rolig salon-side med onlinebooking, som kunden selv vedligeholder.",
            "Salonen ønskede et website med ro og struktur, der viser ydelserne og gør det let at booke tid. Forsiden har en videohero, ydelser, anmeldelser og en tydelig vej til booking. Indholdet er bygget som blokke i Umbraco, så salonen selv retter adresse, åbningstider, tekster og billeder.",
            "Frisørsalon", "Design · Udvikling · Booking · Hosting og drift",
            ("stinahairstudio.dk", "https://stinahairstudio.dk"),
            ["Videoforside, ydelser og anmeldelser", "Integration med onlinebooking", "Cookie-samtykke og statistik efter accept", "Hosting i Tyskland med automatiseret udrulning"]);

        Case(blocks, "02 · Skønhedsklinik", "chai", "chaichai-studio", "ChaiChai Studio",
            "Et nyt website bygget på klinikkens eget brand.",
            "Klinikken havde et stærkt logo, men et website, der ikke levede op til det. Det nye udtryk tager udgangspunkt i det runde logo: lette versaler, skarpe hjørner og en mørk hero. Behandlinger, prisliste, gavekort og anmeldelser er samlet, med booking direkte fra siden.",
            "Skønhedsklinik", "Brand på web · Design · Prisliste · Gavekort",
            ("[LINK TIL SITET]", null),
            ["Visuel identitet oversat til web", "Behandlinger og prisliste", "Gavekort og anmeldelser", "Integration med onlinebooking"]);

        Case(blocks, "03 · Motorsport og e-handel", "je", "je-performance", "JE Performance",
            "Website og webshop for værksted, tuning og reservedele.",
            "Værksted og webshop samlet i én løsning, med et nyt design bygget på en ny visuel profil. Forsiden åbner med en videohero fra værkstedet og på banen, menuen har mega-menuer til services, shop og biler til salg, og søgningen finder produkter, varegrupper og nyheder, mens man skriver. Et eget designsystem sikrer et ensartet udtryk på tværs af sider og kampagner.",
            "Motorsport og e-handel", "Nyt design · Webshop · Designsystem · Hosting og drift",
            ("jeperformance.com", "https://jeperformance.com"),
            ["Videohero og mega-menuer", "Webshop med varegrupper, filtre og producenter", "Søgning på tværs af produkter og indhold", "Eget designsystem og brand book"]);

        Cta(blocks, "Vi vender tilbage inden for én arbejdsdag med et forslag til forløb og pris.");

        return blocks;
    }

    private void Case(
        BlockJson blocks,
        string label,
        string anchor,
        string image,
        string name,
        string summary,
        string text,
        string industry,
        string delivery,
        (string Text, string? Url) website,
        string[] bullets)
        => Block(blocks, "showcaseBlock", label, anchorId: anchor, fields:
        [
            new Field("image", Media(image)),
            new Field("imageAlt", $"Forsiden af {name}"),
            new Field("heading", name),
            new Field("headingLevel", Choice("h2")),
            new Field("text", $"<p>{summary}</p><p>{text}</p>"),
            new Field("bullets", Rows(SiteSchema.Rows.Bullet, bullets.Select(b => new[] { new Field("text", b) }).ToArray())),
            new Field("facts", Rows(SiteSchema.Rows.Fact,
                Fact("Branche", industry),
                Fact("Leverance", delivery),
                Fact("Platform", "Umbraco CMS"),
                Fact("Website", website.Text, website.Url is null ? null : ExternalLink(website.Text, website.Url)))),
        ]);

    // =====================================================================================
    //  Ydelser
    // =====================================================================================

    private BlockJson ServicesPage()
    {
        var blocks = new BlockJson();

        PageHead(blocks, "Ydelser", "Én leverandør — fra design til drift.", "fra design til drift.",
            "Vi samler hele leverancen ét sted, så I har ét ansvarligt led for jeres website: design, udvikling, integrationer, hosting og support.");

        Block(blocks, "cardGridBlock", null,
        [
            new Field("layout", Choice("gitter")),
            new Field("cards", Rows(SiteSchema.Rows.Card,
                Card("01", "Webdesign", "Skræddersyet design ud fra jeres brand, på desktop og mobil, godkendt før udvikling.",
                    bullets: ["Design af alle sider på desktop og mobil", "Klikbar prototype til godkendelse", "Designsystem med farver, typografi og komponenter"]),
                Card("02", "Udvikling i Umbraco", "Struktureret indhold og genbrugelige blokke, så jeres medarbejdere selv kan opdatere sitet.",
                    bullets: ["Indholdsblokke tilpasset jeres design", "Backoffice med forhåndsvisning", "Roller og rettigheder til redaktører"]),
                Card("03", "Webshop og integrationer", "Webshop, onlinebooking og koblinger til de systemer, I allerede anvender.",
                    bullets: ["Webshop med varegrupper og filtre", "Onlinebooking og gavekort", "Integration til eksterne systemer"]),
                Card("04", "Hosting og drift", "Drift på servere i Tyskland med SSL, backup og løbende opdateringer.",
                    bullets: ["Hosting i tyske datacentre", "SSL-certifikat og backup", "Versionsstyret, automatiseret udrulning"]),
                Card("05", "Support og videreudvikling", "Fast kontaktperson og nye funktioner, når jeres forretning udvikler sig.",
                    bullets: ["Fast kontaktperson", "Fejlrettelser og opdateringer", "Nye sider og funktioner efter aftale"]),
                Card("06", "SEO og GEO", "Synlighed på Google og i AI-svar er bygget ind fra første skitse — ikke et tilkøb bagefter.",
                    bullets: ["Teknisk SEO: struktur, metadata og hastighed", "Strukturerede data, som AI-tjenester kan læse", "Statistik efter samtykke, så I kan følge effekten"]))),
        ]);

        Block(blocks, "priceCardsBlock", "Pris",
        [
            new Field("heading", "Gennemskuelig prissætning"),
            new Field("text", "Fast pris på opstart og en månedlig aftale på drift og support. Alle priser er ekskl. moms."),
            new Field("prices", Rows(SiteSchema.Rows.Price,
                [
                    new Field("label", "Opstart"),
                    new Field("amount", "Fra 10.000 kr."),
                    new Field("unit", "ekskl. moms"),
                    new Field("text", "Design, udvikling i Umbraco, mobilversion, cookie-samtykke, statistik og oplæring."),
                ],
                [
                    new Field("label", "Drift"),
                    new Field("amount", "500 kr."),
                    new Field("unit", "pr. måned ekskl. moms"),
                    new Field("text", "Hosting i Tyskland, SSL, backup, opdateringer og support."),
                ])),
        ]);

        Cta(blocks, "Vi vender tilbage inden for én arbejdsdag med et forslag til forløb og pris.");

        return blocks;
    }

    // =====================================================================================
    //  Arbejdsmetode
    // =====================================================================================

    private BlockJson MethodPage()
    {
        var blocks = new BlockJson();

        PageHead(blocks, "Arbejdsmetode", "En gennemskuelig proces i fem faser.", "i fem faser.",
            "I godkender hver fase, før vi går videre. Det giver overblik over tid, økonomi og leverance — og ingen overraskelser undervejs.");

        Block(blocks, "timelineBlock", null,
        [
            new Field("layout", Choice("faser")),
            new Field("items", Rows(SiteSchema.Rows.Timeline,
                Phase("01", "Afklaring", "Vi gennemgår jeres forretning, målgruppe og nuværende website, og afklarer indhold, sidestruktur og integrationer.", "Oplæg med sidestruktur, tidsplan og pris"),
                Phase("02", "Design", "I får designet alle sider på desktop og mobil som en klikbar prototype. Vi justerer, indtil I godkender.", "Godkendt design af alle sider"),
                Phase("03", "Udvikling", "Designet bygges i Umbraco som genbrugelige blokke, og booking, webshop eller andre systemer kobles på.", "Færdigt website på et testmiljø"),
                Phase("04", "Lancering", "Vi flytter domænet, sætter SSL, cookie-samtykke og statistik op og gennemgår backoffice med jeres redaktører.", "Website i drift og oplærte redaktører"),
                Phase("05", "Drift og support", "Vi drifter og opdaterer løsningen og bygger videre, når der er behov for nye sider eller funktioner.", "Driftsaftale med fast kontaktperson"))),
        ]);

        Block(blocks, "valuesBlock", "Samarbejde",
        [
            new Field("heading", "Sådan arbejder vi sammen"),
            new Field("text", "Tre principper, der gælder i alle vores projekter."),
            new Field("items", Rows(SiteSchema.Rows.Value,
                Value("Fast kontaktperson", "Den samme person følger jer fra første møde til drift."),
                Value("Godkendelse undervejs", "Hver fase afsluttes med en leverance, som I godkender."),
                Value("Oplæring ved lancering", "Jeres redaktører får en gennemgang af backoffice."))),
        ]);

        Cta(blocks, "Vi vender tilbage inden for én arbejdsdag med et forslag til forløb og pris.");

        return blocks;
    }

    // =====================================================================================
    //  Teknologi
    // =====================================================================================

    private BlockJson TechnologyPage()
    {
        var blocks = new BlockJson();

        PageHead(blocks, "Teknologi", "Bygget på Umbraco CMS.", "Umbraco CMS.",
            "Umbraco er et dansk-udviklet open source-CMS på Microsoft .NET, der anvendes af virksomheder og organisationer verden over.");

        Block(blocks, "valuesBlock", null,
        [
            new Field("items", Rows(SiteSchema.Rows.Value,
                Value("Ingen licens", "Umbraco er open source. I betaler for udvikling og drift — ikke for at bruge systemet."),
                Value("I ejer jeres website", "Kode og indhold er jeres. I er ikke bundet til et sidebyggeri eller en bestemt platform."),
                Value("Redaktørvenligt", "Tekster, billeder og sider rettes i et overskueligt backoffice med forhåndsvisning."))),
        ]);

        Block(blocks, "cardGridBlock", "Europæisk forsyningskæde",
        [
            new Field("heading", "Hele kæden på europæisk grund"),
            new Field("text", "Dansk udvikling, dansk CMS og hosting i Tyskland. Jeres website og indhold ligger hos europæiske leverandører, under europæisk lovgivning."),
            new Field("layout", Choice("kaede")),
            new Field("cards", Rows(SiteSchema.Rows.Card,
                Card("01 · Udvikling", "JE Innovation", "Design og udvikling foregår i Danmark.", badge: "DK"),
                Card("02 · CMS", "Umbraco", "Dansk-udviklet open source-CMS fra Odense.", badge: "DK"),
                Card("03 · Hosting", "Datacentre i Tyskland", "Jeres website og indhold ligger på servere i Tyskland.", badge: "DE"),
                Card("04 · Lovgivning", "GDPR", "Hele kæden er underlagt europæisk databeskyttelse.", badge: "EU"))),
        ]);

        Block(blocks, "showcaseBlock", "Teknisk overblik", background: "accent", fields:
        [
            new Field("heading", "Platform og drift"),
            new Field("headingLevel", Choice("h2")),
            new Field("text", "<p>Alle løsninger kører på samme velafprøvede platform, med versionsstyring, automatiseret udrulning og hosting i Tyskland.</p>"),
            new Field("facts", Rows(SiteSchema.Rows.Fact,
                Fact("CMS", "Umbraco"),
                Fact("Platform", "Microsoft .NET"),
                Fact("Hosting", "Datacentre i Tyskland"),
                Fact("Udrulning", "Versionsstyret i GitHub, automatiseret deploy"),
                Fact("Sikkerhed", "SSL, backup og løbende opdateringer"),
                Fact("Compliance", "Cookie-samtykke og GDPR"),
                Fact("Redigering", "Backoffice med forhåndsvisning og genbrugelige blokke"))),
        ]);

        Cta(blocks, "Vi vender tilbage inden for én arbejdsdag med et forslag til forløb og pris.");

        return blocks;
    }

    // =====================================================================================
    //  Kontakt
    // =====================================================================================

    private BlockJson ContactPage()
    {
        var blocks = new BlockJson();

        PageHead(blocks, "Kontakt", "Lad os tale om jeres næste website.", "næste website.",
            "Fortæl kort om jeres virksomhed og behov, så vender vi tilbage inden for én arbejdsdag med et forslag til forløb og pris.");

        Block(blocks, "contactBlock", null,
        [
            new Field("infoHeading", "Kontaktoplysninger"),
            new Field("formHeading", "Send en forespørgsel"),
        ]);

        return blocks;
    }

    // =====================================================================================
    //  404
    // =====================================================================================

    private BlockJson NotFoundPage()
    {
        var blocks = new BlockJson();

        Block(blocks, "textImagesBlock", null,
        [
            new Field("text", "<p>Siden er flyttet, eller adressen er skrevet forkert. Prøv forsiden, eller se hvad vi tilbyder under Ydelser.</p>"),
            new Field("button", InternalLink("Til forsiden", "/")),
            new Field("buttonText", "Til forsiden"),
        ]);

        return blocks;
    }

    // =====================================================================================
    //  Small builders
    // =====================================================================================

    private IContent Page(IContent home, string name, BlockJson blocks, string description)
    {
        var page = Create(name, home, SiteSchema.DocTypes.Page);
        page.SetValue(SiteSchema.Props.Blocks, ToJson(blocks));
        page.SetValue(SiteSchema.Props.MetaDescription, description);
        Publish(page);
        return page;
    }

    /// <summary>The dark top of a subpage: the next block lies up over its lower edge.</summary>
    private void PageHead(BlockJson blocks, string kicker, string heading, string highlight, string text)
        => Block(blocks, "heroBlock", null,
        [
            new Field("kicker", kicker),
            new Field("heading", heading),
            new Field("headingHighlight", highlight),
            new Field("text", text),
            new Field("height", Choice("halv")),
        ]);

    /// <summary>The contact panel every page but Kontakt ends with.</summary>
    private void Cta(BlockJson blocks, string text, bool withPricesLink = false)
        => Block(blocks, "ctaBlock", "Kontakt",
        [
            new Field("heading", "Lad os tale om jeres næste website."),
            new Field("text", text),
            new Field("link", withPricesLink ? InternalLink("Se ydelser og priser", "/ydelser/") : null),
            new Field("linkText", withPricesLink ? "Se ydelser og priser" : null),
            new Field("button", InternalLink("Book et møde", "/kontakt/")),
            new Field("buttonText", "Book et møde"),
            new Field("style", Choice("kort")),
            new Field("sideLinks", _json.Serialize(new[] { "E-mail" })),
        ]);

    private Field[] Card(
        string kicker,
        string title,
        string text,
        string? illustration = null,
        string? badge = null,
        string? bulletsLabel = null,
        string[]? bullets = null) =>
    [
        new Field("kicker", kicker),
        new Field("title", title),
        new Field("text", text),
        new Field("illustration", illustration is null ? null : Choice(illustration)),
        new Field("badge", badge),
        new Field("bulletsLabel", bulletsLabel),
        new Field("bullets", bullets is null
            ? null
            : Rows(SiteSchema.Rows.Bullet, bullets.Select(b => new[] { new Field("text", b) }).ToArray())),
    ];

    private Field[] Button(string text, string url, string style) =>
    [
        new Field("text", text),
        new Field("link", InternalLink(text, url)),
        new Field("style", Choice(style)),
    ];

    private static Field[] Review(string text, string company, string industry) =>
    [
        new Field(ReviewAliases.Text, text),
        new Field(ReviewAliases.Name, company),
        new Field(ReviewAliases.Role, industry),
    ];

    private static Field[] Fact(string label, string value, string? link = null) =>
    [
        new Field("label", label),
        new Field("value", value),
        new Field("link", link),
    ];

    private static Field[] Phase(string number, string heading, string text, string deliverable) =>
    [
        new Field("period", number),
        new Field("heading", heading),
        new Field("text", text),
        new Field("deliverable", deliverable),
    ];

    private static Field[] Value(string title, string text) =>
    [
        new Field("title", title),
        new Field("text", text),
    ];

    private void Block(
        BlockJson blocks,
        string elementAlias,
        string? label,
        Field[] fields,
        string? background = null,
        string? anchorId = null)
        => blocks.Add(
            ElementKey(elementAlias),
            elementAlias,
            fields,
            new BlockSettings(
                ElementKey(SiteSchema.BlockSettingsAlias),
                label,
                Background: background is null ? null : Choice(background),
                AnchorId: anchorId));

    /// <summary>A nested block list value: the rows inside a block.</summary>
    private string Rows(string elementAlias, params Field[][] rows)
    {
        var list = new BlockJson();
        foreach (var row in rows)
        {
            list.Add(ElementKey(elementAlias), elementAlias, row);
        }

        return ToJson(list);
    }

    /// <summary>A dropdown stores a JSON ARRAY even when it is single-select.</summary>
    private string Choice(string value) => _json.Serialize(new[] { value });

    /// <summary>A media picker value: one media item, by its node name (the seed asset's file name).</summary>
    private string? Media(string name)
        => _mediaKeys.TryGetValue(name, out var key)
            ? _json.Serialize(new[] { new { key = Guid.NewGuid(), mediaKey = key } })
            : null;

    private string ExternalLink(string name, string url)
        => _json.Serialize(new[] { new { name, url, target = "_blank" } });

    private string InternalLink(string name, string url)
        => _json.Serialize(new[] { new { name, url, target = (string?)null } });

    private static string DocumentUdi(IContent content) => $"umb://document/{content.Key:N}";

    private void LoadKeys()
    {
        foreach (var type in _contentTypeService.GetAll())
        {
            _elementKeys[type.Alias] = type.Key;
        }

        var folder = _mediaService.GetRootMedia()
            .FirstOrDefault(m => string.Equals(m.Name, MediaFolderName, StringComparison.Ordinal));

        if (folder is null)
        {
            return;
        }

        foreach (var media in _mediaService.GetPagedChildren(folder.Id, 0, 500, out _))
        {
            if (media.Name is not null)
            {
                _mediaKeys[media.Name] = media.Key;
            }
        }
    }

    /// <summary>The key of an element type, for <see cref="BlockJson.Add" />.</summary>
    internal Guid ElementKey(string alias)
        => _elementKeys.TryGetValue(alias, out var key)
            ? key
            : throw new InvalidOperationException($"Element type '{alias}' was not found.");

    /// <summary>A block list value as Umbraco stores it.</summary>
    internal string ToJson(BlockJson blocks) => blocks.ToJson(_json);

    internal IContent Create(string name, IContent? parent, string docTypeAlias)
        => parent is null
            ? _contentService.Create(name, Constants.System.Root, docTypeAlias)
            : _contentService.Create(name, parent.Key, docTypeAlias);

    internal void Publish(IContent content)
    {
        _contentService.Save(content);
        var result = _contentService.Publish(content, ["*"]);
        if (result.Success is false)
        {
            _logger.LogWarning("Could not publish '{Name}': {Status}.", content.Name, result.Result);
        }
    }
}
