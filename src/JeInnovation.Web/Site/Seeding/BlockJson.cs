using Umbraco.Cms.Core.Models.Blocks;
using Umbraco.Cms.Core.Serialization;

namespace JeInnovation.Web.Site.Seeding;

/// <summary>
///     One property on a block: its alias and the value as Umbraco stores it.
/// </summary>
public record Field(string Alias, object? Value);

/// <summary>
///     Builds the value of a Block List property. Used only by <see cref="ContentAuthor" />, the
///     one-off that writes the site's pages so the uSync snapshot can be exported from them.
///     <para>
///         The envelope is built from Umbraco's own <see cref="BlockListValue" /> and serialised with
///         Umbraco's own serializer, so the shape cannot drift from what the block list editor reads.
///     </para>
/// </summary>
public class BlockJson
{
    private readonly List<BlockListLayoutItem> _layout = [];
    private readonly List<BlockItemData> _content = [];
    private readonly List<BlockItemData> _settings = [];
    private readonly List<BlockItemVariation> _expose = [];

    /// <summary>Adds a block, with the section label and wrapper settings an editor would set.</summary>
    public BlockJson Add(
        Guid contentTypeKey,
        string contentTypeAlias,
        IEnumerable<Field> fields,
        BlockSettings? settings = null)
    {
        var contentKey = Guid.NewGuid();
        _content.Add(Item(contentKey, contentTypeKey, contentTypeAlias, fields));

        Guid? settingsKey = null;
        if (settings is not null)
        {
            settingsKey = Guid.NewGuid();
            _settings.Add(Item(
                settingsKey.Value,
                settings.ContentTypeKey,
                SiteSchema.BlockSettingsAlias,
                settings.Fields()));
        }

        _layout.Add(new BlockListLayoutItem { ContentKey = contentKey, SettingsKey = settingsKey });

        // Umbraco 15+ publishes a block only when it is exposed for the culture; an unexposed
        // block is stored but renders as nothing.
        _expose.Add(new BlockItemVariation(contentKey, null, null));

        return this;
    }

    /// <summary>The property value, ready for <c>IContent.SetValue</c>.</summary>
    public string ToJson(IJsonSerializer serializer)
        => serializer.Serialize(new BlockListValue(_layout)
        {
            ContentData = _content,
            SettingsData = _settings,
            Expose = _expose,
        });

    /// <summary>True when nothing was added, so an empty property can be left unset.</summary>
    public bool IsEmpty => _layout.Count == 0;

    private static BlockItemData Item(
        Guid key,
        Guid contentTypeKey,
        string contentTypeAlias,
        IEnumerable<Field> fields)
        => new()
        {
            Key = key,
            ContentTypeKey = contentTypeKey,
            ContentTypeAlias = contentTypeAlias,
            Values = fields
                .Where(f => f.Value is not null)
                .Select(f => new BlockPropertyValue { Alias = f.Alias, Value = f.Value })
                .ToList(),
        };
}

/// <summary>
///     The wrapper settings on a block: the section label, whether to hide the rule, the background
///     flavour and an anchor id.
/// </summary>
public record BlockSettings(
    Guid ContentTypeKey,
    string? Label = null,
    bool HideRule = false,
    string? Background = null,
    string? AnchorId = null)
{
    public IEnumerable<Field> Fields()
    {
        yield return new Field(SiteSchema.Props.Label, Label);
        yield return new Field(SiteSchema.Props.HideRule, HideRule ? "1" : null);
        yield return new Field(SiteSchema.Props.Background, Background);
        yield return new Field(SiteSchema.Props.AnchorId, AnchorId);
    }
}
