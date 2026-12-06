using JeInnovation.Web.Site;
using JeInnovation.Web.Site.Contact;
using JeInnovation.Web.Site.Seeding;
using JeInnovation.Web.Site.Seo;

namespace JeInnovation.Tests;

/// <summary>
///     The contact form on Kontakt saves each henvendelse as an unpublished node in the backoffice.
///     These are its rules: what a valid form is and what the visitor is told when it is not, the
///     honeypot, the rate limit - and that nothing a visitor wrote can ever surface on the site.
/// </summary>
public class InquiryTests
{
    private static InquiryForm Valid() => new()
    {
        Name = "Anna Jensen",
        Company = "Firma ApS",
        Email = "anna@firma.dk",
        Phone = "+45 12 34 56 78",
        Message = "Et nyt website med booking.",
    };

    private static IReadOnlyDictionary<string, string> Errors(InquiryForm form) => InquiryRules.Validate(form.Cleaned());

    // ---- validation -----------------------------------------------------------------------

    [Fact]
    public void AFilledInFormIsValid() => Assert.Empty(Errors(Valid()));

    [Fact]
    public void CompanyAndPhoneAreOptional()
    {
        var form = Valid();
        form.Company = null;
        form.Phone = "   ";

        Assert.Empty(Errors(form));
    }

    [Theory]
    [InlineData(nameof(InquiryForm.Name), "Skriv jeres navn.")]
    [InlineData(nameof(InquiryForm.Email), "Skriv jeres e-mail, så vi kan svare jer.")]
    [InlineData(nameof(InquiryForm.Message), "Fortæl kort, hvad jeres nye website skal kunne.")]
    public void ARequiredFieldLeftBlankIsExplainedInDanish(string field, string message)
    {
        var form = Valid();
        typeof(InquiryForm).GetProperty(field)!.SetValue(form, "  \t ");

        var errors = Errors(form);

        Assert.Equal(message, errors[field]);
        Assert.Single(errors);
    }

    [Theory]
    [InlineData("anna")]
    [InlineData("anna@firma")]
    [InlineData("anna@@firma.dk")]
    [InlineData("anna @firma.dk")]
    [InlineData("Anna <anna@firma.dk>")]
    [InlineData("anna@firma.dk, bo@firma.dk")]
    [InlineData("@firma.dk")]
    [InlineData("anna@.dk")]
    public void AnAddressThatCannotBeAnsweredIsRejected(string email)
    {
        var form = Valid();
        form.Email = email;

        Assert.Equal("E-mailadressen ser ikke rigtig ud. Tjek den gerne en ekstra gang.", Errors(form)[nameof(InquiryForm.Email)]);
    }

    [Theory]
    [InlineData("12345678")]
    [InlineData("+45 12 34 56 78")]
    [InlineData("(+45) 12-34-56-78")]
    public void APhoneNumberInTheUsualDanishShapesIsAccepted(string phone)
    {
        var form = Valid();
        form.Phone = phone;

        Assert.Empty(Errors(form));
    }

    [Theory]
    [InlineData("ring mig op")]
    [InlineData("1234")]
    [InlineData("12 34 +56 78")]
    public void APhoneNumberThatIsNotOneIsRejected(string phone)
    {
        var form = Valid();
        form.Phone = phone;

        Assert.Contains(nameof(InquiryForm.Phone), Errors(form).Keys);
    }

    [Theory]
    [InlineData(nameof(InquiryForm.Name), InquiryRules.NameMax)]
    [InlineData(nameof(InquiryForm.Company), InquiryRules.CompanyMax)]
    [InlineData(nameof(InquiryForm.Message), InquiryRules.MessageMax)]
    public void EveryFieldHasALengthLimitThatIsEnforcedOnTheServer(string field, int max)
    {
        var atLimit = Valid();
        typeof(InquiryForm).GetProperty(field)!.SetValue(atLimit, new string('a', max));
        Assert.Empty(Errors(atLimit));

        var over = Valid();
        typeof(InquiryForm).GetProperty(field)!.SetValue(over, new string('a', max + 1));
        Assert.Contains("højst", Errors(over)[field], StringComparison.Ordinal);
    }

    [Fact]
    public void TooLongAnEmailOrPhoneIsRejected()
    {
        var form = Valid();
        form.Email = new string('a', InquiryRules.EmailMax) + "@firma.dk";
        form.Phone = new string('1', InquiryRules.PhoneMax + 1);

        var errors = Errors(form);

        Assert.Contains(nameof(InquiryForm.Email), errors.Keys);
        Assert.Contains(nameof(InquiryForm.Phone), errors.Keys);
    }

    [Fact]
    public void TheMessageLimitIsWrittenTheDanishWay() =>
        Assert.StartsWith("Beskeden må højst være 4.000 tegn",
            InquiryRules.Validate(new InquiryForm { Name = "A", Email = "a@b.dk", Message = new string('a', 4001) })[nameof(InquiryForm.Message)],
            StringComparison.Ordinal);

