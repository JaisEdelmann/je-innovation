using JeInnovation.Web.Site.Seeding;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;

namespace JeInnovation.Web.Site.Contact;

/// <summary>
///     Saves what the contact form receives as an unpublished "Henvendelse" node in the "Henvendelser"
///     folder under Forside - in the backoffice, and nowhere else. No e-mail is sent, and nothing leaves
///     the server.
/// </summary>
public class InquiryStore(IContentService contentService, ILogger<InquiryStore> logger)
{
    public const string FolderName = "Henvendelser";

    private static readonly TimeZoneInfo Copenhagen = TimeZoneInfo.FindSystemTimeZoneById("Europe/Copenhagen");

    /// <summary>
    ///     The folder, created (unpublished, with its fixed key) when it is missing - by the seeder on
    ///     boot, and by the form if the editor has deleted it since. Null only on an install with no
    ///     Forside yet.
    /// </summary>
    public IContent? EnsureFolder()
    {
        if (contentService.GetById(SiteSeedKeys.InquiriesFolder) is { Trashed: false } existing)
        {
            return existing;
        }

        var home = contentService.GetRootContent()
            .FirstOrDefault(c => c.ContentType.Alias == SiteSchema.DocTypes.Home);
        if (home is null)
        {
            return null;
        }

        var folder = contentService.GetPagedChildren(home.Id, 0, 200, out _)
            .FirstOrDefault(c => c.ContentType.Alias == SiteSchema.DocTypes.Inquiries);
        if (folder is not null)
        {
            return folder;
        }

        // A folder left in the recycle bin keeps its key, so a new one cannot take it.
        var key = contentService.GetById(SiteSeedKeys.InquiriesFolder) is null ? SiteSeedKeys.InquiriesFolder : Guid.NewGuid();

        folder = contentService.Create(FolderName, home.Key, SiteSchema.DocTypes.Inquiries);
        folder.Key = key;
        contentService.Save(folder);
        logger.LogInformation("Created the Henvendelser folder.");

        return folder;
    }

    /// <summary>Saves a validated, cleaned form. False when there is nowhere to save it.</summary>
    public bool Save(InquiryForm form, DateTime utcNow)
    {
        var folder = EnsureFolder();
        if (folder is null)
        {
            return false;
        }

        var received = TimeZoneInfo.ConvertTimeFromUtc(utcNow, Copenhagen);

        var inquiry = contentService.Create(NodeName(form, received), folder.Key, SiteSchema.DocTypes.Inquiry);
        inquiry.SetValue(SiteSchema.InquiryProps.Name, form.Name);
        inquiry.SetValue(SiteSchema.InquiryProps.Company, form.Company);
        inquiry.SetValue(SiteSchema.InquiryProps.Email, form.Email);
        inquiry.SetValue(SiteSchema.InquiryProps.Phone, form.Phone);
        inquiry.SetValue(SiteSchema.InquiryProps.Message, form.Message);
        inquiry.SetValue(SiteSchema.InquiryProps.ReceivedAt, received);

        var result = contentService.Save(inquiry);
        if (result.Success is false)
        {
            // The log gets the outcome, never what the visitor wrote.
            logger.LogError("A henvendelse could not be saved: {Result}.", result.Result);
            return false;
        }

        return true;
    }

    /// <summary>
    ///     "2026-12-06 14:03 · Anna Jensen, Firma ApS": the date first, so the folder sorts by it, and
    ///     who wrote, so the list reads without opening anything.
    /// </summary>
    public static string NodeName(InquiryForm form, DateTime received)
    {
        var who = form.Company is null ? form.Name : $"{form.Name}, {form.Company}";
        var name = $"{received.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture)} · {who}";

        return name.Length <= 200 ? name : name[..200];
    }
}
