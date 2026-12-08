using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;

namespace JeInnovation.Web.Site.Seeding;

/// <summary>
///     Referencer used to show every case in full, one under the other, so the page grew by a screen
///     per customer. From 2026-12-08 each case is a page of its own under Referencer
///     (/referencer/stina-hair-studio/), and Referencer shows them as a grid of cards ("Kortgitter"
///     with the form "referencer"). This runs once and works on what is in the backoffice, so text
///     an editor changed in a case comes along unchanged:
///     <list type="bullet">
///         <item>each case card (a Case/Eksempel block with an image) becomes a page: the page top
///         of Referencer with the customer's name and summary, the case card itself, and the
///         contact panel;</item>
///         <item>on Referencer the cases are replaced by one card grid where the first case stood;</item>
///         <item>links to "/referencer/#anchor" anywhere on the site now point to the new page.</item>
///     </list>
/// </summary>
public sealed class ReferencePages(
    IContentService contentService,
    IContentTypeService contentTypeService,
    IKeyValueService keyValueService,
    ILogger logger)
{
    internal const string DoneKey = "JeInnovation.Seed.ReferencePages";

    public const string Layout = "referencer";

    /// <summary>The element type keys the split needs, as strings the way the block JSON holds them.</summary>
    public sealed record Keys(string Hero, string Showcase, string Cta, string CardGrid, string CardRow, string BulletRow, string Settings);

    /// <summary>One case lifted off Referencer: the page it becomes and what its card shows.</summary>
    public sealed record CasePage(string Name, string? Anchor, string Summary, string PageBlocks);

    public sealed record Result(string References, IReadOnlyList<CasePage> Cases);

    public void SplitOnce(IContent home)
    {
        if (keyValueService.GetValue(DoneKey) is not null)
        {
            return;
        }

        var references = contentService.GetPagedChildren(home.Id, 0, 200, out _)
            .FirstOrDefault(c => c.ContentType.Alias == SiteSchema.DocTypes.Page && string.Equals(c.Name, "Referencer", StringComparison.Ordinal));
        if (references?.GetValue<string>(SiteSchema.Props.Blocks) is not { Length: > 0 } raw)
        {
            return; // nothing to split yet; try again on the next start
        }

        var keys = new Keys(Key("heroBlock"), Key("showcaseBlock"), Key("ctaBlock"), Key("cardGridBlock"),
            Key(SiteSchema.Rows.Card), Key(SiteSchema.Rows.Bullet), Key(SiteSchema.BlockSettingsAlias));

        if (Split(raw, keys) is not { } result)
        {
            keyValueService.SetValue(DoneKey, DateTime.UtcNow.ToString("O"));
            logger.LogInformation("Referencer has no case cards to move to pages of their own; left as it was.");
            return;
        }

        var existing = contentService.GetPagedChildren(references.Id, 0, 200, out _).ToList();
        var links = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var c in result.Cases)
        {
            if (existing.Any(p => string.Equals(p.Name, c.Name, StringComparison.Ordinal)) is false)
            {
                var page = contentService.Create(c.Name, references.Key, SiteSchema.DocTypes.Page);
                page.SetValue(SiteSchema.Props.Blocks, c.PageBlocks);
                page.SetValue(SiteSchema.Props.MetaDescription, c.Summary);
                contentService.Save(page);
                var published = contentService.Publish(page, ["*"]);
                if (published.Success is false)
                {
                    logger.LogWarning("Could not publish the reference page '{Name}': {Status}.", c.Name, published.Result);
                }
            }

            if (c.Anchor is { Length: > 0 } anchor)
            {
                links[$"/referencer/#{anchor}"] = Url(c.Name);
            }
        }

        references.SetValue(SiteSchema.Props.Blocks, result.References);
        contentService.Save(references);
        if (references.Published)
        {
            contentService.Publish(references, ["*"]);
        }

        // "Se referencen" on the service pages, and any other link to a case's anchor.
        var relinked = new List<string>();
        foreach (var page in contentService.GetPagedDescendants(home.Id, 0, 1000, out _).Prepend(home))
        {
            if (page.GetValue<string>(SiteSchema.Props.Blocks) is not { Length: > 0 } blocks
                || Relink(blocks, links) is not { } changed)
            {
                continue;
            }

            page.SetValue(SiteSchema.Props.Blocks, changed);
            contentService.Save(page);
            if (page.Published)
            {
                contentService.Publish(page, ["*"]);
            }

            relinked.Add(page.Name ?? page.Key.ToString());
        }

        keyValueService.SetValue(DoneKey, DateTime.UtcNow.ToString("O"));
        logger.LogInformation(
            "Moved {Count} cases to pages of their own under Referencer ({Names}); links updated on {Pages}.",
            result.Cases.Count, string.Join(", ", result.Cases.Select(c => c.Name)),
            relinked.Count == 0 ? "no page" : string.Join(", ", relinked));
    }

    private string Key(string alias)
        => (contentTypeService.Get(alias) ?? throw new InvalidOperationException($"Element type '{alias}' was not found.")).Key.ToString();

    /// <summary>The address Umbraco gives a page of that name under Referencer.</summary>
    public static string Url(string name) => "/referencer/" + ServicePages.Slug(name) + "/";

    /// <summary>The blocks with every "/referencer/#anchor" swapped for its page, or null when there were none.</summary>
    public static string? Relink(string raw, IReadOnlyDictionary<string, string> links)
    {
        var result = raw;
        foreach (var (from, to) in links)
        {
            // Not followed by more of a word: "#je" must not touch "#jeres".
            result = Regex.Replace(result, Regex.Escape(from) + @"(?![\w-])", to);
        }

        return result == raw ? null : result;
    }

    /// <summary>
    ///     Referencer without its case cards (a card grid in their place) and a page per case, or
    ///     null when the page has no case cards - it was split already, or an editor removed them.
    /// </summary>
    public static Result? Split(string raw, Keys keys)
    {
        if (JsonNode.Parse(raw) is not JsonObject root
            || root["contentData"] is not JsonArray content
            || root["layout"]?["Umbraco.BlockList"] is not JsonArray layout)
        {
            return null;
        }

        var byKey = content.OfType<JsonObject>().Where(b => b["key"] is not null)
            .ToDictionary(b => Norm((string?)b["key"]));
        var settingsByKey = (root["settingsData"] as JsonArray ?? []).OfType<JsonObject>().Where(s => s["key"] is not null)
            .ToDictionary(s => Norm((string?)s["key"]));

        var ordered = layout.OfType<JsonObject>()
            .Select(item => (
                Item: item,
                Content: byKey.GetValueOrDefault(Norm((string?)item["contentKey"])),
                Settings: item["settingsKey"] is { } sk ? settingsByKey.GetValueOrDefault(Norm((string?)sk)) : null))
            .Where(x => x.Content is not null)
            .ToList();

        bool Is(JsonObject block, string typeKey) => Norm((string?)block["contentTypeKey"]) == Norm(typeKey);

        var cases = ordered.Where(x => Is(x.Content!, keys.Showcase) && HasValue(x.Content!, "image")).ToList();
        if (cases.Count == 0)
        {
            return null;
        }

        var hero = ordered.FirstOrDefault(x => Is(x.Content!, keys.Hero));
        var cta = ordered.LastOrDefault(x => Is(x.Content!, keys.Cta));

        var pages = new List<CasePage>();
        var cards = new List<JsonObject>();
        foreach (var c in cases)
        {
            var block = c.Content!;
            var name = Text(block, "heading") ?? "Reference";
            var facts = Facts(block);
            var industry = facts.GetValueOrDefault("Branche") ?? string.Empty;
            var delivery = facts.GetValueOrDefault("Leverance") ?? string.Empty;
            var summary = FirstParagraph(Text(block, "text")) ?? string.Empty;
            var anchor = c.Settings is null ? null : Text(c.Settings, SiteSchema.Props.AnchorId);

            var blocks = new List<(JsonObject Content, JsonObject? Settings)>();
            if (hero.Content is not null)
            {
                var top = Clone(hero.Content);
                Set(top, "kicker", industry.Length > 0 ? $"Reference · {industry}" : "Reference");
                Set(top, "heading", name);
                Remove(top, "headingHighlight");
                Set(top, "text", summary);
                blocks.Add((top, hero.Settings is null ? null : Clone(hero.Settings)));
            }

            // The case card itself, as the editor left it. The name is the page's own heading now,
            // so the card's label says what the card is and the card drops the name.
            var card = Clone(block);
            Remove(card, "heading");
            var cardSettings = c.Settings is null ? NewSettings(keys.Settings) : Clone(c.Settings);
            Set(cardSettings, SiteSchema.Props.Label, "Om projektet");
            Remove(cardSettings, SiteSchema.Props.AnchorId);
            blocks.Add((card, cardSettings));

            if (cta.Content is not null)
            {
                blocks.Add((Clone(cta.Content), cta.Settings is null ? null : Clone(cta.Settings)));
            }

            pages.Add(new CasePage(name, anchor, summary, Assemble(blocks).ToJsonString()));

            var row = NewBlock(keys.CardRow,
                ("image", Get(block, "image")?.DeepClone()),
                ("imageAlt", Get(block, "imageAlt")?.DeepClone() ?? JsonValue.Create($"Forsiden af {name}")),
                ("kicker", JsonValue.Create(industry)),
                ("title", JsonValue.Create(name)),
                ("text", JsonValue.Create(summary)),
                ("bullets", delivery.Length == 0
                    ? null
                    : JsonValue.Create(Assemble(delivery.Split(" · ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                        .Select(d => (NewBlock(keys.BulletRow, ("text", JsonValue.Create(d))), (JsonObject?)null))).ToJsonString())),
                ("link", JsonValue.Create(new JsonArray(new JsonObject { ["name"] = "Læs om projektet", ["url"] = Url(name), ["target"] = null }).ToJsonString())));
            cards.Add(row);
        }

        var grid = NewBlock(keys.CardGrid,
            ("layout", JsonValue.Create(new JsonArray(JsonValue.Create(Layout)).ToJsonString())),
            ("cards", JsonValue.Create(Assemble(cards.Select(r => (r, (JsonObject?)null))).ToJsonString())));

        // Referencer: everything as it was, with the grid where the first case stood.
        var first = cases[0];
        var kept = new List<(JsonObject Content, JsonObject? Settings)>();
        foreach (var x in ordered)
        {
            if (x.Item == first.Item)
            {
                kept.Add((grid, NewSettings(keys.Settings)));
            }
            else if (cases.Any(c => c.Item == x.Item) is false)
            {
                kept.Add((x.Content!, x.Settings));
            }
        }

        return new Result(Assemble(kept).ToJsonString(), pages);
    }

    // ---------------------------------------------------------------------------------------
    //  Block JSON
    // ---------------------------------------------------------------------------------------

    private static string Norm(string? key) => (key ?? string.Empty).Replace("-", string.Empty).ToLowerInvariant();

    /// <summary>A block list value from blocks and their settings, in that order.</summary>
    private static JsonObject Assemble(IEnumerable<(JsonObject Content, JsonObject? Settings)> blocks)
    {
        var layout = new JsonArray();
        var content = new JsonArray();
        var settings = new JsonArray();
        var expose = new JsonArray();
        foreach (var (c, s) in blocks)
        {
            content.Add(c.DeepClone());
            if (s is not null)
            {
                settings.Add(s.DeepClone());
            }

            layout.Add(new JsonObject { ["contentKey"] = (string?)c["key"], ["settingsKey"] = s is null ? null : (string?)s["key"] });
            expose.Add(new JsonObject { ["contentKey"] = (string?)c["key"], ["culture"] = null, ["segment"] = null });
        }

        return new JsonObject
        {
            ["layout"] = new JsonObject { ["Umbraco.BlockList"] = layout },
            ["contentData"] = content,
            ["settingsData"] = settings,
            ["expose"] = expose,
        };
    }

    private static JsonObject NewBlock(string typeKey, params (string Alias, JsonNode? Value)[] values)
    {
        var list = new JsonArray();
        foreach (var (alias, value) in values)
        {
            if (value is not null)
            {
                list.Add(new JsonObject { ["alias"] = alias, ["culture"] = null, ["segment"] = null, ["value"] = value });
            }
        }

        return new JsonObject { ["contentTypeKey"] = typeKey, ["key"] = Guid.NewGuid().ToString(), ["values"] = list };
    }

    private static JsonObject NewSettings(string typeKey) => NewBlock(typeKey);

    private static JsonObject Clone(JsonObject block)
    {
        var copy = (JsonObject)block.DeepClone();
        copy["key"] = Guid.NewGuid().ToString();
        return copy;
    }

    private static JsonNode? Get(JsonObject block, string alias)
        => (block["values"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault(v => (string?)v["alias"] == alias)?["value"];

    private static bool HasValue(JsonObject block, string alias)
        => Get(block, alias) switch
        {
            null => false,
            JsonValue v when v.TryGetValue<string>(out var s) => string.IsNullOrWhiteSpace(s) is false && s.Trim() != "[]",
            JsonArray a => a.Count > 0,
            _ => true,
        };

    private static string? Text(JsonObject block, string alias)
        => Get(block, alias) is JsonValue v && v.TryGetValue<string>(out var s) && string.IsNullOrWhiteSpace(s) is false ? s : null;

    private static void Set(JsonObject block, string alias, string value)
    {
        if (block["values"] is not JsonArray values)
        {
            block["values"] = values = [];
        }

        if (values.OfType<JsonObject>().FirstOrDefault(v => (string?)v["alias"] == alias) is { } existing)
        {
            existing["value"] = value;
        }
        else
        {
            values.Add(new JsonObject { ["alias"] = alias, ["culture"] = null, ["segment"] = null, ["value"] = value });
        }
    }

    private static void Remove(JsonObject block, string alias)
    {
        if (block["values"] is JsonArray values)
        {
            foreach (var v in values.OfType<JsonObject>().Where(v => (string?)v["alias"] == alias).ToList())
            {
                values.Remove(v);
            }
        }
    }

    /// <summary>The case's facts ("Branche" → "Frisørsalon"), from the rows inside the block.</summary>
    private static Dictionary<string, string> Facts(JsonObject block)
    {
        var rows = Get(block, "facts") switch
        {
            JsonObject o => o,
            JsonValue v when v.TryGetValue<string>(out var s) && s.TrimStart().StartsWith('{') => JsonNode.Parse(s) as JsonObject,
            _ => null,
        };

        var facts = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var row in (rows?["contentData"] as JsonArray ?? []).OfType<JsonObject>())
        {
            if (Text(row, "label") is { } label && Text(row, "value") is { } value)
            {
                facts.TryAdd(label, value);
            }
        }

        return facts;
    }

    /// <summary>The first paragraph of a rich text, as plain text: the case's one-line summary.</summary>
    private static string? FirstParagraph(string? html)
    {
        if (html is null)
        {
            return null;
        }

        var match = Regex.Match(html, @"<p[^>]*>(.*?)</p>", RegexOptions.Singleline | RegexOptions.IgnoreCase);
        var text = Regex.Replace(match.Success ? match.Groups[1].Value : html, "<[^>]+>", string.Empty);
        return System.Net.WebUtility.HtmlDecode(text).Trim();
    }
}
