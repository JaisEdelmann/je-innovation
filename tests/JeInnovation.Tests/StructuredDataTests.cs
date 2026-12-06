using System.Text.Json;
using JeInnovation.Web.Site.Seo;

namespace JeInnovation.Tests;

/// <summary>
///     The machine-readable layer is built from the content, so nothing is maintained twice. These
///     tests parse the output rather than comparing strings: what matters is that a crawler reading
///     the JSON finds the right types and the right facts, and that a blank field is absent rather
///     than present and empty.
/// </summary>
public class StructuredDataTests
{
    private static CompanyFacts Facts(
        string? phone = "+45 12 34 56 78",
        string? street = "Vejnavn 1",
        decimal? latitude = 55.4033m,
        decimal? longitude = 11.3550m)
        => new(
            Name: "JE Innovation",
            LegalName: "JE Innovation ApS",
            Description: "Webbureau der bygger hjemmesider i Umbraco.",
            Url: "https://jeinnovation.dk/",
            Phone: phone,
            Email: "info@jeinnovation.dk",
            Street: street,
            PostalCode: "1234",
            City: "By",
            Latitude: latitude,
            Longitude: longitude,
            ImageUrl: "https://jeinnovation.dk/media/share.jpg",
            SocialUrls: ["https://instagram.com/jeinnovation"]);

    private static JsonElement Parse(string json) => JsonDocument.Parse(json).RootElement.Clone();

    // ---- ProfessionalService --------------------------------------------------------------

    [Fact]
    public void ProfessionalServiceCarriesTypeAndAddress()
    {
        var company = Parse(StructuredData.ProfessionalService(Facts()));

        Assert.Equal("ProfessionalService", company.GetProperty("@type").GetString());
        Assert.Equal("https://schema.org", company.GetProperty("@context").GetString());
        Assert.Equal("JE Innovation", company.GetProperty("name").GetString());
        Assert.Equal("+45 12 34 56 78", company.GetProperty("telephone").GetString());
        Assert.Equal("info@jeinnovation.dk", company.GetProperty("email").GetString());

        var address = company.GetProperty("address");
        Assert.Equal("PostalAddress", address.GetProperty("@type").GetString());
        Assert.Equal("Vejnavn 1", address.GetProperty("streetAddress").GetString());
        Assert.Equal("1234", address.GetProperty("postalCode").GetString());
        Assert.Equal("By", address.GetProperty("addressLocality").GetString());
        Assert.Equal("DK", address.GetProperty("addressCountry").GetString());

        var geo = company.GetProperty("geo");
        Assert.Equal("GeoCoordinates", geo.GetProperty("@type").GetString());
        Assert.Equal(55.4033m, geo.GetProperty("latitude").GetDecimal());
    }

    [Fact]
    public void ProfessionalServiceClaimsNoOpeningHoursOrBooking()
    {
        var company = Parse(StructuredData.ProfessionalService(Facts()));

        Assert.False(company.TryGetProperty("openingHoursSpecification", out _));
        Assert.False(company.TryGetProperty("potentialAction", out _));
    }

    [Fact]
    public void BlankFactsAreOmittedNotEmitted()
    {
        // A fresh install where the customer has filled in nothing.
        var company = Parse(StructuredData.ProfessionalService(
            Facts(phone: null, street: null, latitude: null, longitude: null)));

        Assert.False(company.TryGetProperty("telephone", out _));
        Assert.False(company.TryGetProperty("geo", out _));
        Assert.False(company.GetProperty("address").TryGetProperty("streetAddress", out _));
        Assert.Equal("JE Innovation", company.GetProperty("name").GetString());
    }

    [Fact]
    public void OneCoordinateOnItsOwnIsNotAPosition()
    {
        var company = Parse(StructuredData.ProfessionalService(Facts(longitude: null)));

        Assert.False(company.TryGetProperty("geo", out _));
    }

