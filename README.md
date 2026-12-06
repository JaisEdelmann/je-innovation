# JE Innovation — website

Website for **JE Innovation**, a Danish web agency that builds websites on Umbraco and hosts them in
Germany. It is an **Umbraco 17** site on .NET 10 with SQLite, running as a single Docker container:
a front page and ordinary pages that the editor **composes from seventeen blocks**, a Danish 404 page,
a seeded cookie- and privacy-policy page, the company's own data entered once on the front page node,
and five colour pickers that restyle the whole site.

The line is drawn at new templates and new block types: everything else - text, images, the
composition of each page, menus, colours, SEO - is changeable in the backoffice.

> **Status:** the stylesheet and markup follow the approved JE Innovation design (theme
> "Skovgrøn", `je-innovation/_kilde/build.py`), and `ContentAuthor` writes the design's pages.
> Phone, e-mail and CVR are filled in; the address is still a placeholder (`[ADRESSE]`), and the three reviews are drafts.

## Local development

```bash
dotnet run --project src/JeInnovation.Web
# or, with an explicit port:
ASPNETCORE_ENVIRONMENT=Development ASPNETCORE_URLS=http://localhost:8080 \
  dotnet run --project src/JeInnovation.Web --no-launch-profile
```

- Frontend <http://localhost:8080/> · backoffice <http://localhost:8080/umbraco>
- `dotnet test` runs the suite (block coverage, SEO inheritance, JSON-LD, robots/llms/sitemap,
  navigation, colour contrast, cookie consent, and the view and property conventions). The uSync
  snapshot guards are skipped until a snapshot is committed (see below).
- **Start over from scratch:** delete `src/JeInnovation.Web/umbraco/Data`, `umbraco/Logs` and
  `wwwroot/media`, then boot again. All three are gitignored.
- Run it exactly as production does: `docker compose up -d --build` (copy `.env.example` to `.env`
  first).
- `Umbraco:CMS:Imaging:HMACSecretKey` in `appsettings.Development.json` is a **fixed, non-secret
  placeholder** — it only signs image-resize URLs on localhost, and it exists so Umbraco does not
  generate a key and write it into `appsettings.json` on every fresh-database boot. Production
  supplies its own through `UMBRACO_IMAGING_HMAC` in `.env`; never reuse the development value there.
- **Razor is compiled at build.** A view with a type error fails `dotnet build` rather than waiting
  to 500 on the page it belongs to.

## Where things live

