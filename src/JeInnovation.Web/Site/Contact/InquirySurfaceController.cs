using Microsoft.AspNetCore.Mvc;
using Umbraco.Cms.Core.Cache;
using Umbraco.Cms.Core.Logging;
using Umbraco.Cms.Core.Routing;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Web;
using Umbraco.Cms.Infrastructure.Persistence;
using Umbraco.Cms.Web.Website.Controllers;

namespace JeInnovation.Web.Site.Contact;

/// <summary>
///     Receives the contact form on Kontakt (<c>Views/Partials/_ContactForm.cshtml</c>). Posted through
///     Umbraco's own form routing, so it runs in the context of the page the form is on:
///     <list type="number">
///         <item>the antiforgery token is checked;</item>
///         <item>a filled-in honeypot gets the thank-you, and nothing is saved;</item>
///         <item>an invalid form is shown again with the visitor's text and a Danish message per field;</item>
///         <item>more than <see cref="InquiryRateLimiter.DefaultPermits" /> henvendelser from one address in a
///             quarter of an hour are turned away with an explanation;</item>
///         <item>otherwise the henvendelse is saved in the backoffice (<see cref="InquiryStore" />) and the
///             browser is redirected to the same page's thank-you state (post/redirect/get), so a reload
///             cannot send it twice.</item>
///     </list>
/// </summary>
public class InquirySurfaceController(
    IUmbracoContextAccessor umbracoContextAccessor,
    IUmbracoDatabaseFactory databaseFactory,
    ServiceContext services,
    AppCaches appCaches,
    IProfilingLogger profilingLogger,
    IPublishedUrlProvider publishedUrlProvider,
    InquiryStore store,
    InquiryRateLimiter rateLimiter,
    TimeProvider clock)
    : SurfaceController(umbracoContextAccessor, databaseFactory, services, appCaches, profilingLogger, publishedUrlProvider)
{
    /// <summary>The message shown above the form when it could not be accepted as a whole.</summary>
    public const string FormErrorKey = "";

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Submit([FromForm] InquiryForm model)
    {
        var form = model.Cleaned();

        if (InquiryRules.IsBot(form))
        {
            return ThankYou();
        }

        var errors = InquiryRules.Validate(form);
        if (errors.Count > 0)
        {
            foreach (var (field, message) in errors)
            {
                ModelState.AddModelError(field, message);
            }

            return CurrentUmbracoPage();
        }

        if (rateLimiter.TryAcquire(HttpContext.Connection.RemoteIpAddress?.ToString()) is false)
        {
            ModelState.AddModelError(FormErrorKey,
                "Vi har allerede modtaget flere henvendelser herfra lige nu. Prøv igen om et kvarters tid, eller skriv til os på e-mail.");
            return CurrentUmbracoPage();
        }

        if (store.Save(form, clock.GetUtcNow().UtcDateTime) is false)
        {
            ModelState.AddModelError(FormErrorKey,
                "Henvendelsen kunne ikke gemmes på grund af en fejl hos os. Prøv igen, eller skriv til os på e-mail.");
            return CurrentUmbracoPage();
        }

        return ThankYou();
    }

    /// <summary>303 to the page's thank-you state: the same address with <c>?sendt=1</c>, scrolled to the form.</summary>
    private IActionResult ThankYou()
    {
        var url = PublishedUrlProvider.GetUrl(CurrentPage!)
                  + "?" + InquiryView.SentQuery + "=1#" + InquiryView.FormAnchor;

        Response.Headers.Location = url;
        return StatusCode(StatusCodes.Status303SeeOther);
    }
}

/// <summary>Names the controller and the view agree on.</summary>
public static class InquiryView
{
    /// <summary>The query string that shows the thank-you state instead of the form.</summary>
    public const string SentQuery = "sendt";

    /// <summary>The form's id, which the thank-you redirect scrolls to.</summary>
    public const string FormAnchor = "kontaktformular";

    /// <summary>The input type and the browser's autofill hint for a one-line field.</summary>
    public static (string Type, string Autocomplete) InputFor(string field) => field switch
    {
        nameof(InquiryForm.Email) => ("email", "email"),
        nameof(InquiryForm.Phone) => ("tel", "tel"),
        nameof(InquiryForm.Company) => ("text", "organization"),
        _ => ("text", "name"),
    };
}
