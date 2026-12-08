using Microsoft.Extensions.Logging;
using JeInnovation.Web.Site.Blocks;
using JeInnovation.Web.Site.Contact;
using JeInnovation.Web.Site.Settings;
using JeInnovation.Web.Site.Theme;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.IO;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.PropertyEditors;
using Umbraco.Cms.Core.Serialization;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Strings;
using Umbraco.Extensions;

namespace JeInnovation.Web.Site.Seeding;

/// <summary>
///     Builds the site's schema on boot: data types, the fourteen block element types, the document
///     types, and the fixed-GUID skeleton nodes. Also restores the shipped media files when the
///     media library is empty.
///     <para>
///         It deliberately does <b>not</b> author any page content. The committed uSync snapshot owns
///         that - see the repo README. Everything here is idempotent, so it runs on every boot and
///         leaves an install that already has its schema untouched.
///     </para>
/// </summary>
public class SiteSeedHandler : INotificationAsyncHandler<UmbracoApplicationStartedNotification>
{
    private const string SeedAssetsFolder = "seed-assets";

    private static readonly TaskCompletionSource SeedingDone = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>
    ///     Completes when the seeder has run (or decided there is nothing to do). Program.cs holds
    ///     requests until then: a request that reads the content-type cache while the seeder saves a
    ///     document type deadlocks both - the request holds the cache lock and waits for SQLite, the
    ///     seeder holds SQLite and waits for the cache lock. A backoffice tab left open across a
    ///     restart was enough to hang the site for good.
    /// </summary>
    public static Task Ready => SeedingDone.Task;

    private const string MediaFolderName = "JE Innovation";

    private readonly IContentService _contentService;
    private readonly IContentTypeService _contentTypeService;
    private readonly IDataTypeService _dataTypeService;
    private readonly IWebHostEnvironment _hostEnvironment;
    private readonly ILogger<SiteSeedHandler> _logger;

    /// <summary>Set while the schema is ensured: the colour pickers were new to this install.</summary>
    private bool _colorsAdded;
    private readonly MediaFileManager _mediaFileManager;
    private readonly IMediaService _mediaService;
    private readonly MediaUrlGeneratorCollection _mediaUrlGenerators;
    private readonly PropertyEditorCollection _propertyEditors;
    private readonly IRuntimeState _runtimeState;
    private readonly IConfigurationEditorJsonSerializer _serializer;
    private readonly IShortStringHelper _shortStringHelper;
    private readonly ITemplateService _templateService;
    private readonly IContentTypeBaseServiceProvider _contentTypeBaseServiceProvider;
    private readonly IConfiguration _configuration;
    private readonly IJsonSerializer _jsonSerializer;
    private readonly InquiryStore _inquiryStore;
    private readonly IKeyValueService _keyValueService;

    public SiteSeedHandler(
        IContentService contentService,
        IContentTypeService contentTypeService,
        IDataTypeService dataTypeService,
        ITemplateService templateService,
        IMediaService mediaService,
        MediaFileManager mediaFileManager,
        MediaUrlGeneratorCollection mediaUrlGenerators,
        IContentTypeBaseServiceProvider contentTypeBaseServiceProvider,
        IShortStringHelper shortStringHelper,
        PropertyEditorCollection propertyEditors,
        IConfigurationEditorJsonSerializer serializer,
        IRuntimeState runtimeState,
        IWebHostEnvironment hostEnvironment,
        IConfiguration configuration,
        IJsonSerializer jsonSerializer,
        InquiryStore inquiryStore,
        IKeyValueService keyValueService,
        ILogger<SiteSeedHandler> logger)
    {
        _keyValueService = keyValueService;
        _inquiryStore = inquiryStore;
        _contentService = contentService;
        _contentTypeService = contentTypeService;
        _dataTypeService = dataTypeService;
        _templateService = templateService;
        _mediaService = mediaService;
        _mediaFileManager = mediaFileManager;
        _mediaUrlGenerators = mediaUrlGenerators;
        _contentTypeBaseServiceProvider = contentTypeBaseServiceProvider;
        _shortStringHelper = shortStringHelper;
        _propertyEditors = propertyEditors;
        _serializer = serializer;
        _runtimeState = runtimeState;
        _hostEnvironment = hostEnvironment;
        _configuration = configuration;
        _jsonSerializer = jsonSerializer;
        _logger = logger;
    }

    public async Task HandleAsync(
        UmbracoApplicationStartedNotification notification,
        CancellationToken cancellationToken)
    {
        try
        {
            if (_runtimeState.Level == Umbraco.Cms.Core.RuntimeLevel.Run)
            {
                await SeedAsync();
            }
        }
        catch (Exception ex)
        {
            // A schema problem must be loud in the log but must not stop the site from booting:
            // the backoffice is how it gets fixed.
            _logger.LogError(ex, "Site seeding failed.");
        }
        finally
        {
            SeedingDone.TrySetResult();
        }
    }

    private async Task SeedAsync()
    {
        var builder = new DocTypeBuilder(
            _contentTypeService,
            _dataTypeService,
            _templateService,
            _shortStringHelper,
            _propertyEditors,
            _serializer,
            Path.Combine(_hostEnvironment.ContentRootPath, "Views"));

        await EnsureSchemaAsync(builder);
        EnsureSeedMediaFiles();
        ReplaceMediaFilesOnce();

        if (_configuration.GetValue<bool>("Site:AuthorMockupContent"))
        {
            new ContentAuthor(_contentService, _contentTypeService, _mediaService, _jsonSerializer, _logger)
                .Author();
        }

        EnsureSkeletonNodes();
    }

    // =====================================================================================
    //  Schema
    // =====================================================================================

    private async Task EnsureSchemaAsync(DocTypeBuilder b)
    {
        // The shared layout must exist before any page template that sets Layout = "master.cshtml".
        await b.EnsureStandaloneTemplateAsync("Master", "master");

        var types = await EnsureDataTypesAsync(b);
        var settingsElement = await EnsureBlockSettingsAsync(b, types);
        var rows = await EnsureRowElementTypesAsync(b, types);
        var blocks = await EnsureBlockElementTypesAsync(b, types, rows);

        var pageBlocks = await b.EnsureBlockListAsync(
            SiteSchema.DataTypeNames.PageBlocks,
            blocks.Select(block => new BlockDefinition(
                block.Key, settingsElement.Key, BlockEditorLabels.For(block.Alias, block.Name!))).ToArray());

        await EnsureDocumentTypesAsync(b, types, pageBlocks);
    }

    /// <summary>
    ///     The data types the schema needs: Umbraco's built-ins, looked up by their well-known keys,
    ///     plus the dropdowns and block lists this site adds.
    /// </summary>
    /// <summary>
    ///     The rows on the right of a Citatbånd or an Opfordring ("kort"). Replaces the citatbånd's
    ///     single "Vis Instagram og Facebook" checkbox, so the editor picks the rows one by one.
    /// </summary>
    private static PropertyType SideLinksProp(DocTypeBuilder b, DataTypes t)
        => b.Prop("sideLinks", "Links i højre side", t.SideLinks,
            description: "Sæt flueben ved det, der skal stå i højre side af blokken. Adresser og numre hentes fra Forside-noden. Intet valgt = ingen links.");

    /// <summary>Retired: the citatbånd's "Vis Instagram og Facebook" checkbox, now "Links i højre side".</summary>
    private const string RetiredQuoteSocialLinks = "showSocialLinks";