| What | Where |
|---|---|
| Page templates (Razor): `home`, `page`, `notFoundPage` | `src/JeInnovation.Web/Views/*.cshtml` |
| Layout, header, footer, breadcrumb, block wrapper | `Views/Partials/` |
| The seventeen blocks, one partial each | `Views/Partials/blocklist/<blockAlias>.cshtml` |
| Backoffice field editors (plain JS, no build) | `wwwroot/App_Plugins/JeSeo/` — the SEO fields' live character count |
| Google Analytics / Tag Manager and the cookie popup | `Site/Analytics/`, `Views/Partials/_Consent.cshtml`, the consent block in `site.js`; the ID goes on Forside → "Statistik og cookies". The consent cookie is `je_samtykke`; `CookieCatalog` lists every cookie, and the Cookieoversigt block renders that list |
| What each block is called in the backoffice list | `Site/Blocks/BlockEditorLabels.cs` |
| Images crop around the editor's focal point | `Site/ImageFocus.cs` — a test keeps every image slot using it |
| CSS / JS | `wwwroot/css/site.css`, `wwwroot/js/site.js` (no build step, no dependencies) |
| Self-hosted fonts (Inter for text, Inter Tight for headings) | `wwwroot/fonts/inter{,-tight}-{latin,latin-ext}.woff2` |
| Colours | Forside → "Udseende": five pickers at the top. `Site/Theme/ColorPalette.cs` mixes every other shade from them (pushing text dark enough to read) and `master.cshtml` writes them onto `<html>`; the colour block in `site.css` is the fallback — a test compares the two |
| Document types, element types, data types | `Site/Seeding/SiteSeedHandler.cs` + `DocTypeBuilder.cs` + `SiteSchema.cs` |
| The company's own data, read once | `Site/Settings/SiteSettings.cs` + `SettingsAliases.cs` |
| SEO/GEO: inheritance, JSON-LD (`ProfessionalService` + `Organization` on the front page, breadcrumbs and FAQ elsewhere), robots, llms.txt | `Site/Seo/` |
| `sitemap.xml`: generated from the published tree — the front page, the menu pages (same rules as the header), the pages under them and the Footer-links pages, never the 404 page, hidden pages or nodes without a template; 404 while indexing is off | `Site/Seo/Sitemap.cs` (rules) + `DiscoveryEndpoints.MapSitemapXml` |
| Footer links (privatlivspolitik and the like, with short URLs) | `Site/FooterLinks.cs`; the "Footer-links" folder under Forside |
| The contact form on Kontakt and where its henvendelser go (see below) | `Views/Partials/_ContactForm.cshtml`, `Site/Contact/` |
| One-off content author (the design's pages, see below) | `Site/Seeding/ContentAuthor.cs` + `BlockJson.cs` |

**The blocks:** Hero, Tekst & billeder, Showcase, Delt kort, Kortgitter, Priskort, Citatbånd,
Billedbånd, Anmeldelser (typed-in quotes with name and company/role, shown as a carousel), Galleri,
Tidslinje, Værdier, FAQ, Ankermenu, Kontakt, Opfordring and Cookieoversigt.

### The contact form: where henvendelser show up

The form in the Kontakt block posts to `InquirySurfaceController`, and each henvendelse is saved
**in the backoffice: Content → Forside → "Henvendelser"**, one node per message, named
"2026-12-06 14:03 · Navn, Virksomhed". The folder is a collection, so they read as a list; open one
to see Navn, Virksomhed, E-mail, Telefon, the message and when it arrived (Danish time). Nothing is
e-mailed and no outside service is involved - check the folder, and delete a henvendelse when it is
dealt with (the privacy policy promises it is not kept for ever).

- The fields are **labels**: what the visitor wrote cannot be edited by mistake.
- Henvendelser are **never published**. The folder and the nodes have no template, the seeder
  creates the folder unpublished (fixed key `b7e14a90-…-000000000005`, recreated by the form if it is
  deleted), and `InquiryPublishingGuard` cancels "Gem og udgiv" on either type. They are listed in
  `SiteSchema.PrivateDocTypes`, which the menu, sitemap and llms.txt rules all exclude, and
  `InquiryExportGuard` keeps them out of the uSync folder (personal data must not reach a snapshot).
- Server side: antiforgery token (cookie `je_formular`, listed in the cookie popup), Danish
  validation per field, length limits, a honeypot field ("Hjemmeside", off-screen), and at most five
  henvendelser per IP address per 15 minutes (`InquiryRateLimiter`, ASP.NET's rate limiter, in
  memory only - IP addresses are never stored). A saved form redirects (303) to `?sendt=1`, which
  shows the thank-you instead of the form. No JavaScript is needed.
- Behind Coolify the client address comes from `X-Forwarded-For` (`ASPNETCORE_FORWARDEDHEADERS_ENABLED`
  in `docker-compose.yml`); without it every visitor would share the proxy's limit.

**Identifiers are English, content is Danish.** Document type and property aliases, template
aliases, view filenames, C# members: English (`home`, `heroBlock`, `hideFromNavigation`).
Everything an editor or a visitor sees stays Danish: node names (`Forside`, `Siden findes ikke`),
the URLs they produce, all copy, and the backoffice captions of document types and properties
("Overskrift", "Nøglefakta til AI").

**Nothing is entered twice.** Phone, e-mail, address, coordinates, CVR, social profiles, the site
name and description, the title template and the default share image live only on the **Forside**
node's settings tabs, and everything reaches them through `SiteSettings`. Tests enforce it: no view
may read one of those aliases as a string literal, and the blocks that show contact data (Tekst &
billeder, Citatbånd, Opfordring, Kontakt) may not declare a field for any of it.

**Booleans are phrased as "hide" flags** (`hideRule`, `hideFromNavigation`, `hideFromSearch`).
Umbraco has no dependable per-property default, so an unchecked box has to mean the designed
behaviour.

### How content gets into a fresh install

1. **uSync** imports `uSync/v17/` at startup, when a snapshot is committed there. **There is none
   yet**, so today the schema and the skeleton come entirely from the seeder.
2. **The seeder** (`SiteSeedHandler`) runs afterwards and is idempotent. It ensures the schema,
   recreates the fixed-GUID skeleton nodes (`notFoundPage`, the Footer-links folder with the
   cookie- and privacy-policy page, and the unpublished Henvendelser folder) when they are missing, and restores media files from the
   `seed-assets/` folder (the reference screenshots). **It never authors a
   page's blocks.**
3. **`ContentAuthor`**, behind `Site:AuthorMockupContent=true`, is where JE Innovation's own pages
   are written in code (Forside, Referencer, Ydelser, Arbejdsmetode, Teknologi, Kontakt), so a
   snapshot can be exported from a real install. It runs only on an install with no content at all.

Once a snapshot exists, a change to the seeder alone will not show up on an install that already has
content — re-export uSync and commit the result, or add the change as an idempotent "ensure" step.
Then remove the `Skip` from `USyncSnapshotTests` and `BackofficeTabTests`.

### Exporting the uSync snapshot

**Always export from the Linux container, never from a Windows host.** uSync sorts properties with a
culture-aware comparison, and the two platforms disagree on where some aliases sort. A snapshot
exported on Windows then never matches what the server re-serialises, and those items are re-imported
on *every* boot, forever.

```powershell
docker compose run --rm -d -e uSync__Settings__ExportAtStartup=All --name usync-export web
docker logs usync-export        # wait for "uSync Export: … changes"
docker cp usync-export:/app/uSync/v17 .\tmp-usync
docker rm -f usync-export
```

Then put the result in `src/JeInnovation.Web/uSync/v17`. Two (currently skipped) tests guard it: no
file may contain a CR (the tell-tale of a Windows export), and the snapshot must carry the fixed-GUID
nodes — `Error404Collection` in `appsettings.json` points at one of them by key.

**The check that matters:** boot a container twice against the same volumes. The first boot reports
a number of changes; the second must report **0 changes**. Anything else means the export is unstable.

## Deployment

See [docs/deploy.md](docs/deploy.md) — Coolify on a Hetzner host in Germany, and local Docker in the
meantime.

## Follow-ups

- **Real values** for phone, e-mail, address and CVR on Forside, the customers' own review quotes,
  ChaiChai Studio's address, and "[ANTAL]"/"[DATO]" in the privacy policy.
- **Export the first uSync snapshot** from a container install.
- **The "Arvede værdier" panel** on the "Søgning og AI" tab. `SeoResolver.Explain` is its engine,
  written and tested; surfacing it is another plain-JS property editor in `wwwroot/App_Plugins/`, fed
  by a small management API endpoint over `Explain`.
- **A schema upgrade path.** `/app/uSync` is a volume, so a re-exported snapshot committed to git
  does **not** reach an install that already booted — import it by hand from the uSync dashboard.
  The seeder does add a newly introduced block to the existing "Sidens blokke" data type on boot
  (`BlockListConfig.Merge`), syncs captions and help texts (`SyncPropertiesAsync`) and removes
  retired fields (`RemovePropertiesAsync`).
