# Deployment — JE Innovation

The site runs as a single Docker container (ASP.NET Core 10 + Umbraco 17, SQLite). All state lives
in three Docker volumes. There is no database server, no SMTP and no external service to configure.
The servers are in Germany (Hetzner).

Production target is **Coolify** on the self-hosted platform described in
`web-hosting-platform/docs/2026-09-03-coolify-platform-design.md`. Until that machine exists, the
same image runs locally with `docker compose up`.

---

## The container's contract

| What | Value |
|---|---|
| Image | built from the repo's `Dockerfile` (multi-stage SDK → ASP.NET runtime) |
| Port | 8080, HTTP only — TLS terminates in the proxy |
| Volume | `/app/umbraco/Data` — the SQLite database, the logs and the data-protection key ring |
| Volume | `/app/wwwroot/media` — everything the editor uploads |
| Volume | `/app/uSync` — uSync serialises every backoffice save here |
| Restart | `unless-stopped` |

**Why `/app/uSync` is a volume.** uSync writes a file on every save. Without the volume, a rebuilt
container would re-import the snapshot baked into the image on its next boot and silently revert the
customer's own edits. The volume is seeded from the image the first time it is created, so a
brand-new install still gets the repo's snapshot.

## Environment

Copy `.env.example` to `.env` and set:

| Variable | What to put there |
|---|---|
| `UMBRACO_ADMIN_NAME` / `UMBRACO_ADMIN_EMAIL` | The owner's backoffice login |
| `UMBRACO_ADMIN_PASSWORD` | **A real password.** This creates the backoffice user on first boot; the value in `.env.example` must not be used. |
| `UMBRACO_IMAGING_HMAC` | A generated signing key for image-resize URLs. **Generate one per environment** — the placeholder in `.env.example` must never reach production, and changing it later invalidates every cached image URL. |

Search-engine indexing is **not** an environment variable: it is the checkbox **Forside → "Google og
AI" → "Vis sitet i Google og AI"**, off until someone ticks it. While it is off, `robots.txt`
disallows everything, every response carries `X-Robots-Tag: noindex, nofollow`, and `/llms.txt`
and `/sitemap.xml` answer 404 - so a temporary URL is never indexed, and going live needs no redeploy.

Generate the imaging key once per environment:

```powershell
[Convert]::ToBase64String((1..64 | ForEach-Object { Get-Random -Max 256 }))
```

```bash
openssl rand -base64 64 | tr -d '\n'
```

## Deploying to Coolify

The platform design's per-site pattern, applied to this repo:

1. **New Resource → Public/Private Repository** → this site's repository, branch `master`.
2. **Build Pack: Dockerfile.**
3. **Environment variables** = the four values above, entered as Coolify **secrets** — never in git.
   Also set `Site__AllowHttpBackoffice=true` (the container speaks plain HTTP behind Traefik) and
   `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` (so Umbraco sees the original scheme and client IP;
   without it, canonical tags and JSON-LD would carry the internal host).
4. **Persistent storage** = the three volumes above, mounted at exactly those paths.
5. **Domain** on the resource → Coolify/Traefik fetches the Let's Encrypt certificate itself.
6. **Deploy.** From then on, a push to `master` redeploys automatically through the webhook.

Take Coolify's own updates manually, one at a time, as the platform design says.

## Local Docker

```bash
cp .env.example .env     # then edit it
docker compose up -d --build
```

The site is on <http://localhost:8080/>, the backoffice on <http://localhost:8080/umbraco>. This is
the same image Coolify runs, so it is the right place to reproduce anything that only happens in
production.

## Go-live checklist

1. **DNS** — point the site's domain (and `www`) at the host's public IP. Wait for it to
   resolve everywhere before step 2.
2. **Certificate** — confirm Traefik has issued one and the site answers on HTTPS.
3. **Tick "Vis sitet i Google og AI"** on the Forside node (tab "Google og AI") and publish. Check that `/robots.txt` now allows crawling, names
   the AI crawlers and points models at `/llms.txt`, and that `/llms.txt` and `/sitemap.xml` answer 200.
4. **Redirects** — if the site replaces an older one, map every old URL that ranks to its new home
   with a 301 before the switch. A 404 here is a page that was ranking yesterday.
5. **Search Console** — add the property, submit `/sitemap.xml` and check the Pages report a few
   days later for anything unexpectedly excluded.
6. **Backups** — the platform's nightly volume snapshot must cover all three volumes, and a restore
   must have been tested **before** this site goes live, not after.

## Before the first real visitor

- Read through the "Cookie- og privatlivspolitik" page the seeder writes into Footer-links and adjust
  it to what the company actually does with personal data.
- Change a colour on the Forside node's "Udseende" tab and back again, to see that the site follows the
  pickers (they should open filled with the sand colours).
- Load the front page with no consent cookie and confirm the network panel shows no request to any
  Google domain until "Statistik" or "Tillad alle" is chosen in the cookie popup.
