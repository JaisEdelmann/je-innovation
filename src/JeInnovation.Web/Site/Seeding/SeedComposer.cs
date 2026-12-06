using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.Notifications;

namespace JeInnovation.Web.Site.Seeding;

/// <summary>
///     Registers the schema seeder, which runs after Umbraco has started.
/// </summary>
public class SeedComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
        => builder.AddNotificationAsyncHandler<UmbracoApplicationStartedNotification, SiteSeedHandler>();
}