    private async Task<DataTypes> EnsureDataTypesAsync(DocTypeBuilder b)
    {
        var text = await b.DataTypeAsync(Constants.DataTypes.Guids.TextstringGuid);
        var textarea = await b.DataTypeAsync(Constants.DataTypes.Guids.TextareaGuid);
        var richText = await b.DataTypeAsync(Constants.DataTypes.Guids.RichtextEditorGuid);
        var yesNo = await b.DataTypeAsync(Constants.DataTypes.Guids.CheckboxGuid);
        var date = await b.DataTypeAsync(Constants.DataTypes.Guids.DatePickerGuid);
        var number = await b.DataTypeAsync(Constants.DataTypes.Guids.NumericGuid);
        var image = await b.DataTypeAsync(Constants.DataTypes.Guids.MediaPicker3SingleImageGuid);
        var images = await b.DataTypeAsync(Constants.DataTypes.Guids.MediaPicker3MultipleImagesGuid);
        var media = await b.DataTypeAsync(Constants.DataTypes.Guids.MediaPicker3Guid);
        var mediaMultiple = await b.DataTypeAsync(Constants.DataTypes.Guids.MediaPicker3MultipleGuid);
        var contentPicker = await b.DataTypeAsync(Constants.DataTypes.Guids.ContentPickerGuid);

        return new DataTypes(
            Text: text,
            Textarea: textarea,
            RichText: richText,
            YesNo: yesNo,
            Date: date,
            Number: number,
            Image: image,
            Images: images,
            Media: media,
            MediaMultiple: mediaMultiple,
            ContentPicker: contentPicker,
            Link: await b.EnsureDataTypeFromEditorAsync(
                SiteSchema.DataTypeNames.Link,
                Constants.PropertyEditors.Aliases.MultiUrlPicker,
                "Umb.PropertyEditorUi.MultiUrlPicker",
                new Dictionary<string, object> { ["maxNumber"] = 1 }),
            // Umbraco's own colour picker: a free choice, stored as "#rrggbb". No alpha - a see-through
            // background would show whatever is behind the page.
            Color: await b.EnsureDataTypeFromEditorAsync(SiteSchema.DataTypeNames.Color,
                Constants.PropertyEditors.Aliases.ColorPickerEyeDropper, "Umb.PropertyEditorUi.EyeDropper",
                new Dictionary<string, object> { ["showAlpha"] = false, ["showPalette"] = false }),
            HeadingLevel: await Dropdown(b, SiteSchema.DataTypeNames.HeadingLevel, ["h1", "h2", "h3"]),
            Background: await Dropdown(b, SiteSchema.DataTypeNames.Background, ["standard", "tint", "accent"]),
            HeroMedia: await Dropdown(b, SiteSchema.DataTypeNames.HeroMedia, ["billede", "video"]),
            HeroHeight: await Dropdown(b, SiteSchema.DataTypeNames.HeroHeight, ["fuld", "halv"]),
            ImagePosition: await Dropdown(b, SiteSchema.DataTypeNames.ImagePosition, ["efter", "foer"]),
            ButtonStyle: await Dropdown(b, SiteSchema.DataTypeNames.ButtonStyle, ["mint", "outline", "moerk", "lys"]),
            GalleryVariant: await Dropdown(b, SiteSchema.DataTypeNames.GalleryVariant, ["mint", "hvid"]),
            CtaStyle: await Dropdown(b, SiteSchema.DataTypeNames.CtaStyle, ["midt", "kort"]),
            Illustration: await Dropdown(b, SiteSchema.DataTypeNames.Illustration, ["ingen", "cms", "umbraco", "hosting", "seo"]),
            // "referencer" came later; the data type is only created once, so an install that has it gets the item here.
            CardLayout: await b.EnsureDropdownItemsAsync(
                await Dropdown(b, SiteSchema.DataTypeNames.CardLayout, ["gitter", "kaede", "referencer"]),
                ["gitter", "kaede", "referencer"]),
            TimelineLayout: await Dropdown(b, SiteSchema.DataTypeNames.TimelineLayout, ["faser", "afsnit"]),
            SideLinks: await b.EnsureDataTypeFromEditorAsync(SiteSchema.DataTypeNames.SideLinks,
                Constants.PropertyEditors.Aliases.CheckBoxList, "Umb.PropertyEditorUi.CheckBoxList",
                new Dictionary<string, object> { ["items"] = Site.SideLinks.Options.ToList() }),
            // The site's own field (wwwroot/App_Plugins/JeSeo) counts the characters as they are
            // typed and colours the count: green inside the length Google shows in full, orange
            // close to it, red far from it. No hard limit - a long text is allowed, just flagged.
            SeoTitle: await SeoField(b, SiteSchema.DataTypeNames.SeoTitle, Constants.DataTypes.Guids.TextstringGuid,
                "Je.PropertyEditorUi.SeoTitle", goodMin: 30, goodMax: 60, near: 10, multiline: false),
            SeoDescription: await SeoField(b, SiteSchema.DataTypeNames.SeoDescription, Constants.DataTypes.Guids.TextareaGuid,
                "Je.PropertyEditorUi.SeoDescription", goodMin: 120, goodMax: 160, near: 20, multiline: true));
    }

    private static async Task<IDataType> SeoField(
        DocTypeBuilder b, string name, Guid basedOn, string editorUiAlias, int goodMin, int goodMax, int near, bool multiline)
    {
        var config = new Dictionary<string, object>
        {
            ["goodMin"] = goodMin,
            ["goodMax"] = goodMax,
            ["near"] = near,
            ["multiline"] = multiline,
        };

        return await b.SyncDataTypeUiAsync(await b.EnsureDataTypeAsync(name, basedOn, config), editorUiAlias, config);
    }

    /// <summary>
    ///     A dropdown whose stored values are the ones the code matches on. Umbraco's dropdown stores
    ///     the displayed string, so the items are short machine-readable tokens and the property's own
    ///     description explains them - a Danish caption as the stored value would break every
    ///     comparison the moment someone edits the wording.
    /// </summary>
    private static Task<IDataType> Dropdown(DocTypeBuilder b, string name, string[] items)
        => b.EnsureDataTypeAsync(
            name,
            Constants.DataTypes.Guids.DropdownGuid,
            new Dictionary<string, object>
            {
                ["items"] = items.ToList(),
                ["multiple"] = false,
            });

    /// <summary>
    ///     The settings every block carries: the section label, whether the thin rule is drawn, the
    ///     background flavour, and an anchor id the Ankermenu block can link to.
    /// </summary>
    private async Task<IContentType> EnsureBlockSettingsAsync(DocTypeBuilder b, DataTypes t)
    {
        PropertyType[] fields =
            [
                b.Prop(SiteSchema.Props.Label, "Label", t.Text,
                    description: "Den lille tekst over blokkens overskrift, fx \"Ydelser\". Vises præcis som du skriver den. Tom = ingen label."),
                b.Prop(SiteSchema.Props.HideRule, "Skjul skillelinjen øverst", t.YesNo,
                    description: "Blokke starter med en tynd linje, så man kan se hvor et nyt afsnit begynder. Sæt kryds for at fjerne den."),
                b.Prop(SiteSchema.Props.Background, "Baggrund", t.Background,
                    description: "standard = den lyse flade, som sidens blokke står på · tint = hvid · accent = den mørkegrønne gradient med lys tekst (fx \"Platform og drift\")."),
                b.Prop(SiteSchema.Props.AnchorId, "Anker-id", t.Text,
                    description: "Et kort ord uden mellemrum, fx \"hosting\". Ankermenuen kan hoppe hertil."),
            ];

        var settings = await b.CreateElementAsync(
            SiteSchema.BlockSettingsAlias, "Blokindstillinger", "icon-settings",
            [("settings", "Indstillinger", fields)]);

        // Labels are no longer numbered, so the box that opted a label out of the numbering is gone.
        await b.SyncPropertiesAsync(settings, fields);
        await b.RemovePropertiesAsync(settings, SiteSchema.Props.HideNumber);

        return settings;
    }

