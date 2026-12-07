using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;

namespace JeInnovation.Web.Site.Seeding;

/// <summary>
///     ChaiChai Studio decided on 2026-12-07 not to have a website made after all, so the reference
///     comes off the site: its case on Referencer and its review on the front page. This runs once
///     over the front page and the pages under it. A block is dropped when its heading or name is
///     the customer's name - in the page's own blocks and in the rows inside them, such as the
///     reviews. The numbered labels left on the page ("03 · …") are counted again from 01.
/// </summary>
public sealed class DroppedReference(IContentService contentService, IKeyValueService keyValueService, ILogger logger)
{
    internal const string DoneKey = "JeInnovation.Seed.DroppedReference.ChaiChai";
    public const string Customer = "ChaiChai Studio";

    private static readonly string[] NameAliases = ["heading", "name"];
    private static readonly Regex Numbered = new(@"^\d{2} · ", RegexOptions.CultureInvariant);

    public void RemoveOnce(IContent home)
    {
        if (keyValueService.GetValue(DoneKey) is not null)
        {
            return;
        }

        var pages = new List<IContent> { home };
        pages.AddRange(contentService.GetPagedChildren(home.Id, 0, 200, out _));

        var changed = new List<string>();
        foreach (var page in pages)
        {
            if (page.GetValue<string>(SiteSchema.Props.Blocks) is not { Length: > 0 } raw
                || Strip(raw, Customer) is not { } stripped)
            {
                continue;
            }

            page.SetValue(SiteSchema.Props.Blocks, stripped);
            contentService.Save(page);
            if (page.Published)
            {
                contentService.Publish(page, ["*"]);
            }

            changed.Add(page.Name ?? page.Key.ToString());
        }

        keyValueService.SetValue(DoneKey, DateTime.UtcNow.ToString("O"));
        logger.LogInformation("Took {Customer} off {Pages}.", Customer, changed.Count == 0 ? "no page" : string.Join(", ", changed));
    }

    /// <summary>The block list without the customer's blocks, or null when it had none.</summary>
    public static string? Strip(string raw, string customer)
        => JsonNode.Parse(raw) is JsonObject root && StripList(root, customer) ? root.ToJsonString() : null;

    private static bool StripList(JsonObject root, string customer)
    {
        if (root["contentData"] is not JsonArray content)
        {
            return false;
        }

        var changed = false;
        var doomed = new List<JsonObject>();
        foreach (var block in content.OfType<JsonObject>())
        {
            if (block["values"] is not JsonArray values)
            {
                continue;
            }

            if (values.OfType<JsonObject>().Any(v => NameAliases.Contains((string?)v["alias"])
                                                     && v["value"] is JsonValue s && s.TryGetValue<string>(out var text)
                                                     && text == customer))
            {
                doomed.Add(block);
                continue;
            }

            // Rows inside a block (the reviews, say) are a block list of their own.
            foreach (var value in values.OfType<JsonObject>())
            {
                switch (value["value"])
                {
                    case JsonObject nested when StripList(nested, customer):
                        changed = true;
                        break;
                    case JsonValue text when text.TryGetValue<string>(out var json)
                                             && json.TrimStart().StartsWith('{') && json.Contains("contentData")
                                             && JsonNode.Parse(json) is JsonObject parsed && StripList(parsed, customer):
                        value["value"] = parsed.ToJsonString();
                        changed = true;
                        break;
                }
            }
        }

        if (doomed.Count == 0)
        {
            return changed;
        }

        var keys = doomed.Select(b => ((string?)b["key"])?.ToLowerInvariant()).ToHashSet();
        foreach (var b in doomed)
        {
            content.Remove(b);
        }

        var settingsKeys = new HashSet<string?>();
        var order = new List<string?>();
        if (root["layout"] is JsonObject layout)
        {
            foreach (var list in layout.Select(kv => kv.Value).OfType<JsonArray>())
            {
                foreach (var item in list.OfType<JsonObject>().ToList())
                {
                    var settingsKey = ((string?)item["settingsKey"])?.ToLowerInvariant();
                    if (keys.Contains(((string?)item["contentKey"])?.ToLowerInvariant()))
                    {
                        settingsKeys.Add(settingsKey);
                        list.Remove(item);
                    }
                    else
                    {
                        order.Add(settingsKey);
                    }
                }
            }
        }

        if (root["settingsData"] is JsonArray settings)
        {
            foreach (var s in settings.OfType<JsonObject>().Where(s => settingsKeys.Contains(((string?)s["key"])?.ToLowerInvariant())).ToList())
            {
                settings.Remove(s);
            }

            Renumber(settings, order);
        }

        if (root["expose"] is JsonArray expose)
        {
            foreach (var e in expose.OfType<JsonObject>().Where(e => keys.Contains(((string?)e["contentKey"])?.ToLowerInvariant())).ToList())
            {
                expose.Remove(e);
            }
        }

        return true;
    }

    /// <summary>"01 · Frisørsalon", "03 · Motorsport" becomes "01 · …", "02 · …", in page order.</summary>
    private static void Renumber(JsonArray settings, List<string?> order)
    {
        var byKey = settings.OfType<JsonObject>()
            .Where(s => s["key"] is not null)
            .ToDictionary(s => ((string?)s["key"])!.ToLowerInvariant());

        var n = 0;
        foreach (var key in order)
        {
            if (key is null || byKey.TryGetValue(key, out var s) is false || s["values"] is not JsonArray values)
            {
                continue;
            }

            foreach (var v in values.OfType<JsonObject>().Where(v => (string?)v["alias"] == SiteSchema.Props.Label))
            {
                if (v["value"] is JsonValue jv && jv.TryGetValue<string>(out var label) && Numbered.IsMatch(label))
                {
                    v["value"] = $"{++n:00} · {label[5..]}";
                }
            }
        }
    }
}