    [Fact]
    public void FieldsAreTrimmedAndStrippedOfControlCharacters()
    {
        var form = new InquiryForm
        {
            Name = "  Anna\u0000 Jensen\r\n",
            Message = "Linje 1\r\nLinje 2\u0007",
            Company = "   ",
        }.Cleaned();

        Assert.Equal("Anna Jensen", form.Name);
        Assert.Equal("Linje 1\nLinje 2", form.Message);
        Assert.Null(form.Company);
    }

    [Fact]
    public void ASingleLineFieldCannotCarryALineBreak() =>
        Assert.Equal("Anna Jensen", new InquiryForm { Name = "Anna\nJensen" }.Cleaned().Name);

    // ---- the honeypot ---------------------------------------------------------------------

    [Fact]
    public void AnEmptyHoneypotIsAPerson() => Assert.False(InquiryRules.IsBot(Valid().Cleaned()));

    [Fact]
    public void AFilledInHoneypotIsABot()
    {
        var form = Valid();
        form.Website = "https://spam.example";

        Assert.True(InquiryRules.IsBot(form.Cleaned()));
    }

    [Fact]
    public void ABotIsThankedBeforeAnythingIsValidatedLimitedOrSaved()
    {
        // The bot gets the same 303 as a person, so it learns nothing - and the honeypot check comes
        // first, so a bot neither uses up a visitor's rate limit nor reaches the store.
        var controller = File.ReadAllText(RepoPath.Combine("src/JeInnovation.Web/Site/Contact/InquirySurfaceController.cs"));

        var bot = controller.IndexOf("InquiryRules.IsBot(form)", StringComparison.Ordinal);
        Assert.True(bot > 0);
        Assert.True(bot < controller.IndexOf("InquiryRules.Validate(form)", StringComparison.Ordinal));
        Assert.True(bot < controller.IndexOf("rateLimiter.TryAcquire", StringComparison.Ordinal));
        Assert.True(bot < controller.IndexOf("store.Save", StringComparison.Ordinal));
    }

    [Fact]
    public void TheHoneypotIsHiddenFromPeopleButNotFromTheMarkup()
    {
        var view = File.ReadAllText(RepoPath.Combine("src/JeInnovation.Web/Views/Partials/_ContactForm.cshtml"));

        Assert.Contains("name=\"@nameof(InquiryForm.Website)\"", view, StringComparison.Ordinal);
        Assert.Contains("class=\"inquiry__trap\" aria-hidden=\"true\"", view, StringComparison.Ordinal);
        Assert.Contains("tabindex=\"-1\"", view, StringComparison.Ordinal);
    }

    // ---- the endpoint ---------------------------------------------------------------------

    [Fact]
    public void TheEndpointChecksTheAntiforgeryTokenAndOnlyAcceptsPost()
    {
        var controller = File.ReadAllText(RepoPath.Combine("src/JeInnovation.Web/Site/Contact/InquirySurfaceController.cs"));

        Assert.Contains("[HttpPost]\n    [ValidateAntiForgeryToken]", controller.Replace("\r\n", "\n"), StringComparison.Ordinal);
    }

    [Fact]
    public void TheFormPostsThroughUmbracosFormRouting()
    {
        // BeginUmbracoForm writes the encrypted route field and the antiforgery token.
        var view = File.ReadAllText(RepoPath.Combine("src/JeInnovation.Web/Views/Partials/_ContactForm.cshtml"));

        Assert.Contains("Html.BeginUmbracoForm<InquirySurfaceController>(nameof(InquirySurfaceController.Submit)", view, StringComparison.Ordinal);
    }

    [Fact]
    public void TheFormLinksThePrivacyPolicy()
    {
        var view = File.ReadAllText(RepoPath.Combine("src/JeInnovation.Web/Views/Partials/_ContactForm.cshtml"));

        Assert.Contains("settings.PrivacyInfoPage", view, StringComparison.Ordinal);
        Assert.Contains("<a href=\"@privacy.Url()\">privatlivspolitik</a>", view, StringComparison.Ordinal);
    }

    // ---- the rate limit -------------------------------------------------------------------

    [Fact]
    public void OneAddressIsStoppedAfterItsPermits()
    {
        using var limiter = new InquiryRateLimiter(permits: 3, TimeSpan.FromHours(1));

        Assert.All(Enumerable.Range(0, 3), _ => Assert.True(limiter.TryAcquire("10.0.0.1")));
        Assert.False(limiter.TryAcquire("10.0.0.1"));
    }

    [Fact]
    public void AnotherAddressIsNotStoppedByTheFirst()
    {
        using var limiter = new InquiryRateLimiter(permits: 1, TimeSpan.FromHours(1));

        Assert.True(limiter.TryAcquire("10.0.0.1"));
        Assert.False(limiter.TryAcquire("10.0.0.1"));
        Assert.True(limiter.TryAcquire("10.0.0.2"));
    }

    [Fact]
    public void AMissingAddressIsStillLimited()
    {
        using var limiter = new InquiryRateLimiter(permits: 1, TimeSpan.FromHours(1));

        Assert.True(limiter.TryAcquire(null));
        Assert.False(limiter.TryAcquire(""));
    }