    /// <summary>The element types behind the repeating rows inside blocks, and a block list for each.</summary>
    private async Task<RowTypes> EnsureRowElementTypesAsync(DocTypeBuilder b, DataTypes t)
    {
        var button = await b.CreateElementAsync(SiteSchema.Rows.Button, "Knap", "icon-hand-pointer",
            [("content", "Indhold",
            [
                b.Prop("text", "Tekst", t.Text, mandatory: true),
                b.Prop("link", "Link", t.Link),
                b.Prop("style", "Stil", t.ButtonStyle,
                description: "mint = den fyldte accentknap · outline = kun kant · moerk = mørk knap."),
            ])]);

        var bullet = await b.CreateElementAsync(SiteSchema.Rows.Bullet, "Punkt", "icon-tag",
            [("content", "Indhold", [b.Prop("text", "Tekst", t.Text, mandatory: true)])]);
        var bullets = await Rows(b, bullet);

        PropertyType[] cardFields =
        [
            b.Prop("image", "Billede", t.Image),
            b.Prop("imageAlt", "Alt-tekst", t.Text),
            b.Prop("illustration", "Illustration", t.Illustration,
                description: "En tegnet illustration øverst på kortet i stedet for et billede: umbraco = Umbraco-ordmærket · hosting = Danmark til Tyskland · cms = redigering i CMS'et · seo = søgeresultat og AI-svar · ingen = ingen."),
            b.Prop("kicker", "Overlinje", t.Text,
                description: "Den lille tekst over titlen, fx \"01\" eller \"Kapitel 1 · CMS\". På et delt kort vises den som et lille mærke."),
            b.Prop("badge", "Mærke", t.Text,
                description: "Et kort mærke i kortets øverste højre hjørne, fx \"DK\". Bruges i kæden. Tom = intet mærke."),
            b.Prop("title", "Titel", t.Text, mandatory: true),
            b.Prop("text", "Tekst", t.Textarea),
            b.Prop("bulletsLabel", "Overskrift over punkter", t.Text),
            b.Prop("bullets", "Punkter", bullets),
            b.Prop("link", "Link", t.Link),
        ];

        var card = await b.CreateElementAsync(SiteSchema.Rows.Card, "Kort", "icon-thumbnail-list",
            [("content", "Indhold", cardFields)]);
        await b.EnsureTabAsync(card, "content", "Indhold", cardFields);
        await b.SyncPropertiesAsync(card, cardFields);

        var review = await b.CreateElementAsync(SiteSchema.Rows.Review, "Anmeldelse", "icon-chat",
            [("content", "Indhold",
            [
                b.Prop(ReviewAliases.Text, "Citat", t.Textarea, mandatory: true),
                b.Prop(ReviewAliases.Name, "Navn", t.Text),
                b.Prop(ReviewAliases.Role, "Virksomhed / rolle", t.Text,
                    description: "Fx \"Direktør, Firma ApS\". Vises efter navnet."),
            ])]);

        var gallery = await b.CreateElementAsync(SiteSchema.Rows.Gallery, "Galleri-felt", "icon-picture",
            [("content", "Indhold",
            [
                b.Prop("image", "Billede", t.Image),
                b.Prop("imageAlt", "Alt-tekst", t.Text),
                b.Prop("quote", "Citat (i stedet for billede)", t.Textarea),
                b.Prop("source", "Kilde", t.Text),
                b.Prop("variant", "Citatfarve", t.GalleryVariant,
                description: "mint = citatet på accentfarve · hvid = citatet på hvid."),
            ])]);

        PropertyType[] timelineFields =
        [
            b.Prop("period", "Periode / nummer", t.Text,
                description: "Står forrest: i en fase det runde nummer (\"01\"), i et afsnit den lille grønne overskrift (\"Dataansvarlig\")."),
            b.Prop("heading", "Overskrift", t.Text),
            b.Prop("text", "Tekst", t.Textarea),
            b.Prop("deliverable", "Leverance", t.Text,
                description: "Det, fasen afleverer, fx \"Godkendt design af alle sider\". Vises som et lille mærke. Tom = intet mærke."),
            b.Prop("isQuote", "Vis som citat", t.YesNo),
        ];

        var timeline = await b.CreateElementAsync(SiteSchema.Rows.Timeline, "Tidslinje-punkt", "icon-time",
            [("content", "Indhold", timelineFields)]);
        await b.EnsureTabAsync(timeline, "content", "Indhold", timelineFields);
        await b.SyncPropertiesAsync(timeline, timelineFields);

        var value = await b.CreateElementAsync(SiteSchema.Rows.Value, "Værdi", "icon-hearts",
            [("content", "Indhold",
            [
                b.Prop("title", "Titel", t.Text, mandatory: true),
                b.Prop("text", "Tekst", t.Textarea),
            ])]);

        var faq = await b.CreateElementAsync(SiteSchema.Rows.Faq, "Spørgsmål", "icon-help-alt",
            [("content", "Indhold",
            [
                b.Prop("question", "Spørgsmål", t.Text, mandatory: true),
                b.Prop("answer", "Svar", t.RichText),
            ])]);

        var anchor = await b.CreateElementAsync(SiteSchema.Rows.Anchor, "Ankerpunkt", "icon-link",
            [("content", "Indhold",
            [
                b.Prop("text", "Tekst", t.Text, mandatory: true),
                b.Prop("anchorId", "Anker-id", t.Text, mandatory: true),
            ])]);

        var fact = await b.CreateElementAsync(SiteSchema.Rows.Fact, "Faktum", "icon-list",
            [("content", "Indhold",
            [
                b.Prop("label", "Betegnelse", t.Text, mandatory: true,
                    description: "Den lille tekst til venstre, fx \"Branche\" eller \"CMS\"."),
                b.Prop("value", "Værdi", t.Text, mandatory: true),
                b.Prop("link", "Link", t.Link,
                    description: "Gør værdien til et link, fx til kundens website. Tom = ren tekst."),
            ])]);

        var price = await b.CreateElementAsync(SiteSchema.Rows.Price, "Pris", "icon-coins",
            [("content", "Indhold",
            [
                b.Prop("label", "Betegnelse", t.Text, mandatory: true,
                    description: "Den lille tekst øverst, fx \"Opstart\" eller \"Drift\"."),
                b.Prop("amount", "Beløb", t.Text, mandatory: true,
                    description: "Skrives som det skal stå, fx \"Fra 10.000 kr.\"."),
                b.Prop("unit", "Efter beløbet", t.Text,
                    description: "Den lille tekst efter beløbet, fx \"pr. måned ekskl. moms\"."),
                b.Prop("text", "Hvad prisen dækker", t.Textarea),
            ])]);

        return new RowTypes(
            Buttons: await Rows(b, button),
            Bullets: bullets,
            Cards: await Rows(b, card),
            Reviews: await Rows(b, review),
            Gallery: await Rows(b, gallery),
            Timeline: await Rows(b, timeline),
            Values: await Rows(b, value),
            Faq: await Rows(b, faq),
            Anchors: await Rows(b, anchor),
            Facts: await Rows(b, fact),
            Prices: await Rows(b, price));
    }

    /// <summary>A block list over one row element type, with no settings model - rows have no label.</summary>
    private static Task<IDataType> Rows(DocTypeBuilder b, IContentType rowType)
        => b.EnsureBlockListAsync(
            SiteSchema.DataTypeNames.RowsOf(rowType.Alias),
            [new BlockDefinition(rowType.Key, null, BlockEditorLabels.For(rowType.Alias, rowType.Name!))]);

