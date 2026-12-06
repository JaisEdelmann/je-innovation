namespace JeInnovation.Web.Site.Analytics;

/// <summary>A kind of cookie the visitor can say yes or no to - the toggles in the cookie popup.</summary>
/// <param name="Key">What site.js stores and reads, e.g. "statistik".</param>
/// <param name="Title">The toggle's label.</param>
/// <param name="Description">One plain sentence on what saying yes allows.</param>
/// <param name="Locked">True for "Nødvendige": always on, the toggle cannot be switched off.</param>
/// <param name="Summary">The purpose in a few words, for the "Formål" column of the cookie policy's table.</param>
public record CookieCategory(string Key, string Title, string Description, bool Locked, string Summary = "");

/// <summary>One cookie as the popup's "Vis detaljer" lists it.</summary>
public record CookieInfo(string Name, string Provider, string Purpose, string Duration, CookieCategory Category);

/// <summary>
///     The cookie categories and the cookies in each, worked out from the site's own configuration
///     rather than written by hand - so the popup's details can never fall behind the site.
///     The consent answer is always stored, because the popup always asks; Google's cookies appear
///     once a Google tag is set on the Forside node.
/// </summary>
public static class CookieCatalog
{
    /// <summary>The first-party cookie that holds the visitor's choice; site.js writes it.</summary>
    public const string ConsentCookie = "je_samtykke";

    /// <summary>
    ///     The antiforgery cookie the contact form needs (ASP.NET Core sets it when the form is shown;
    ///     InquiryComposer gives it this name). It holds a random token and nothing about the visitor.
    /// </summary>
    public const string FormCookie = "je_formular";

    public static readonly CookieCategory Necessary = new("nodvendige", "Nødvendige",
        "Husker jeres valg om cookies og beskytter kontaktformularen mod misbrug. Kan ikke slås fra.", Locked: true,
        Summary: "Husker jeres valg om cookies og beskytter kontaktformularen");

    // Not "anonymous": _ga gives each browser its own id, so the statistics are personal data and
    // the visitor has to be told so before saying yes.
    public static readonly CookieCategory Statistics = new("statistik", "Statistik",
        "Viser os, hvilke sider der bliver læst, og hvordan sitet bliver brugt, så vi kan gøre det bedre.", Locked: false,
        Summary: "Google Analytics: hvilke sider der bliver læst, og om et besøg er nyt");

    /// <summary>
    ///     The categories the popup asks about. There is no Marketing category: the site sets no
    ///     marketing cookies, and asking for consent to a purpose that does not exist is not valid
    ///     consent. Add one back - with its cookies - the day there is something to ask about.
    /// </summary>
    public static IReadOnlyList<CookieCategory> Categories { get; } = [Necessary, Statistics];

    public static IReadOnlyList<CookieInfo> For(GoogleTag? tag)
    {
        var consent = new CookieInfo(ConsentCookie, "JE Innovation",
            "Husker jeres valg om cookies, så vi ikke spørger hver gang.", "6 måneder", Necessary);
        var form = new CookieInfo(FormCookie, "JE Innovation",
            "Sættes kun, når kontaktformularen vises, og sikrer, at en henvendelse kommer fra formularen på sitet.",
            "Til browseren lukkes", Necessary);

        if (tag is null)
        {
            return [consent, form];
        }

        // A GA4 property names its session cookie after the measurement ID without the "G-".
        var session = tag.Id.StartsWith("G-", StringComparison.Ordinal) ? "_ga_" + tag.Id[2..] : "_ga_<id>";

        return
        [
            consent,
            form,
            new("_ga", "Google Analytics", "Giver browseren et tilfældigt id, så vi kan se, om et besøg er nyt eller en genganger.", "2 år fra seneste besøg", Statistics),
            new(session, "Google Analytics", "Holder sammen på sidevisningerne fra samme besøg.", "2 år fra seneste besøg", Statistics),
        ];
    }
}
