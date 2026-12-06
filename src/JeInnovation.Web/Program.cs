using Microsoft.AspNetCore.DataProtection;
using JeInnovation.Web.Site.Seeding;
using JeInnovation.Web.Site.Seo;
using OpenIddict.Server.AspNetCore;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// The backoffice auth server (OpenIddict) rejects plain-HTTP requests with error ID2083.
// The container itself only ever speaks HTTP - TLS terminates in Coolify's Traefik proxy, or
// doesn't exist at all when running locally - so the requirement must be lifted here.
// The flag keeps the strict default for any environment that doesn't opt in.
if (builder.Configuration.GetValue<bool>("Site:AllowHttpBackoffice"))
{
    // PostConfigure so it runs after Umbraco's own OpenIddict setup and cannot be overridden.
    builder.Services.PostConfigure<OpenIddictServerAspNetCoreOptions>(
        options => options.DisableTransportSecurityRequirement = true);
}

// Persist the data-protection key ring on disk instead of in the container's temp storage.
// umbraco/Data is a mounted volume in Docker, so the ring survives restarts and re-creations.
// Without this every restart invalidates antiforgery tokens.
string keyRingPath = Path.Combine(builder.Environment.ContentRootPath, "umbraco", "Data", "DataProtection-Keys");
Directory.CreateDirectory(keyRingPath);
builder.Services
    .AddDataProtection()
    .SetApplicationName("JeInnovation")
    .PersistKeysToFileSystem(new DirectoryInfo(keyRingPath));

builder.CreateUmbracoBuilder()
    .AddBackOffice()
    .AddWebsite()
    .AddComposers()
    .Build();

WebApplication app = builder.Build();

await app.BootUmbracoAsync();

// Hold requests until the seeder has finished (see SiteSeedHandler.Ready) - at most a minute, so a
// seeder that never reports back cannot keep the site down.
app.Use(async (context, next) =>
{
    await Task.WhenAny(SiteSeedHandler.Ready, Task.Delay(TimeSpan.FromMinutes(1)));
    await next();
});

// Search-engine indexing gate: the "Vis sitet i Google og AI" checkbox on the Forside node
// (IndexingGate). Off until it is ticked, so a test URL can never get indexed by accident, and
// going live needs no redeploy. robots.txt alone does not stop indexing of externally linked URLs,
// so the header is sent on every response as well.
app.Use(async (context, next) =>
{
    if (IndexingGate.IsOpen is false)
    {
        context.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
    }

    await next();
});

// robots.txt is generated, not a static file: the rules depend on the indexing gate, and the AI
// crawler allow-list lives in one place (Site/Seo/AiDiscovery) next to llms.txt. The site URL comes
// from the request, so it is right on localhost, on a Coolify preview domain and on the real domain
// without configuration.
app.MapGet("/robots.txt", (HttpContext context) => Results.Text(
    AiDiscovery.RobotsTxt(
        IndexingGate.IsOpen,
        $"{context.Request.Scheme}://{context.Request.Host}"),
    "text/plain",
    System.Text.Encoding.UTF8));

app.MapLlmsTxt();
app.MapSitemapXml();

app.UseUmbraco()
    .WithMiddleware(u =>
    {
        u.UseBackOffice();
        u.UseWebsite();
    })
    .WithEndpoints(u =>
    {
        u.UseBackOfficeEndpoints();
        u.UseWebsiteEndpoints();
    });

await app.RunAsync();