    /// <summary>
    ///     The seventeen blocks, in the order <see cref="DocTypeBuilder.BlockAliases" /> lists them -
    ///     a test fails if this method ever creates a different set.
    /// </summary>
    private async Task<IReadOnlyList<IContentType>> EnsureBlockElementTypesAsync(
        DocTypeBuilder b,
        DataTypes t,
        RowTypes rows)
    {
        var blocks = new List<IContentType>
        {
            await b.CreateElementAsync("heroBlock", "Hero", "icon-video",
            [("content", "Indhold",
            [
                b.Prop("mediaType", "Baggrund: billede eller video", t.HeroMedia,
                    description: "Vælg billede eller video. Vælger du video, bruges feltet Video; ellers bruges Billede."),
                b.Prop("video", "Video", t.Media),
                b.Prop("poster", "Videoens stillbillede", t.Image),
                b.Prop("image", "Billede", t.Image),
                b.Prop("imageAlt", "Alt-tekst", t.Text),
                b.Prop("kicker", "Overlinje", t.Text,
                    description: "Den lille tekst i pillen over overskriften, fx \"Ydelser\"."),
                b.Prop("heading", "Overskrift", t.Text),
                b.Prop("headingHighlight", "Fremhævet del af overskriften", t.Text,
                    description: "Gentag de ord fra overskriften, der skal stå i grønt, fx \"der stiller krav.\". De skal stå præcis sådan i overskriften. Tom = ingen fremhævning."),
                b.Prop("text", "Tekst", t.Textarea),
                b.Prop("height", "Højde", t.HeroHeight,
                    description: "fuld = forsidens store top med knapper og illustration · halv = undersidernes top, hvor den næste blok lægger sig op over kanten."),
                b.Prop("illustration", "Illustration", t.Illustration,
                    description: "Kun ved fuld højde: cms = redigering i CMS'et, der lægger sig ned over den lyse flade. Vælges billede eller video, vises det i stedet. ingen = ingen."),
                b.Prop("buttons", "Knapper", rows.Buttons),
            ])]),

            await b.CreateElementAsync("textImagesBlock", "Tekst & billeder", "icon-article",
            [("content", "Indhold",
            [
                b.Prop("heading", "Overskrift", t.Text),
                b.Prop("headingLevel", "Overskriftsniveau", t.HeadingLevel,
                    description: "h2 er et nyt hovedafsnit, h3 er et underafsnit. Vælg h3, når blokken hører under den forrige."),
                b.Prop("text", "Tekst", t.RichText),
                b.Prop("images", "Billeder (1-3)", t.Images),
                b.Prop("imagePlaceholder", "Tekst i en tom billedplads", t.Text,
                    description: "Vises som en stiplet plads mellem billederne - til et billede der mangler endnu."),
                b.Prop("showContactRows", "Vis kontaktoplysninger", t.YesNo,
                    description: "E-mail, telefon, adresse og CVR under teksten. Hentes fra Forside-noden."),
                b.Prop("button", "Knap", t.Link),
                b.Prop("buttonText", "Knaptekst", t.Text),
                b.Prop("link", "Pil-link ved siden af knappen", t.Link),
                b.Prop("linkText", "Pil-linkets tekst", t.Text),
                b.Prop("imagePosition", "Billeder før eller efter teksten", t.ImagePosition,
                    description: "foer = billederne til venstre for teksten · efter = til højre."),
            ])]),

            await b.CreateElementAsync("showcaseBlock", "Showcase", "icon-split",
            [("content", "Indhold",
            [
                b.Prop("image", "Billede", t.Image),
                b.Prop("imageAlt", "Alt-tekst", t.Text),
                b.Prop("heading", "Overskrift", t.Text),
                b.Prop("headingLevel", "Overskriftsniveau", t.HeadingLevel),
                b.Prop("text", "Tekst", t.RichText),
                b.Prop("bulletsLabel", "Overskrift over punkter", t.Text),
                b.Prop("bullets", "Punkter", rows.Bullets),
                b.Prop("facts", "Fakta", rows.Facts,
                    description: "Rækker som \"Branche · Frisørsalon\". Med billede står de under overskriften; uden billede står de i højre side."),
                b.Prop("button", "Knap", t.Link),
                b.Prop("buttonText", "Knaptekst", t.Text),
                b.Prop("reverse", "Byt om på billede og tekst", t.YesNo),
            ])]),

            await b.CreateElementAsync("featureSplitBlock", "Delt kort", "icon-application-window-alt",
            [("content", "Indhold",
            [
                b.Prop("heading", "Overskrift", t.Text),
                b.Prop("headingHighlight", "Fremhævet del af overskriften", t.Text,
                    description: "Gentag de ord fra overskriften, der skal stå i grønt, fx \"der stiller krav.\". De skal stå præcis sådan i overskriften. Tom = ingen fremhævning."),
                b.Prop("text", "Tekst ved siden af", t.Textarea),
                b.Prop("illustration", "Illustration", t.Illustration,
                    description: "Den mørke flade i kortets venstre side: seo = søgeresultat og AI-svar · cms = redigering i CMS'et · umbraco · hosting. Vælges et billede, vises det i stedet."),
                b.Prop("image", "Billede", t.Image),
                b.Prop("imageAlt", "Alt-tekst", t.Text),
                b.Prop("columns", "Spalter", rows.Cards,
                    description: "Spalterne i kortets højre side. Overlinjen vises som et lille mærke, fx \"SEO\"."),
            ])]),

            await b.CreateElementAsync("cardGridBlock", "Kortgitter", "icon-thumbnails",
            [("content", "Indhold",
            [
                b.Prop("heading", "Overskrift", t.Text),
                b.Prop("headingHighlight", "Fremhævet del af overskriften", t.Text,
                    description: "Gentag de ord fra overskriften, der skal stå i grønt, fx \"der stiller krav.\". De skal stå præcis sådan i overskriften. Tom = ingen fremhævning."),
                b.Prop("text", "Tekst ved siden af", t.Textarea),
                b.Prop("link", "Link ved siden af", t.Link),
                b.Prop("linkText", "Linktekst", t.Text),
                b.Prop("layout", "Kortenes form", t.CardLayout,
                    description: "gitter = hvide kort ved siden af hinanden · kaede = kort på en række med pile imellem (fx forsyningskæden)."),
                b.Prop("cards", "Kort", rows.Cards),
            ])]),

            await b.CreateElementAsync("priceCardsBlock", "Priskort", "icon-coins",
            [("content", "Indhold",
            [
                b.Prop("heading", "Overskrift", t.Text),
                b.Prop("headingHighlight", "Fremhævet del af overskriften", t.Text,
                    description: "Gentag de ord fra overskriften, der skal stå i grønt, fx \"der stiller krav.\". De skal stå præcis sådan i overskriften. Tom = ingen fremhævning."),
                b.Prop("text", "Tekst ved siden af", t.Textarea),
                b.Prop("prices", "Priser", rows.Prices),
            ])]),

            await b.CreateElementAsync("quoteBlock", "Citatbånd", "icon-quote",
            [("content", "Indhold",
            [
                b.Prop("quote", "Citat", t.Textarea, mandatory: true),
                b.Prop("source", "Kilde", t.Text),
                SideLinksProp(b, t),
            ])]),

            await b.CreateElementAsync("imageBandBlock", "Billedbånd", "icon-picture",
            [("content", "Indhold",
            [
                b.Prop("image", "Billede", t.Image, mandatory: true),
                b.Prop("imageAlt", "Alt-tekst", t.Text),
                b.Prop("text", "Tekst henover", t.Text),
            ])]),

            await b.CreateElementAsync("reviewsBlock", "Anmeldelser", "icon-chat-active",
            [("content", "Indhold",
            [
                b.Prop("heading", "Overskrift", t.Text),
                b.Prop("text", "Note ved siden af", t.Textarea),
                b.Prop("linkText", "Linktekst", t.Text),
                b.Prop("link", "Link", t.Link),
                b.Prop("reviews", "Anmeldelser", rows.Reviews),
                b.Prop("images", "Billeder", t.Images),
            ])]),

            await b.CreateElementAsync("galleryBlock", "Galleri", "icon-grid",
            [("content", "Indhold",
            [
                b.Prop("heading", "Overskrift", t.Text),
                b.Prop("text", "Note ved siden af", t.Textarea),
                b.Prop("link", "Link", t.Link),
                b.Prop("linkText", "Linktekst", t.Text),
                b.Prop("items", "Felter", rows.Gallery),
            ])]),

            await b.CreateElementAsync("timelineBlock", "Tidslinje", "icon-time",
            [("content", "Indhold",
            [
                b.Prop("heading", "Overskrift", t.Text),
                b.Prop("layout", "Form", t.TimelineLayout,
                    description: "faser = et kort pr. punkt med rundt nummer og leverance (fx arbejdsmetoden) · afsnit = ét hvidt kort med punkterne som afsnit (fx privatlivspolitikken)."),
                b.Prop("items", "Punkter", rows.Timeline),
            ])]),

            await b.CreateElementAsync("valuesBlock", "Værdier", "icon-hearts",
            [("content", "Indhold",
            [
                b.Prop("heading", "Overskrift", t.Text),
                b.Prop("text", "Tekst ved siden af", t.Textarea),
                b.Prop("items", "Værdier", rows.Values),
            ])]),

            await b.CreateElementAsync("faqBlock", "FAQ", "icon-help-alt",
            [("content", "Indhold",
            [
                b.Prop("heading", "Overskrift", t.Text),
                b.Prop("items", "Spørgsmål og svar", rows.Faq),
            ])]),

            await b.CreateElementAsync("anchorMenuBlock", "Ankermenu", "icon-link",
            [("content", "Indhold", [b.Prop("items", "Punkter", rows.Anchors)])]),

            // The company's own contact data comes from the Forside node; the block has no field for it.
            await b.CreateElementAsync("contactBlock", "Kontakt", "icon-phone",
            [("content", "Indhold",
            [
                b.Prop("infoHeading", "Overskrift over kontaktoplysningerne", t.Text,
                    description: "E-mail, telefon, adresse og CVR hentes fra Forside-noden."),
                b.Prop("formHeading", "Overskrift over formularen", t.Text,
                    description: "Formularen selv er endnu ikke bygget; indtil da står der en pladsholder."),
            ])]),

            await b.CreateElementAsync("ctaBlock", "Opfordring", "icon-megaphone",
            [("content", "Indhold",
            [
                b.Prop("heading", "Overskrift", t.Text),
                b.Prop("text", "Tekst", t.Textarea),
                b.Prop("link", "Pil-link under teksten", t.Link),
                b.Prop("linkText", "Pil-linkets tekst", t.Text),
                b.Prop("button", "Knap", t.Link),
                b.Prop("buttonText", "Knaptekst", t.Text),
                b.Prop("style", "Form", t.CtaStyle,
                    description: "midt = centreret tekst og knap · kort = den lyse boks med knappen i højre side."),
                SideLinksProp(b, t),
            ])]),

            // The cookies themselves come from CookieCatalog, so the only field is the heading.
            await b.CreateElementAsync("cookieListBlock", "Cookieoversigt", "icon-lock",
            [("content", "Indhold",
            [
                b.Prop("heading", "Overskrift", t.Text),
                b.Prop("text", "Tekst over oversigten", t.Textarea,
                    description: "Tom = en kort standardtekst om, hvad cookies er."),
                b.Prop("note", "Note nederst", t.Text,
                    description: "En lille linje under oversigten, fx \"Senest opdateret december 2026.\"."),
            ])]),
        };

        // Fields added with the JE Innovation design. A block's element type is only created once, so an
        // install that already booted gets them here.
        foreach ((string alias, PropertyType[] fields) in new (string, PropertyType[])[]
                 {
                     ("heroBlock", [b.Prop("headingHighlight", "Fremhævet del af overskriften", t.Text), b.Prop("illustration", "Illustration", t.Illustration)]),
                     ("showcaseBlock", [b.Prop("facts", "Fakta", rows.Facts)]),
                     ("cardGridBlock", [b.Prop("headingHighlight", "Fremhævet del af overskriften", t.Text), b.Prop("layout", "Kortenes form", t.CardLayout)]),
                     ("timelineBlock", [b.Prop("layout", "Form", t.TimelineLayout)]),
                     ("valuesBlock", [b.Prop("text", "Tekst ved siden af", t.Textarea)]),
                     ("ctaBlock", [b.Prop("link", "Pil-link under teksten", t.Link), b.Prop("linkText", "Pil-linkets tekst", t.Text)]),
                     ("cookieListBlock", [b.Prop("text", "Tekst over oversigten", t.Textarea), b.Prop("note", "Note nederst", t.Text)]),
                 })
        {
            await b.EnsureTabAsync(blocks.Single(block => block.Alias == alias), "content", "Indhold", fields);
        }

        // Added after the blocks first shipped: reaches an install that already booted.
        IContentType quoteBlock = blocks.Single(block => block.Alias == "quoteBlock");
        await b.EnsureTabAsync(quoteBlock, "content", "Indhold", [SideLinksProp(b, t)]);
        await b.RemovePropertiesAsync(quoteBlock, RetiredQuoteSocialLinks);
        await b.EnsureTabAsync(blocks.Single(block => block.Alias == "ctaBlock"), "content", "Indhold", [SideLinksProp(b, t)]);

        var created = blocks.Select(block => block.Alias).ToArray();
        if (created.SequenceEqual(DocTypeBuilder.BlockAliases) is false)
        {
            throw new InvalidOperationException(
                "The seeder created a different set of blocks than DocTypeBuilder.BlockAliases lists: "
                + string.Join(", ", created.Except(DocTypeBuilder.BlockAliases)
                    .Concat(DocTypeBuilder.BlockAliases.Except(created))));
        }

        return blocks;
    }

