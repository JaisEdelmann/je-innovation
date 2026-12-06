using System.Net.Mail;
using System.Text;

namespace JeInnovation.Web.Site.Contact;

/// <summary>
///     What the contact form on Kontakt posts. The field names are the form's <c>name</c> attributes,
///     and the keys its errors are reported under.
/// </summary>
public sealed class InquiryForm
{
    public string? Name { get; set; }
    public string? Company { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Message { get; set; }

    /// <summary>
    ///     The honeypot: a field no person sees or fills in (it is off-screen, skipped by the keyboard
    ///     and hidden from screen readers). A bot that fills in every field it finds fills this one too.
    /// </summary>
    public string? Website { get; set; }

    /// <summary>The same form with every field trimmed, blank fields as null and control characters removed.</summary>
    public InquiryForm Cleaned() => new()
    {
        Name = Clean(Name, multiline: false),
        Company = Clean(Company, multiline: false),
        Email = Clean(Email, multiline: false),
        Phone = Clean(Phone, multiline: false),
        Message = Clean(Message, multiline: true),
        Website = Clean(Website, multiline: false),
    };

    private static string? Clean(string? value, bool multiline)
    {
        if (value is null)
        {
            return null;
        }

        var text = new StringBuilder(value.Length);
        foreach (var c in value.Replace("\r\n", "\n", StringComparison.Ordinal))
        {
            if (c == '\n' && multiline)
            {
                text.Append(c);
            }
            else if (c is '\n' or '\r' or '\t')
            {
                text.Append(' ');
            }
            else if (char.IsControl(c) is false)
            {
                text.Append(c);
            }
        }

        var trimmed = text.ToString().Trim();
        return trimmed.Length == 0 ? null : trimmed;
    }
}

/// <summary>
///     The rules a henvendelse must meet before it is saved, with the messages the visitor sees - in
///     Danish, next to the field they are about. Kept apart from the controller so they can be tested.
/// </summary>
public static class InquiryRules
{
    public const int NameMax = 100;
    public const int CompanyMax = 150;
    public const int EmailMax = 254;
    public const int PhoneMax = 40;
    public const int MessageMax = 4000;

    /// <summary>
    ///     Whether the honeypot was filled in. A bot gets the same thank-you as a person - so it learns
    ///     nothing - but nothing is saved.
    /// </summary>
    public static bool IsBot(InquiryForm form) => string.IsNullOrWhiteSpace(form.Website) is false;

    /// <summary>
    ///     The problems with a (cleaned) form, keyed by field name. Empty when it can be saved.
    /// </summary>
    public static IReadOnlyDictionary<string, string> Validate(InquiryForm form)
    {
        var errors = new Dictionary<string, string>(StringComparer.Ordinal);

        if (form.Name is null)
        {
            errors[nameof(InquiryForm.Name)] = "Skriv jeres navn.";
        }
        else if (form.Name.Length > NameMax)
        {
            errors[nameof(InquiryForm.Name)] = $"Navnet må højst være {NameMax} tegn.";
        }

        if (form.Company is { Length: > CompanyMax })
        {
            errors[nameof(InquiryForm.Company)] = $"Virksomhedens navn må højst være {CompanyMax} tegn.";
        }

        if (form.Email is null)
        {
            errors[nameof(InquiryForm.Email)] = "Skriv jeres e-mail, så vi kan svare jer.";
        }
        else if (form.Email.Length > EmailMax || IsEmail(form.Email) is false)
        {
            errors[nameof(InquiryForm.Email)] = "E-mailadressen ser ikke rigtig ud. Tjek den gerne en ekstra gang.";
        }

        if (form.Phone is not null)
        {
            if (form.Phone.Length > PhoneMax)
            {
                errors[nameof(InquiryForm.Phone)] = $"Telefonnummeret må højst være {PhoneMax} tegn.";
            }
            else if (IsPhone(form.Phone) is false)
            {
                errors[nameof(InquiryForm.Phone)] = "Telefonnummeret må kun indeholde tal, mellemrum, bindestreger og +.";
            }
        }

        if (form.Message is null)
        {
            errors[nameof(InquiryForm.Message)] = "Fortæl kort, hvad jeres nye website skal kunne.";
        }
        else if (form.Message.Length > MessageMax)
        {
            errors[nameof(InquiryForm.Message)] =
                $"Beskeden må højst være {MessageMax.ToString("N0", Danish)} tegn - I har skrevet {form.Message.Length.ToString("N0", Danish)}.";
        }

        return errors;
    }

    private static readonly System.Globalization.CultureInfo Danish = System.Globalization.CultureInfo.GetCultureInfo("da-DK");

    /// <summary>One plain address with a dot in its domain - not a display name, not a list.</summary>
    internal static bool IsEmail(string value)
    {
        if (value.Any(char.IsWhiteSpace) || MailAddress.TryCreate(value, out var address) is false)
        {
            return false;
        }

        var at = value.LastIndexOf('@');
        var domain = value[(at + 1)..];

        return string.Equals(address.Address, value, StringComparison.Ordinal)
               && at > 0
               && domain.Contains('.', StringComparison.Ordinal)
               && domain.StartsWith('.') is false
               && domain.EndsWith('.') is false;
    }

    /// <summary>Digits, spaces, hyphens, parentheses and one + before the first digit; at least six digits.</summary>
    internal static bool IsPhone(string value)
    {
        var plus = value.IndexOf('+');

        return value.All(c => char.IsAsciiDigit(c) || c is ' ' or '-' or '(' or ')' or '+')
               && value.Count(c => c == '+') <= 1
               && (plus < 0 || value[..plus].All(c => c is '(' or ' '))
               && value.Count(char.IsAsciiDigit) >= 6;
    }
}
