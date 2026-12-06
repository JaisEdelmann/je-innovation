using System.Text.Json;
using System.Text.Json.Nodes;
using UmbracoBlockList = Umbraco.Cms.Core.PropertyEditors.BlockListConfiguration;

namespace JeInnovation.Web.Site.Blocks;

/// <summary>
///     One block in a Block List: the element type that holds the editor's content, the element
///     type that holds the block's settings (label, rule, background, anchor), and the label the
///     backoffice shows for each block of this kind in the list.
/// </summary>
/// <param name="Label">
///     A UFM template such as <c>"Kort · {=title}"</c>, so a list of cards reads "Kort · Hosting",
///     "Kort · Support" instead of "Kort" eight times. Null leaves Umbraco's default, the type's name.
/// </param>
public record BlockDefinition(Guid ContentElementTypeKey, Guid? SettingsElementTypeKey, string? Label = null);

/// <summary>
///     Builds and maintains the <c>ConfigurationData</c> dictionary for a Block List data type.
///     <para>
///         The blocks are written as JSON objects, not as Umbraco's <c>BlockConfiguration</c> class:
///         that class only knows the two element type keys, while the backoffice stores more on each
///         block - the label among them - and Umbraco hands the stored configuration back as a
///         <see cref="JsonArray" />. Working on the JSON is what lets a label, or anything else the
///         editor sets in the backoffice, survive the seeder.
///     </para>
/// </summary>
public static class BlockListConfig
{
    private const string BlocksKey = "blocks";
    private const string ValidationLimitKey = "validationLimit";
    private const string ContentKey = "contentElementTypeKey";
    private const string SettingsKey = "settingsElementTypeKey";
    private const string LabelKey = "label";

    public static IDictionary<string, object> Build(
        IReadOnlyList<BlockDefinition> blocks,
        int? min = null,
        int? max = null)
    {
        var config = new Dictionary<string, object>
        {
            [BlocksKey] = new JsonArray(blocks.Select(Entry).ToArray<JsonNode?>()),
        };

        // Only written when asked for: an unset limit must stay unset rather than becoming 0..0,
        // which would stop the editor adding any block at all.
        if (min is not null || max is not null)
        {
            config[ValidationLimitKey] = new UmbracoBlockList.NumberRange { Min = min, Max = max };
        }

        return config;
    }

    /// <summary>
    ///     The configuration an existing Block List data type needs so that every block in
    ///     <paramref name="blocks" /> is available and labelled, or <c>null</c> when it already is.
    ///     <para>
    ///         A data type is created once and then left alone, so without this a block added later
    ///         would never reach the editor's block picker, and a label added later would never reach
    ///         the list. Every block already in the data type is kept exactly as stored - its order,
    ///         its settings and any label the editor gave it - and only what is missing is added: a
    ///         missing block is appended, and a block with no label gets ours.
    ///     </para>
    /// </summary>
    public static IDictionary<string, object>? Merge(
        IDictionary<string, object> existing,
        IReadOnlyList<BlockDefinition> blocks)
    {
        var current = existing.TryGetValue(BlocksKey, out var value) ? ToJson(value) : new JsonArray();
        var changed = false;

        foreach (var block in blocks)
        {
            var entry = current.OfType<JsonObject>().FirstOrDefault(e => KeyOf(e) == block.ContentElementTypeKey);

            if (entry is null)
            {
                current.Add(Entry(block));
                changed = true;
            }
            else if (block.Label is not null && string.IsNullOrWhiteSpace(LabelOf(entry)))
            {
                entry[LabelKey] = block.Label;
                changed = true;
            }
        }

        return changed ? new Dictionary<string, object>(existing) { [BlocksKey] = current } : null;
    }

    private static JsonObject Entry(BlockDefinition block)
    {
        var entry = new JsonObject
        {
            [ContentKey] = block.ContentElementTypeKey.ToString(),
            [SettingsKey] = block.SettingsElementTypeKey?.ToString(),
        };

        if (block.Label is not null)
        {
            entry[LabelKey] = block.Label;
        }

        return entry;
    }

    /// <summary>
    ///     The stored blocks as a detached, editable copy, whatever form Umbraco handed them over in:
    ///     a <see cref="JsonArray" /> from the database, or the typed array an older seeder wrote.
    /// </summary>
    private static JsonArray ToJson(object? value) => value switch
    {
        JsonArray array => (JsonArray)array.DeepClone(),
        JsonElement element => JsonNode.Parse(element.GetRawText()) as JsonArray ?? new JsonArray(),
        string json => JsonNode.Parse(json) as JsonArray ?? new JsonArray(),
        UmbracoBlockList.BlockConfiguration[] typed => new JsonArray(typed
            .Select(b => Entry(new BlockDefinition(b.ContentElementTypeKey, b.SettingsElementTypeKey)))
            .ToArray<JsonNode?>()),
        _ => new JsonArray(),
    };

    private static Guid? KeyOf(JsonObject entry) =>
        entry[ContentKey]?.GetValue<string>() is { } key && Guid.TryParse(key, out var guid) ? guid : null;

    private static string? LabelOf(JsonObject entry) =>
        entry[LabelKey] is JsonValue label && label.TryGetValue<string>(out var text) ? text : null;
}