    private async Task EnsureDocumentTypesAsync(
        DocTypeBuilder b,
        DataTypes t,
        IDataType pageBlocks)
    {
        PropertyType[] seoFields =
            [
                b.Prop(SiteSchema.Props.MetaTitle, "Titel i søgeresultatet", t.SeoTitle,
                    description: "Det blå link i Google, fx \"Hjemmesider i Umbraco · JE Innovation\". Tom = sidens navn."),
                b.Prop(SiteSchema.Props.MetaDescription, "Beskrivelse", t.SeoDescription,
                    description: "Teksten under linket i Google: hvad siden tilbyder, og hvad den besøgende kan gøre nu. Tom = arves fra siden ovenfor eller Forside."),
                b.Prop(SiteSchema.Props.ShareImage, "Delebillede", t.Image,
                    description: "Billedet der vises, når siden deles på Facebook eller sendes i en "
                                 + "besked. Tom = arves ovenfra, ellers sidens eget første billede."),
                b.Prop(SiteSchema.Props.CanonicalUrl, "Canonical-URL", t.Text,
                    description: "Lad stå tom. Udfyld kun, hvis det samme indhold med vilje findes "
                                 + "på en anden adresse, der skal tælle som originalen."),
                b.Prop(SiteSchema.Props.KeyFacts, "Nøglefakta til AI", t.Textarea,
                    description: "Korte fakta som ChatGPT kan citere, én pr. linje, fx \"Vi hoster i Tyskland.\" Tom = arves ovenfra."),
                b.Prop(SiteSchema.Props.HideFromSearch, "Skjul siden for søgemaskiner", t.YesNo,
                    description: "Sætter noindex på netop denne side. Påvirker ingen andre sider, "
                                 + "og arves ikke ned til undersider."),
            ];

        var seo = await b.CreateAsync(
            SiteSchema.Compositions.Seo, "Søgning og AI", false, null, null,
            [("seo", "Søgning og AI", seoFields)]);

        // The tab is where the length guides and the plain-language help live; an install that
        // booted before they existed gets them here.
        await b.SyncPropertiesAsync(seo, seoFields);

        PropertyType[] navigationFields =
        [
            b.Prop(SiteSchema.Props.HideFromNavigation, "Skjul siden i menuen", t.YesNo,
                description: "Siden kan stadig åbnes og linkes til, men står ikke i menuen."),
            b.Prop(SiteSchema.Props.ShowMegaMenu, "Vis mega-menu", t.YesNo,
                description: "Sæt kryds for at vise kortene fra sidens første Kortgitter som en mega-menu under sidens menupunkt (fx Ydelser). Uden kryds er menupunktet et almindeligt link."),
            b.Prop(SiteSchema.Props.MenuFeature, "Fremhævet side i mega-menuen", t.ContentPicker,
                description: "Vises som det mørke kort til højre i mega-menuen, med sidens navn og overskrift. Tom = intet mørkt kort."),
            b.Prop(SiteSchema.Props.MenuFeatureText, "Linktekst på det mørke kort", t.Text,
                description: "Fx \"Læs om platformen\". Tom = \"Læs mere\"."),
        ];

        var navigation = await b.CreateAsync(
            SiteSchema.Compositions.Navigation, "Navigation", false, null, null,
            [("navigation", "Navigation", navigationFields)]);

        // The mega-menu fields came with the JE Innovation design; an install that already booted gets them here.
        await b.EnsureTabAsync(navigation, "navigation", "Navigation", navigationFields);

        var page = await b.CreateAsync(
            SiteSchema.DocTypes.Page, "Side", false, SiteSchema.DocTypes.Page, seo,
            [("content", "Indhold", [b.Prop(SiteSchema.Props.Blocks, "Blokke", pageBlocks)])]);
        page.AddContentType(navigation);
        await _contentTypeService.UpdateAsync(page, Constants.Security.SuperUserKey);
        await b.SetAllowedChildrenAsync(page, page);

        // A folder, not a page: no template, so it has no address and is never in a menu. The pages
        // in it are ordinary pages, linked in the footer with a short address (FooterLinks).
        var footerLinks = await b.CreateAsync(
            SiteSchema.DocTypes.FooterLinks, "Footer-links", false, null, null, [], page);

        var notFound = await b.CreateAsync(
            SiteSchema.DocTypes.NotFoundPage, "Siden findes ikke", false,
            SiteSchema.DocTypes.NotFoundPage, seo,
            [("content", "Indhold", [b.Prop(SiteSchema.Props.Blocks, "Blokke", pageBlocks)])]);

        PropertyType[] statistics =
        [
            b.Prop(SettingsAliases.GoogleTagId, "Google Analytics- eller Tag Manager-ID", t.Text,
                description: "Fx G-AB12CD34EF (Analytics) eller GTM-AB12CD3 (Tag Manager). Tom = ingen statistik endnu (cookie-banneret vises altid)."),
            b.Prop(SettingsAliases.ConsentText, "Tekst i cookie-banneret", t.Textarea,
                description: "Tom = en kort standardtekst. Knapperne \"Afvis\" og \"Accepter statistik\" er altid med."),
        ];

        var allowIndexing = b.Prop(SettingsAliases.AllowIndexing, "Vis sitet i Google og AI", t.YesNo,
            description: "Slå til, når sitet ligger på det rigtige domæne. Fra = søgemaskiner og AI holdes ude (til test-adresser).");

        // Five picks; every other shade (lines, hover, the top bar, the dark surfaces) is mixed from
        // them in ColorPalette, so the editor never has to keep twenty colours in step by hand.
        PropertyType[] colors =
        [
            b.Prop(SettingsAliases.ColorBackground, "Kort og hvide flader", t.Color,
                description: "Kortene og de hvide flader. Hold den lys. Tom = hvid."),
            b.Prop(SettingsAliases.ColorText, "Tekst", t.Color,
                description: "Overskrifter, brødtekst og de mørke knapper. Den mørke top og footeren blandes ud fra den. Er den for lys til at kunne læses, gøres den automatisk mørkere."),
            b.Prop(SettingsAliases.ColorAccent, "Lys accentfarve", t.Color,
                description: "\"Book et møde\"-knappen, de fremhævede ord og mærkerne på den mørke top. Der står mørk tekst på, så vælg en lys farve."),
            b.Prop(SettingsAliases.ColorSurface, "Lys flade", t.Color,
                description: "Den lyse flade, som alle sidens blokke står på. Tom = den lyse grågrønne."),
            b.Prop(SettingsAliases.ColorLink, "Links og fremhævet tekst", t.Color,
                description: "Links, prikker og de fremhævede ord på den lyse flade. Er den for lys til at kunne læses, gøres den automatisk mørkere."),
        ];

        var headerButton = b.Prop(SettingsAliases.HeaderButton, "Knap i menuen", t.Link,
            description: "Den runde knap yderst til højre i menuen, fx \"Book et møde\" til siden Kontakt. Linkets navn er knappens tekst. Tom = ingen knap.");

        var home = await b.CreateAsync(
            SiteSchema.DocTypes.Home, "Forside", true, SiteSchema.DocTypes.Home, seo,
            [
                ("content", "Indhold", [b.Prop(SiteSchema.Props.Blocks, "Blokke", pageBlocks)]),

                // The settings are split across tabs rather than stacked in one list: twenty-two
                // fields on one page meant scrolling past all of them to reach anything.
                ("contact", "Kontakt",
                [
                    b.Prop(SettingsAliases.Phone, "Telefon", t.Text),
                    b.Prop(SettingsAliases.Email, "E-mail", t.Text),
                    b.Prop(SettingsAliases.Address, "Adresse", t.Text),
                    b.Prop(SettingsAliases.PostalCode, "Postnummer", t.Text),
                    b.Prop(SettingsAliases.City, "By", t.Text),
                    b.Prop(SettingsAliases.Latitude, "Breddegrad (fx 55.4033)", t.Text,
                        description: "Kopieres fra Google Maps. Bruges kun af det Google og AI læser."),
                    b.Prop(SettingsAliases.Longitude, "Længdegrad (fx 11.3550)", t.Text),
                ]),

                ("company", "Virksomheden",
                [
                    b.Prop(SettingsAliases.SiteName, "Sitets navn", t.Text),
                    b.Prop(SettingsAliases.LegalName, "Juridisk navn", t.Text),
                    b.Prop(SettingsAliases.SiteDescription, "Kort beskrivelse af virksomheden", t.Textarea,
                        description: "Står i footeren og i det AI læser om virksomheden."),
                    b.Prop(SettingsAliases.Cvr, "CVR-nummer", t.Text,
                        description: "Vises i footeren. Er feltet tomt, skrives der intet CVR."),
                    b.Prop(SettingsAliases.InstagramUrl, "Instagram-URL", t.Text),
                    b.Prop(SettingsAliases.InstagramHandle, "Instagram-navn (@…)", t.Text),
                    b.Prop(SettingsAliases.FacebookUrl, "Facebook-URL", t.Text),
                    b.Prop(SettingsAliases.PrivacyPage, "Privatlivspolitik", t.ContentPicker,
                        description: "Nemmere: opret siden i mappen Footer-links, så kommer den selv i footeren. Vælg den kun her, hvis den ligger et andet sted."),
                    b.Prop(SettingsAliases.CookiePage, "Cookiepolitik", t.ContentPicker),
                ]),

                ("appearance", "Udseende",
                [
                    .. colors,
                    headerButton,
                    b.Prop(SettingsAliases.TitleTemplate, "Titelskabelon, fx \"{0} · JE Innovation\"", t.Text,
                        description: "{0} erstattes af sidens navn. Bruges på alle sider, der ikke selv har en titel."),
                    b.Prop(SettingsAliases.DefaultShareImage, "Standard delebillede", t.Image,
                        description: "Bruges når en side hverken har sit eget delebillede eller et billede på siden."),
                ]),

                ("statistics", "Statistik og cookies", statistics),

                ("indexing", "Google og AI", [allowIndexing]),
            ],
            page, notFound);

        // Footer-links came after the first release; an install that already booted may place it here.
        await b.AllowChildAsync(home, footerLinks);

        // Going live is a checkbox, not a redeploy; an install that booted before it gets it here.
        await b.EnsureTabAsync(home, "indexing", "Google og AI", [allowIndexing]);

        // The tab came after the first release; an install that already booted gets it here.
        await b.EnsureTabAsync(home, "statistics", "Statistik og cookies", statistics);

        // The colour pickers replaced the dropdown of four seasonal schemes. When they are new to
        // this install they are filled with the Skovgrøn colours, so the site keeps its look and every
        // picker opens on the colour the site shows today. They head the "Udseende" tab - an
        // install that first got them on a "Farver" tab of their own has them moved there.
        _colorsAdded = home.PropertyTypeExists(SettingsAliases.ColorBackground) is false;
        await b.EnsureTabAsync(home, "appearance", "Udseende", colors);
        await b.RemovePropertiesAsync(home, SiteSchema.Props.ColorScheme);
        await b.PlaceFirstInTabAsync(home, "appearance", colors.Select(c => c.Alias).ToArray());

        // The colours were re-captioned for the JE Innovation design, and the menu button came with it.
        await b.SyncPropertiesAsync(home, colors);
        await b.EnsureTabAsync(home, "appearance", "Udseende", [headerButton]);

        await EnsureInquiryTypesAsync(b, home);
    }