    [Fact]
    public void TheDefaultIsGenerousForAPersonAndStingyForAScript()
    {
        Assert.Equal(5, InquiryRateLimiter.DefaultPermits);
        Assert.Equal(TimeSpan.FromMinutes(15), InquiryRateLimiter.DefaultWindow);
    }

    // ---- what is saved --------------------------------------------------------------------

    [Fact]
    public void TheNodeIsNamedByWhenAndWho()
    {
        var received = new DateTime(2026, 12, 6, 14, 3, 0);

        Assert.Equal("2026-12-06 14:03 · Anna Jensen, Firma ApS", InquiryStore.NodeName(Valid(), received));
        Assert.Equal("2026-12-06 14:03 · Bo", InquiryStore.NodeName(new InquiryForm { Name = "Bo" }, received));
    }

    [Fact]
    public void TheNodeNameFitsUmbracosLimit() =>
        Assert.True(InquiryStore.NodeName(new InquiryForm { Name = new string('a', 100), Company = new string('b', 150) }, DateTime.Now).Length <= 200);

    [Fact]
    public void NoIpAddressIsWrittenToTheNode()
    {
        var store = File.ReadAllText(RepoPath.Combine("src/JeInnovation.Web/Site/Contact/InquiryStore.cs"));

        Assert.DoesNotContain("RemoteIpAddress", store, StringComparison.Ordinal);
        Assert.Equal(6, typeof(SiteSchema.InquiryProps).GetFields().Length);
    }

    // ---- never on the site ----------------------------------------------------------------

    public static TheoryData<string> PrivateTypes() => new(SiteSchema.PrivateDocTypes);

    [Theory]
    [MemberData(nameof(PrivateTypes))]
    public void APrivateNodeIsNeverInTheMenu(string alias) =>
        Assert.False(SiteNavigation.ShowsInMenu(alias, hideFromNavigation: false, isVisible: true));

    [Theory]
    [MemberData(nameof(PrivateTypes))]
    public void APrivateNodeIsNeverInLlmsTxt(string alias) =>
        Assert.False(AiDiscovery.IsListedInLlmsTxt(alias));

    [Fact]
    public void BothTheFolderAndTheInquiryArePrivate() =>
        Assert.Equal([SiteSchema.DocTypes.Inquiries, SiteSchema.DocTypes.Inquiry], SiteSchema.PrivateDocTypes);

    [Fact]
    public void OrdinaryPagesStayInLlmsTxt() =>
        Assert.True(AiDiscovery.IsListedInLlmsTxt(SiteSchema.DocTypes.Page));

    [Fact]
    public void AnInquiryIsNeverInTheSitemapEvenIfItWerePublishedWithAPage()
    {
        var when = new DateTime(2026, 12, 6, 10, 0, 0, DateTimeKind.Utc);
        Sitemap.Page P(string path, string docType, params Sitemap.Page[] children)
            => new(docType, path, HasTemplate: true, HideFromSearch: false, HideFromNavigation: false, IsVisible: true, when, children);

        var home = P("/", SiteSchema.DocTypes.Home,
            P("/kontakt/", SiteSchema.DocTypes.Page,
                P("/kontakt/forkert-placeret/", SiteSchema.DocTypes.Inquiry)),
            P("/henvendelser/", SiteSchema.DocTypes.Inquiries,
                P("/henvendelser/anna/", SiteSchema.DocTypes.Inquiry)));

        Assert.Equal(["/", "/kontakt/"], Sitemap.Entries(home).Select(e => e.Path));
    }

    [Fact]
    public void TheEditorCannotPublishAnInquiry()
    {
        var composer = File.ReadAllText(RepoPath.Combine("src/JeInnovation.Web/Site/Contact/InquiryComposer.cs"));

        Assert.Contains("AddNotificationHandler<ContentPublishingNotification, InquiryPublishingGuard>", composer, StringComparison.Ordinal);
        Assert.Contains("SiteSchema.PrivateDocTypes.Contains", composer, StringComparison.Ordinal);
    }

    [Fact]
    public void AnInquiryIsNeverWrittenToTheUSyncFolder()
    {
        // uSync exports every save to disk, and from there a snapshot can reach git.
        var composer = File.ReadAllText(RepoPath.Combine("src/JeInnovation.Web/Site/Contact/InquiryComposer.cs"));

        Assert.Contains("AddNotificationHandler<uSyncExportingItemNotification<IContent>, InquiryExportGuard>", composer, StringComparison.Ordinal);
    }

    [Fact]
    public void TheSeederCreatesTheFolderUnpublished()
    {
        var store = File.ReadAllText(RepoPath.Combine("src/JeInnovation.Web/Site/Contact/InquiryStore.cs"));
        var seeder = File.ReadAllText(RepoPath.Combine("src/JeInnovation.Web/Site/Seeding/SiteSeedHandler.cs"));

        Assert.Contains("_inquiryStore.EnsureFolder()", seeder, StringComparison.Ordinal);
        Assert.Contains("folder.Key = key;", store, StringComparison.Ordinal);
        Assert.DoesNotContain("contentService.Publish", store, StringComparison.Ordinal);
    }
}
