using JeInnovation.Web.Site.Analytics;
using JeInnovation.Web.Site.Seeding;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Notifications;
using uSync.BackOffice;

namespace JeInnovation.Web.Site.Contact;

/// <summary>Wires up the contact form: its store, its rate limiter and the guards that keep henvendelser private.</summary>
public class InquiryComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
    {
        builder.Services.AddTransient<InquiryStore>();
        builder.Services.AddSingleton<InquiryRateLimiter>();
        builder.Services.TryAddSingleton(TimeProvider.System);

        // The antiforgery cookie the form needs gets a name the cookie list can state (CookieCatalog).
        builder.Services.Configure<AntiforgeryOptions>(options => options.Cookie.Name = CookieCatalog.FormCookie);

        builder.AddNotificationHandler<ContentPublishingNotification, InquiryPublishingGuard>();
        builder.AddNotificationHandler<uSyncExportingItemNotification<IContent>, InquiryExportGuard>();
    }
}

/// <summary>
///     Henvendelser are never published - not by the form, and not by an editor who clicks "Gem og
///     udgiv" on one. The folder has no template either, so there would be no page to show; this makes
///     sure nothing a visitor wrote can reach the published cache, the menus, the sitemap or llms.txt.
/// </summary>
public class InquiryPublishingGuard : INotificationHandler<ContentPublishingNotification>
{
    public void Handle(ContentPublishingNotification notification)
    {
        if (notification.PublishedEntities.Any(c => SiteSchema.PrivateDocTypes.Contains(c.ContentType.Alias)))
        {
            notification.CancelOperation(new EventMessage(
                "Henvendelser udgives ikke",
                "Henvendelser fra kontaktformularen er kun til jer i backoffice og kan ikke udgives.",
                EventMessageType.Warning));
        }
    }
}

/// <summary>
///     uSync writes every saved node to disk (and from there it can end up in a snapshot in git). A
///     henvendelse is a visitor's personal data and stays in the database only. The folder itself is
///     ordinary skeleton and may be exported.
/// </summary>
public class InquiryExportGuard : INotificationHandler<uSyncExportingItemNotification<IContent>>
{
    public void Handle(uSyncExportingItemNotification<IContent> notification)
    {
        if (notification.Item?.ContentType.Alias == SiteSchema.DocTypes.Inquiry)
        {
            notification.Cancel = true;
        }
    }
}