    /// <summary>
    ///     "Henvendelser" and "Henvendelse": where the contact form saves what it receives. No template
    ///     (no address, no page), never published (InquiryPublishingGuard), and every field a label, so
    ///     what the visitor wrote cannot be edited by mistake. The folder is a collection, so a hundred
    ///     henvendelser are a list, not a hundred tree nodes.
    /// </summary>
    private async Task EnsureInquiryTypesAsync(DocTypeBuilder b, IContentType home)
    {
        var label = await b.DataTypeAsync(Constants.DataTypes.Guids.LabelStringGuid);
        var labelDate = await b.DataTypeAsync(Constants.DataTypes.Guids.LabelDateTimeGuid);

        // Umbraco's own labels store at most 512 characters; the message may be up to 4,000.
        var labelText = await b.EnsureDataTypeFromEditorAsync(
            SiteSchema.DataTypeNames.LongLabel,
            Constants.PropertyEditors.Aliases.Label,
            "Umb.PropertyEditorUi.Label",
            new Dictionary<string, object> { [Constants.PropertyEditors.ConfigurationKeys.DataValueType] = ValueTypes.Text });

        var inquiry = await b.CreateAsync(
            SiteSchema.DocTypes.Inquiry, "Henvendelse", false, null, null,
            [
                ("inquiry", "Henvendelse",
                [
                    b.Prop(SiteSchema.InquiryProps.ReceivedAt, "Modtaget", labelDate,
                        description: "Dansk tid. Henvendelsen er sendt fra kontaktformularen og kan ikke rettes eller udgives."),
                    b.Prop(SiteSchema.InquiryProps.Name, "Navn", label),
                    b.Prop(SiteSchema.InquiryProps.Company, "Virksomhed", label),
                    b.Prop(SiteSchema.InquiryProps.Email, "E-mail", label),
                    b.Prop(SiteSchema.InquiryProps.Phone, "Telefon", label),
                    b.Prop(SiteSchema.InquiryProps.Message, "Hvad skal jeres nye website kunne?", labelText),
                ]),
            ]);

        var folder = await b.CreateAsync(
            SiteSchema.DocTypes.Inquiries, "Henvendelser", false, null, null, [], inquiry);

        await b.SetIconAsync(inquiry, "icon-message");
        await b.SetIconAsync(folder, "icon-inbox");
        await b.SetListViewAsync(folder, Constants.DataTypes.Guids.ListViewContentGuid);
        await b.AllowChildAsync(home, folder);
    }

