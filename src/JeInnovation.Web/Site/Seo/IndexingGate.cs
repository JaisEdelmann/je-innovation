using JeInnovation.Web.Site.Seeding;
using JeInnovation.Web.Site.Settings;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.PublishedCache;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.Navigation;

namespace JeInnovation.Web.Site.Seo;

/// <summary>
///     Whether search engines and AI crawlers may index the site - the "Vis sitet i Google og AI"
///     checkbox on the Forside node, so going live is a click in the backoffice, not a redeploy.
///     Closed until someone ticks it and publishes: a test URL can never be indexed by accident.
///     <para>
///         Every response asks, static files included, so the answer is held in memory and only
///         re-read from the database at startup and when the Forside node is published - asking
///         the content cache from middleware that runs ahead of Umbraco's own stalled every request.
///     </para>
/// </summary>
public sealed class IndexingGate(IContentService contentService) :
    INotificationHandler<UmbracoApplicationStartedNotification>,
    INotificationHandler<ContentPublishedNotification>
{
    private static volatile bool _open;

    public static bool IsOpen => _open;

    public void Handle(UmbracoApplicationStartedNotification notification) => Refresh();

    public void Handle(ContentPublishedNotification notification)
    {
        if (notification.PublishedEntities.Any(c => c.ContentType.Alias == SiteSchema.DocTypes.Home))
        {
            Refresh();
        }
    }

    private void Refresh()
    {
        var home = contentService.GetRootContent()
            .FirstOrDefault(c => c.ContentType.Alias == SiteSchema.DocTypes.Home);

        _open = home is { Published: true }
                && home.HasProperty(SettingsAliases.AllowIndexing)
                && home.GetValue<bool>(SettingsAliases.AllowIndexing, published: true);
    }

    /// <summary>The published Forside node, or null on a fresh install.</summary>
    public static IPublishedContent? FindRoot(IDocumentNavigationQueryService navigation, IPublishedContentCache cache)
        => navigation.TryGetRootKeysOfType(SiteSchema.DocTypes.Home, out var rootKeys)
            ? rootKeys.Select(key => cache.GetById(key)).FirstOrDefault(c => c is not null)
            : null;
}

/// <summary>Keeps <see cref="IndexingGate" /> in step with the Forside node.</summary>
public class IndexingGateComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
        => builder
            .AddNotificationHandler<UmbracoApplicationStartedNotification, IndexingGate>()
            .AddNotificationHandler<ContentPublishedNotification, IndexingGate>();
}