    [Fact]
    public void SocialProfilesBecomeSameAs()
    {
        var company = Parse(StructuredData.ProfessionalService(Facts()));

        Assert.Equal(
            ["https://instagram.com/jeinnovation"],
            company.GetProperty("sameAs").EnumerateArray().Select(u => u.GetString()));
    }

    // ---- Organization ---------------------------------------------------------------------

    [Fact]
    public void OrganizationUsesTheLegalName()
    {
        var org = Parse(StructuredData.Organization(Facts()));

        Assert.Equal("Organization", org.GetProperty("@type").GetString());
        Assert.Equal("JE Innovation ApS", org.GetProperty("legalName").GetString());
    }

    // ---- FAQ ------------------------------------------------------------------------------

    [Fact]
    public void FaqPageMapsQuestionsToAcceptedAnswers()
    {
        var faq = Parse(StructuredData.FaqPage(
        [
            ("Hvor ligger serverne?", "I et datacenter i Tyskland."),
            ("Kan jeg selv rette teksterne?", "Ja, i Umbraco."),
        ]));

        Assert.Equal("FAQPage", faq.GetProperty("@type").GetString());

        var first = faq.GetProperty("mainEntity")[0];
        Assert.Equal("Question", first.GetProperty("@type").GetString());
        Assert.Equal("Hvor ligger serverne?", first.GetProperty("name").GetString());
        Assert.Equal("Answer", first.GetProperty("acceptedAnswer").GetProperty("@type").GetString());
        Assert.Equal("I et datacenter i Tyskland.", first.GetProperty("acceptedAnswer").GetProperty("text").GetString());
        Assert.Equal(2, faq.GetProperty("mainEntity").GetArrayLength());
    }

    [Fact]
    public void AnFaqWithNoQuestionsIsNotEmitted() => Assert.Null(StructuredData.FaqPage([]));

    // ---- lists ----------------------------------------------------------------------------

    [Fact]
    public void BreadcrumbPositionsAreOneBased()
    {
        var crumbs = Parse(StructuredData.BreadcrumbList(
        [
            ("Forside", "https://jeinnovation.dk/"),
            ("Ydelser", "https://jeinnovation.dk/ydelser/"),
        ]));

        Assert.Equal("BreadcrumbList", crumbs.GetProperty("@type").GetString());
        Assert.Equal(1, crumbs.GetProperty("itemListElement")[0].GetProperty("position").GetInt32());
        Assert.Equal(2, crumbs.GetProperty("itemListElement")[1].GetProperty("position").GetInt32());
        Assert.Equal("Ydelser", crumbs.GetProperty("itemListElement")[1].GetProperty("name").GetString());
    }

    [Fact]
    public void AnEmptyBreadcrumbIsNotEmitted() => Assert.Null(StructuredData.BreadcrumbList([]));

    // ---- serialisation --------------------------------------------------------------------

    [Fact]
    public void QuotesAndDanishLettersSurviveSerialisation()
    {
        var json = StructuredData.FaqPage([("Hvad er \"hosting\"?", "Drift, backup og opdateringer - æøå ÆØÅ.")]);

        Assert.NotNull(json);
        var answer = Parse(json!).GetProperty("mainEntity")[0];
        Assert.Equal("Hvad er \"hosting\"?", answer.GetProperty("name").GetString());
        Assert.Contains("æøå ÆØÅ", answer.GetProperty("acceptedAnswer").GetProperty("text").GetString());

        // Danish letters are written as themselves, not as \u escapes: the page is UTF-8.
        Assert.Contains("æøå", json, StringComparison.Ordinal);
    }

    [Fact]
    public void OutputCannotBreakOutOfAScriptTag()
    {
        // A closing tag inside JSON-LD would end the <script> element early.
        var json = StructuredData.FaqPage([("</script><script>alert(1)</script>", "Svar.")]);

        Assert.NotNull(json);
        Assert.DoesNotContain("</script>", json, StringComparison.OrdinalIgnoreCase);
    }
}