    // =====================================================================================
    //  Skeleton nodes
    // =====================================================================================

    /// <summary>
    ///     Recreates the nodes that configuration or code points at by key: the 404 page, the
    ///     Footer-links folder and the Henvendelser folder. All are no-ops once they exist.
    /// </summary>
    private void EnsureSkeletonNodes()
    {
        var home = _contentService.GetRootContent()
            .FirstOrDefault(c => c.ContentType.Alias == SiteSchema.DocTypes.Home);

        if (home is null)
        {
            // A brand-new install with no uSync snapshot yet: nothing to hang the skeleton on.
            return;
        }

        if (_colorsAdded && home.GetValue(SettingsAliases.ColorBackground) is null)
        {
            home.SetValue(SettingsAliases.ColorBackground, ColorPalette.Forest.Background);
            home.SetValue(SettingsAliases.ColorText, ColorPalette.Forest.Text);
            home.SetValue(SettingsAliases.ColorAccent, ColorPalette.Forest.Accent);
            home.SetValue(SettingsAliases.ColorSurface, ColorPalette.Forest.Surface);
            home.SetValue(SettingsAliases.ColorLink, ColorPalette.Forest.Link);
            _contentService.Save(home);
            _contentService.Publish(home, ["*"]);
            _logger.LogInformation("Filled the colour pickers with the Skovgrøn colours.");
        }

        if (_contentService.GetById(SiteSeedKeys.NotFoundNode) is null)
        {
            var notFound = _contentService.Create("Siden findes ikke", home.Key, SiteSchema.DocTypes.NotFoundPage);
            notFound.Key = SiteSeedKeys.NotFoundNode;
            _contentService.Save(notFound);
            _contentService.Publish(notFound, ["*"]);
            _logger.LogInformation("Seeded the 404 node.");
        }

        var homeChildren = _contentService.GetPagedChildren(home.Id, 0, 100, out _).ToArray();

        // Created once. Nothing already on the site is touched: no page is moved into it; only the
        // cookie and privacy policy below is written with it.
        if (_contentService.GetById(SiteSeedKeys.FooterLinksFolder) is null
            && homeChildren.Any(c => c.ContentType.Alias == SiteSchema.DocTypes.FooterLinks) is false)
        {
            var folder = _contentService.Create("Footer-links", home.Key, SiteSchema.DocTypes.FooterLinks);
            folder.Key = SiteSeedKeys.FooterLinksFolder;
            _contentService.Save(folder);
            _contentService.Publish(folder, ["*"]);
            _logger.LogInformation("Seeded the Footer-links folder.");

            // Written together with the folder and never again, so a policy the editor edits or
            // deletes stays the way it was left.
            new PolicyPage(_contentService, _contentTypeService, _jsonSerializer).Create(home, folder);
            _logger.LogInformation("Seeded the cookie and privacy policy page.");
        }

        // Unpublished, and kept that way: what the contact form receives is for the backoffice only.
        _inquiryStore.EnsureFolder();

        // Once: one page per service under Ydelser, and the Ydelser cards linked to them.
        var servicePages = new ServicePages(_contentService, _contentTypeService, _mediaService, _keyValueService, _jsonSerializer, _logger);
        servicePages.Ensure(home);
        servicePages.RemoveOtherServices();
        servicePages.RewriteReviewedPages();

        // Once: ChaiChai Studio is no longer a reference.
        new DroppedReference(_contentService, _keyValueService, _logger).RemoveOnce(home);

        // Once: each case on Referencer becomes its own page, and Referencer shows them as cards.
        new ReferencePages(_contentService, _contentTypeService, _keyValueService, _logger).SplitOnce(home);
    }

    // =====================================================================================
    //  Media files
    // =====================================================================================

    /// <summary>
    ///     Restores the shipped images and the hero video into the media library when it is empty.
    ///     The media *nodes* come from uSync; this puts the files back after a media volume is lost.
    /// </summary>
    private void EnsureSeedMediaFiles()
    {
        var assetsPath = Path.Combine(_hostEnvironment.ContentRootPath, SeedAssetsFolder);
        if (Directory.Exists(assetsPath) is false)
        {
            return;
        }

        var folder = _mediaService.GetRootMedia()
            .FirstOrDefault(m => string.Equals(m.Name, MediaFolderName, StringComparison.Ordinal));

        if (folder is null)
        {
            folder = _mediaService.CreateMedia(MediaFolderName, Constants.System.Root, Constants.Conventions.MediaTypes.Folder);
            _mediaService.Save(folder);
            _logger.LogInformation("Created the media folder '{Folder}'.", MediaFolderName);
        }

        var existing = _mediaService.GetPagedChildren(folder.Id, 0, 500, out _)
            .Where(m => m.Name is not null)
            .ToDictionary(m => m.Name!, m => m, StringComparer.OrdinalIgnoreCase);

        var assets = Directory
            .EnumerateFiles(assetsPath, "*.*", SearchOption.AllDirectories)
            .ToDictionary(Path.GetFileNameWithoutExtension, file => file, StringComparer.OrdinalIgnoreCase);

        var restored = 0;
        var created = 0;

        // ---- nodes that exist but whose file is gone ------------------------------------
        // uSync restores media NODES, so a fresh install has every node and an empty media
        // folder. The node already knows the path its file belongs at, so the bytes are written
        // straight to that path: no database write, so no lock contention with uSync's own
        // startup import - and the URLs already baked into the published pages keep working.
        // Re-saving the node instead would mint a NEW path and leave every page pointing at the
        // old one.
        foreach ((string name, IMedia node) in existing)
        {
            if (assets.TryGetValue(name, out var asset) is false || FilePath(node) is not { } path)
            {
                continue;
            }

            if (_mediaFileManager.FileSystem.FileExists(path))
            {
                continue;
            }

            try
            {
                using var stream = System.IO.File.OpenRead(asset);
                _mediaFileManager.FileSystem.AddFile(path, stream, overrideIfExists: true);
                restored++;
            }
            catch (Exception ex)
            {
                // One unwritable file must not stop the rest, or the whole library stays broken.
                _logger.LogWarning(ex, "Could not restore the media file for '{Name}'.", name);
            }
        }

        // ---- assets with no node at all -------------------------------------------------
        foreach ((string name, string asset) in assets.Where(a => existing.ContainsKey(a.Key) is false))
        {
            var mediaType = Path.GetExtension(asset).ToLowerInvariant() switch
            {
                ".mp4" or ".webm" or ".mov" => Constants.Conventions.MediaTypes.VideoAlias,
                _ => Constants.Conventions.MediaTypes.Image,
            };

            var node = _mediaService.CreateMedia(name, folder.Id, mediaType);
            using var stream = System.IO.File.OpenRead(asset);
            node.SetValue(
                _mediaFileManager,
                _mediaUrlGenerators,
                _shortStringHelper,
                _contentTypeBaseServiceProvider,
                Constants.Conventions.Media.File,
                Path.GetFileName(asset),
                stream);
            _mediaService.Save(node);
            created++;
        }

        if (restored > 0 || created > 0)
        {
            _logger.LogInformation(
                "Media: restored {Restored} file(s) onto existing nodes, created {Created} new node(s).",
                restored,
                created);
        }
    }

    /// <summary>
    ///     The path a media node's file belongs at, or null when the node carries none. The stored
    ///     value is either the path itself or the image cropper's JSON wrapper.
    /// </summary>
    /// <summary>
    ///     Shipped images that were replaced after the site went live, each with the key that marks the
    ///     swap as done. <see cref="EnsureSeedMediaFiles" /> only writes a file that is missing, so a
    ///     new shipped file never reaches a node that already has one - this writes it once.
    /// </summary>
    private static readonly (string Name, string DoneKey)[] ReplacedSeedMedia =
    [
        // The front page's hero is a video, so its screenshot looked pixelated; the Ydelser page instead.
        ("stina-hair-studio", "JeInnovation.Seed.Media.stina-hair-studio.kontakt"),
    ];

    private void ReplaceMediaFilesOnce()
    {
        var folder = _mediaService.GetRootMedia()
            .FirstOrDefault(m => string.Equals(m.Name, MediaFolderName, StringComparison.Ordinal));
        if (folder is null)
        {
            return;
        }

        var assetsPath = Path.Combine(_hostEnvironment.ContentRootPath, SeedAssetsFolder);
        foreach (var (name, doneKey) in ReplacedSeedMedia)
        {
            if (_keyValueService.GetValue(doneKey) is not null)
            {
                continue;
            }

            var node = _mediaService.GetPagedChildren(folder.Id, 0, 500, out _)
                .FirstOrDefault(m => string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase));
            var asset = Directory.Exists(assetsPath)
                ? Directory.EnumerateFiles(assetsPath, name + ".*").FirstOrDefault()
                : null;
            if (node is null || asset is null || FilePath(node) is not { } path)
            {
                continue;
            }

            try
            {
                // Written over the node's own path, so every page keeps its URL; saving the node then
                // moves its update date, which is the ?v= in those URLs, so no resized copy of the
                // old file is served from the image cache.
                using (var stream = System.IO.File.OpenRead(asset))
                {
                    _mediaFileManager.FileSystem.AddFile(path, stream, overrideIfExists: true);
                }

                node.SetValue(Constants.Conventions.Media.Bytes, new FileInfo(asset).Length.ToString(System.Globalization.CultureInfo.InvariantCulture));
                _mediaService.Save(node);
                _keyValueService.SetValue(doneKey, DateTime.UtcNow.ToString("O"));
                _logger.LogInformation("Replaced the media file for '{Name}' with the shipped one.", name);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not replace the media file for '{Name}'.", name);
            }
        }
    }

    private static string? FilePath(IMedia media)
    {
        var value = media.GetValue<string>(Constants.Conventions.Media.File);

        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (value.StartsWith('{') is false)
        {
            return value;
        }

        try
        {
            var src = System.Text.Json.JsonDocument.Parse(value).RootElement;

            return src.TryGetProperty("src", out var path) ? path.GetString() : null;
        }
        catch (System.Text.Json.JsonException)
        {
            // Malformed value: treat it as "no file", never as a reason to abort the whole restore.
            return null;
        }
    }


    // =====================================================================================

    /// <summary>The data types the schema is built from, resolved once.</summary>
    private sealed record DataTypes(
        IDataType Text,
        IDataType Textarea,
        IDataType RichText,
        IDataType YesNo,
        IDataType Date,
        IDataType Number,
        IDataType Image,
        IDataType Images,
        IDataType Media,
        IDataType MediaMultiple,
        IDataType ContentPicker,
        IDataType Link,
        IDataType Color,
        IDataType HeadingLevel,
        IDataType Background,
        IDataType HeroMedia,
        IDataType HeroHeight,
        IDataType ImagePosition,
        IDataType ButtonStyle,
        IDataType GalleryVariant,
        IDataType CtaStyle,
        IDataType Illustration,
        IDataType CardLayout,
        IDataType TimelineLayout,
        IDataType SideLinks,
        IDataType SeoTitle,
        IDataType SeoDescription);

    /// <summary>The block lists over the row element types.</summary>
    private sealed record RowTypes(
        IDataType Buttons,
        IDataType Bullets,
        IDataType Cards,
        IDataType Reviews,
        IDataType Gallery,
        IDataType Timeline,
        IDataType Values,
        IDataType Faq,
        IDataType Anchors,
        IDataType Facts,
        IDataType Prices);
}
