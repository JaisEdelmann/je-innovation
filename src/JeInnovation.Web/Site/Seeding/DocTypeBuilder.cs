using JeInnovation.Web.Site.Blocks;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.PropertyEditors;
using Umbraco.Cms.Core.Serialization;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.OperationStatus;
using Umbraco.Cms.Core.Strings;

namespace JeInnovation.Web.Site.Seeding;

/// <summary>
///     Makes creating data types, element types, property types and document types a compact call.
///     Used by <see cref="SiteSeedHandler" /> during first-boot seeding. Every method is idempotent,
///     so the seeder can run on every boot without touching an install that already has its schema.
/// </summary>
public class DocTypeBuilder
{
    private static readonly Guid UserKey = Constants.Security.SuperUserKey;

    /// <summary>
    ///     The seventeen block element types, in the order the editor meets them in the block picker.
    ///     Each one has a partial of the same name in <c>Views/Partials/blocklist/</c>; a unit test
    ///     fails if the two lists ever disagree.
    /// </summary>
    public static readonly IReadOnlyList<string> BlockAliases =
    [
        "heroBlock",
        "textImagesBlock",
        "showcaseBlock",
        "featureSplitBlock",
        "cardGridBlock",
        "priceCardsBlock",
        "quoteBlock",
        "imageBandBlock",
        "reviewsBlock",
        "galleryBlock",
        "timelineBlock",
        "valuesBlock",
        "faqBlock",
        "anchorMenuBlock",
        "contactBlock",
        "ctaBlock",
        "cookieListBlock",
    ];

    private readonly IContentTypeService _contentTypeService;
    private readonly IDataTypeService _dataTypeService;
    private readonly PropertyEditorCollection _propertyEditors;
    private readonly IConfigurationEditorJsonSerializer _serializer;
    private readonly IShortStringHelper _shortStringHelper;
    private readonly ITemplateService _templateService;
    private readonly string _viewsPath;

    public DocTypeBuilder(
        IContentTypeService contentTypeService,
        IDataTypeService dataTypeService,
        ITemplateService templateService,
        IShortStringHelper shortStringHelper,
        PropertyEditorCollection propertyEditors,
        IConfigurationEditorJsonSerializer serializer,
        string viewsPath)
    {
        _contentTypeService = contentTypeService;
        _dataTypeService = dataTypeService;
        _templateService = templateService;
        _shortStringHelper = shortStringHelper;
        _propertyEditors = propertyEditors;
        _serializer = serializer;
        _viewsPath = viewsPath;
    }

    /// <summary>
    ///     Default content written for a generated template when no Razor file is on disk yet.
    /// </summary>
    public const string DefaultTemplateContent =
        "@inherits Umbraco.Cms.Web.Common.Views.UmbracoViewPage\r\n@{\r\n\tLayout = null;\r\n}\r\n";

    /// <summary>Gets a built-in data type by its well-known key. Throws when missing.</summary>
    public async Task<IDataType> DataTypeAsync(Guid key)
        => await _dataTypeService.GetAsync(key)
           ?? throw new InvalidOperationException($"Built-in data type {key} was not found.");

    /// <summary>Gets a data type by name, or null when it does not exist.</summary>
    public Task<IDataType?> FindDataTypeAsync(string name) => _dataTypeService.GetAsync(name);

    /// <summary>
    ///     Creates a data type derived from an existing one (same editor + editor UI), with the
    ///     supplied configuration merged on top of the source configuration. Idempotent: returns the
    ///     existing data type when one with <paramref name="name" /> already exists.
    /// </summary>
    /// <summary>
    ///     Adds dropdown items that a later release introduced (e.g. "referencer" on Kortlayout) to a
    ///     dropdown that already exists. Items the editor added stay; nothing is removed or reordered.
    /// </summary>
    public async Task<IDataType> EnsureDropdownItemsAsync(IDataType dataType, IReadOnlyList<string> items)
    {
        var current = dataType.ConfigurationData.TryGetValue("items", out var raw) ? DropdownItems(raw) : [];
        if (current.Count == 0)
        {
            // Could not read what is there: better to leave it than to risk doubling every item.
            return dataType;
        }

        var missing = items.Where(i => current.Contains(i, StringComparer.Ordinal) is false).ToArray();
        if (missing.Length == 0)
        {
            return dataType;
        }

        var config = new Dictionary<string, object>(dataType.ConfigurationData) { ["items"] = current.Concat(missing).ToList() };
        dataType.ConfigurationData = config;
        Attempt<IDataType, DataTypeOperationStatus> update = await _dataTypeService.UpdateAsync(dataType, UserKey);
        if (update.Success is false)
        {
            throw new InvalidOperationException($"Could not add {string.Join(", ", missing)} to '{dataType.Name}': {update.Status}.");
        }

        return update.Result;
    }

    /// <summary>The items of a dropdown's configuration, whatever shape the serializer left them in.</summary>
    public static List<string> DropdownItems(object? raw) => raw switch
    {
        null => [],
        string s when s.TrimStart().StartsWith('[') => System.Text.Json.JsonSerializer.Deserialize<List<object>>(s)!.Select(Item).ToList(),
        string s => [s],
        System.Text.Json.JsonElement { ValueKind: System.Text.Json.JsonValueKind.Array } e => e.EnumerateArray().Select(x => Item(x)).ToList(),
        System.Collections.IEnumerable list => list.Cast<object?>().Select(Item).ToList(),
        _ => [raw.ToString() ?? string.Empty],
    };

    private static string Item(object? o) => o switch
    {
        System.Text.Json.JsonElement { ValueKind: System.Text.Json.JsonValueKind.String } e => e.GetString() ?? string.Empty,
        System.Text.Json.JsonElement e when e.ValueKind == System.Text.Json.JsonValueKind.Object && e.TryGetProperty("value", out var v) => v.ToString(),
        System.Text.Json.Nodes.JsonValue v => v.ToString(),
        _ => o?.ToString() ?? string.Empty,
    };

    public async Task<IDataType> EnsureDataTypeAsync(
        string name,
        Guid basedOnKey,
        IDictionary<string, object> configuration)
    {
        IDataType? existing = await _dataTypeService.GetAsync(name);
        if (existing is not null)
        {
            return existing;
        }

        IDataType source = await DataTypeAsync(basedOnKey);

        if (_propertyEditors.TryGet(source.EditorAlias, out IDataEditor? editor) is false || editor is null)
        {
            throw new InvalidOperationException($"No property editor registered for alias '{source.EditorAlias}'.");
        }

        var config = new Dictionary<string, object>(source.ConfigurationData);
        foreach (KeyValuePair<string, object> pair in configuration)
        {
            config[pair.Key] = pair.Value;
        }

        var dataType = new DataType(editor, _serializer, Constants.System.Root)
        {
            Name = name,
            EditorUiAlias = source.EditorUiAlias,
            ConfigurationData = config,
        };

        Attempt<IDataType, DataTypeOperationStatus> attempt = await _dataTypeService.CreateAsync(dataType, UserKey);
        if (attempt.Success is false)
        {
            throw new InvalidOperationException($"Could not create data type '{name}': {attempt.Status}.");
        }

        return attempt.Result;
    }

    /// <summary>
    ///     Points an existing data type at a given backoffice UI with exactly this configuration -
    ///     for the site's own field editors in <c>wwwroot/App_Plugins</c>, whose settings are part of
    ///     the design rather than something the editor tunes. Saves only when something differs, so
    ///     it is safe on every boot, and it never changes the property editor (the stored value).
    /// </summary>
    public async Task<IDataType> SyncDataTypeUiAsync(
        IDataType dataType,
        string editorUiAlias,
        IDictionary<string, object> configuration)
    {
        static string Canonical(IDictionary<string, object> config) =>
            System.Text.Json.JsonSerializer.Serialize(config.OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .ToDictionary(pair => pair.Key, pair => pair.Value));

        if (dataType.EditorUiAlias == editorUiAlias && Canonical(dataType.ConfigurationData) == Canonical(configuration))
        {
            return dataType;
        }

        dataType.EditorUiAlias = editorUiAlias;
        dataType.ConfigurationData = new Dictionary<string, object>(configuration);

        Attempt<IDataType, DataTypeOperationStatus> update = await _dataTypeService.UpdateAsync(dataType, UserKey);
        if (update.Success is false)
        {
            throw new InvalidOperationException($"Could not update data type '{dataType.Name}': {update.Status}.");
        }

        return update.Result;
    }

    /// <summary>
    ///     The backoffice UI that edits a Block List. Umbraco ships no Block List data type out of
    ///     the box - unlike Textstring or Dropdown there is no built-in GUID to copy - so one is
    ///     created from the property editor, and the UI alias has to be named explicitly.
    /// </summary>
    private const string BlockListEditorUiAlias = "Umb.PropertyEditorUi.BlockList";

    /// <summary>
    ///     Creates a Block List data type over the supplied blocks. Idempotent by name, so an
    ///     install that already has it keeps the editor's own changes to it.
    /// </summary>
    /// <param name="name">Data type name, e.g. "Sidens blokke".</param>
    /// <param name="blocks">Content and settings element types, in picker order.</param>
    /// <param name="min">Minimum number of blocks, or null for no lower limit.</param>
    /// <param name="max">Maximum number of blocks, or null for no upper limit.</param>
    public async Task<IDataType> EnsureBlockListAsync(
        string name,
        IReadOnlyList<BlockDefinition> blocks,
        int? min = null,
        int? max = null)
    {
        var dataType = await EnsureDataTypeFromEditorAsync(
            name,
            Constants.PropertyEditors.Aliases.BlockList,
            BlockListEditorUiAlias,
            BlockListConfig.Build(blocks, min, max));

        // The data type is only created once, so a block added in a later release would get an
        // element type and never reach the editor's block picker. Merge returns null when there is
        // nothing to add, which is every ordinary boot.
        if (BlockListConfig.Merge(dataType.ConfigurationData, blocks) is { } merged)
        {
            dataType.ConfigurationData = merged;

            Attempt<IDataType, DataTypeOperationStatus> update =
                await _dataTypeService.UpdateAsync(dataType, UserKey);

            if (update.Success is false)
            {
                throw new InvalidOperationException(
                    $"Could not add the missing blocks to '{name}': {update.Status}.");
            }

            return update.Result;
        }

        return dataType;
    }

    /// <summary>
    ///     Creates a data type straight from a property editor alias, for editors that Umbraco does
    ///     not ship a ready-made data type for. Idempotent by name.
    /// </summary>
    public async Task<IDataType> EnsureDataTypeFromEditorAsync(
        string name,
        string editorAlias,
        string editorUiAlias,
        IDictionary<string, object> configuration)
    {
        IDataType? existing = await _dataTypeService.GetAsync(name);
        if (existing is not null)
        {
            return existing;
        }

        if (_propertyEditors.TryGet(editorAlias, out IDataEditor? editor) is false || editor is null)
        {
            throw new InvalidOperationException($"No property editor registered for alias '{editorAlias}'.");
        }

        var dataType = new DataType(editor, _serializer, Constants.System.Root)
        {
            Name = name,
            EditorUiAlias = editorUiAlias,
            ConfigurationData = new Dictionary<string, object>(configuration),
        };

        Attempt<IDataType, DataTypeOperationStatus> attempt = await _dataTypeService.CreateAsync(dataType, UserKey);
        if (attempt.Success is false)
        {
            throw new InvalidOperationException($"Could not create data type '{name}': {attempt.Status}.");
        }

        return attempt.Result;
    }

    /// <summary>
    ///     Creates a property type definition (not yet attached to a document type).
    /// </summary>
    /// <param name="description">
    ///     The help text under the field in the backoffice. This is where an editor is told what a
    ///     blank field falls back to, and what a machine-readable dropdown value means - so it is
    ///     not optional decoration on any field whose behaviour is not obvious from its caption.
    /// </param>
    public PropertyType Prop(
        string alias,
        string name,
        IDataType dataType,
        bool mandatory = false,
        string? description = null)
        => new(_shortStringHelper, dataType, alias)
        {
            Name = name,
            Mandatory = mandatory,
            Description = description,
        };

    /// <summary>
    ///     Creates an element type - a document type that exists only inside a Block List, with no
    ///     template and no place in the content tree. Idempotent: returns the existing type when the
    ///     alias is taken.
    /// </summary>
    /// <param name="alias">Element type alias; also the name of its rendering partial.</param>
    /// <param name="name">What the editor sees in the block picker.</param>
    /// <param name="icon">Backoffice icon, e.g. "icon-picture".</param>
    /// <param name="groups">Property groups, in order: tab alias, Danish caption, properties.</param>
    public async Task<IContentType> CreateElementAsync(
        string alias,
        string name,
        string icon,
        (string GroupAlias, string GroupName, PropertyType[] Props)[] groups)
    {
        IContentType? existing = _contentTypeService.Get(alias);
        if (existing is not null)
        {
            return existing;
        }

        var contentType = new ContentType(_shortStringHelper, Constants.System.Root)
        {
            Alias = alias,
            Name = name,
            Icon = icon,
            AllowedAsRoot = false,
            IsElement = true,
        };

        AddGroups(contentType, groups);

        Attempt<ContentTypeOperationStatus> attempt = await _contentTypeService.CreateAsync(contentType, UserKey);
        if (attempt.Success is false)
        {
            throw new InvalidOperationException($"Could not create element type '{alias}': {attempt.Result}.");
        }

        return _contentTypeService.Get(alias)
               ?? throw new InvalidOperationException($"Element type '{alias}' was not found after creation.");
    }

    /// <summary>
    ///     Creates and saves a document type. Idempotent: returns the existing type when the alias is
    ///     taken.
    /// </summary>
    /// <param name="alias">Document type alias.</param>
    /// <param name="name">Backoffice name.</param>
    /// <param name="allowedAtRoot">Whether the type may be created at content root.</param>
    /// <param name="templateAlias">Template alias to create/attach, or null for template-less types.</param>
    /// <param name="composition">Optional composition to add.</param>
    /// <param name="groups">
    ///     Property groups, in order; each is an English tab alias, the Danish caption shown to
    ///     editors, and the group's property types. The alias is passed explicitly rather than derived
    ///     from the caption, so a Danish caption ("Indhold") still yields an English alias ("content").
    /// </param>
    /// <param name="allowedChildren">Document types allowed beneath this one (must already exist).</param>
    public async Task<IContentType> CreateAsync(
        string alias,
        string name,
        bool allowedAtRoot,
        string? templateAlias,
        IContentType? composition,
        (string GroupAlias, string GroupName, PropertyType[] Props)[] groups,
        params IContentType[] allowedChildren)
    {
        IContentType? existing = _contentTypeService.Get(alias);
        if (existing is not null)
        {
            return existing;
        }

        var contentType = new ContentType(_shortStringHelper, Constants.System.Root)
        {
            Alias = alias,
            Name = name,
            AllowedAsRoot = allowedAtRoot,
            Icon = "icon-document",
        };

        if (composition is not null)
        {
            contentType.AddContentType(composition);
        }

        AddGroups(contentType, groups);

        if (allowedChildren.Length > 0)
        {
            contentType.AllowedContentTypes =
                allowedChildren.Select((c, i) => new ContentTypeSort(c.Key, i, c.Alias)).ToList();
        }

        if (templateAlias is not null)
        {
            ITemplate template = await EnsureTemplateAsync(name, templateAlias);
            contentType.AllowedTemplates = new[] { template };
            contentType.SetDefaultTemplate(template);
        }

        Attempt<ContentTypeOperationStatus> attempt =
            await _contentTypeService.CreateAsync(contentType, UserKey);
        if (attempt.Success is false)
        {
            throw new InvalidOperationException($"Could not create document type '{alias}': {attempt.Result}.");
        }

        // Re-read so the caller always gets an instance with a persisted id/key.
        return _contentTypeService.Get(alias)
               ?? throw new InvalidOperationException($"Document type '{alias}' was not found after creation.");
    }

    /// <summary>
    ///     Brings the fields of an already-saved document type up to date with what the seeder now
    ///     defines: caption, help text and data type, matched by alias. A document type is only
    ///     created once, so without this a better help text or a field that gained a character
    ///     counter would never reach an install that already booted. Values are kept - this only
    ///     moves a field to a data type on the same editor. Saves only when something differs.
    /// </summary>
    public async Task SyncPropertiesAsync(IContentType contentType, IEnumerable<PropertyType> desired)
    {
        var changed = false;

        foreach (PropertyType want in desired)
        {
            IPropertyType? have = contentType.PropertyTypes.FirstOrDefault(p => p.Alias == want.Alias);
            if (have is null)
            {
                continue;
            }

            if (have.Name != want.Name || have.Description != want.Description || have.DataTypeKey != want.DataTypeKey)
            {
                have.Name = want.Name;
                have.Description = want.Description;
                have.DataTypeId = want.DataTypeId;
                have.DataTypeKey = want.DataTypeKey;
                changed = true;
            }
        }

        if (changed is false)
        {
            return;
        }

        Attempt<ContentTypeOperationStatus> attempt = await _contentTypeService.UpdateAsync(contentType, UserKey);
        if (attempt.Success is false)
        {
            throw new InvalidOperationException($"Could not update the fields of '{contentType.Alias}': {attempt.Result}.");
        }
    }

    /// <summary>
    ///     Adds a tab to an already-saved document type, with whichever of its fields are missing,
    ///     after the tabs it already has. A document type is only created once, so this is how a tab
    ///     added in a later release reaches an install that already booted. No-op when every field is
    ///     there.
    /// </summary>
    public async Task EnsureTabAsync(IContentType contentType, string groupAlias, string groupName, PropertyType[] props)
    {
        PropertyType[] missing = props.Where(p => contentType.PropertyTypeExists(p.Alias) is false).ToArray();
        if (missing.Length == 0)
        {
            return;
        }

        var tabOrder = contentType.PropertyGroups.Count == 0 ? 0 : contentType.PropertyGroups.Max(g => g.SortOrder) + 1;
        var existingInTab = contentType.PropertyGroups.FirstOrDefault(g => g.Alias == groupAlias)?.PropertyTypes.Count ?? 0;

        var sortOrder = existingInTab;
        foreach (PropertyType prop in missing)
        {
            prop.SortOrder = sortOrder++;
            contentType.AddPropertyType(prop, groupAlias, groupName);
        }

        PropertyGroup? group = contentType.PropertyGroups.FirstOrDefault(g => g.Alias == groupAlias);
        if (group is not null && existingInTab == 0)
        {
            group.Type = PropertyGroupType.Tab;
            group.SortOrder = tabOrder;
        }

        Attempt<ContentTypeOperationStatus> attempt = await _contentTypeService.UpdateAsync(contentType, UserKey);
        if (attempt.Success is false)
        {
            throw new InvalidOperationException($"Could not add the '{groupName}' tab to '{contentType.Alias}': {attempt.Result}.");
        }
    }

    /// <summary>
    ///     Removes fields the site no longer uses from an already-saved document type, so the editor
    ///     is not left with a box that does nothing. No-op when none of them is there.
    /// </summary>
    public async Task RemovePropertiesAsync(IContentType contentType, params string[] aliases)
    {
        var present = aliases.Where(contentType.PropertyTypeExists).ToArray();
        if (present.Length == 0)
        {
            return;
        }

        foreach (var alias in present)
        {
            contentType.RemovePropertyType(alias);
        }

        Attempt<ContentTypeOperationStatus> attempt = await _contentTypeService.UpdateAsync(contentType, UserKey);
        if (attempt.Success is false)
        {
            throw new InvalidOperationException($"Could not remove retired fields from '{contentType.Alias}': {attempt.Result}.");
        }
    }

    /// <summary>
    ///     Moves fields to the top of a tab, in the order given, with the tab's other fields after
    ///     them. A field added in a later release otherwise lands wherever it was first put - at the
    ///     bottom of a tab, or on a tab of its own - and this is how it reaches the right place on an
    ///     install that already booted. Values are kept. A tab the fields leave empty is removed.
    ///     Saves only when something differs.
    /// </summary>
    public async Task PlaceFirstInTabAsync(IContentType contentType, string groupAlias, params string[] aliases)
    {
        var changed = false;
        var leftBehind = new HashSet<string>();

        foreach (var alias in aliases.Where(contentType.PropertyTypeExists))
        {
            var from = contentType.PropertyGroups.FirstOrDefault(g => g.PropertyTypes?.Contains(alias) is true)?.Alias;
            if (from != groupAlias && contentType.MovePropertyType(alias, groupAlias))
            {
                leftBehind.Add(from ?? string.Empty);
                changed = true;
            }
        }

        PropertyGroup? group = contentType.PropertyGroups.FirstOrDefault(g => g.Alias == groupAlias);
        if (group?.PropertyTypes is not null)
        {
            IPropertyType[] ordered = group.PropertyTypes
                .OrderBy(p => Array.IndexOf(aliases, p.Alias) is var i and >= 0 ? i : aliases.Length)
                .ThenBy(p => p.SortOrder)
                .ToArray();

            for (var i = 0; i < ordered.Length; i++)
            {
                if (ordered[i].SortOrder != i)
                {
                    ordered[i].SortOrder = i;
                    changed = true;
                }
            }
        }

        foreach (PropertyGroup empty in contentType.PropertyGroups
                     .Where(g => leftBehind.Contains(g.Alias) && g.PropertyTypes?.Count is null or 0).ToArray())
        {
            contentType.RemovePropertyGroup(empty.Alias);
            changed = true;
        }

        if (changed is false)
        {
            return;
        }

        Attempt<ContentTypeOperationStatus> attempt = await _contentTypeService.UpdateAsync(contentType, UserKey);
        if (attempt.Success is false)
        {
            throw new InvalidOperationException($"Could not reorder the '{groupAlias}' tab of '{contentType.Alias}': {attempt.Result}.");
        }
    }

    /// <summary>
    ///     Replaces the allowed children of an already-saved document type. Useful when a parent must
    ///     be created before its children exist.
    /// </summary>
    public async Task SetAllowedChildrenAsync(IContentType parent, params IContentType[] allowedChildren)
    {
        parent.AllowedContentTypes =
            allowedChildren.Select((c, i) => new ContentTypeSort(c.Key, i, c.Alias)).ToList();

        Attempt<ContentTypeOperationStatus> attempt = await _contentTypeService.UpdateAsync(parent, UserKey);
        if (attempt.Success is false)
        {
            throw new InvalidOperationException(
                $"Could not update allowed children of '{parent.Alias}': {attempt.Result}.");
        }
    }

    /// <summary>
    ///     Appends a single allowed child to an already-saved document type, keeping the existing
    ///     ones. No-op when the child is already allowed, so it is safe to call on every boot.
    /// </summary>
    public async Task AllowChildAsync(IContentType parent, IContentType child)
    {
        var sorts = parent.AllowedContentTypes?.ToList() ?? [];
        if (sorts.Any(s => string.Equals(s.Alias, child.Alias, StringComparison.Ordinal)))
        {
            return;
        }

        sorts.Add(new ContentTypeSort(child.Key, sorts.Count, child.Alias));
        parent.AllowedContentTypes = sorts;

        Attempt<ContentTypeOperationStatus> attempt = await _contentTypeService.UpdateAsync(parent, UserKey);
        if (attempt.Success is false)
        {
            throw new InvalidOperationException(
                $"Could not allow '{child.Alias}' under '{parent.Alias}': {attempt.Result}.");
        }
    }

    /// <summary>Sets the backoffice icon of a document type. Idempotent.</summary>
    public async Task SetIconAsync(IContentType contentType, string icon)
    {
        if (string.Equals(contentType.Icon, icon, StringComparison.Ordinal))
        {
            return;
        }

        contentType.Icon = icon;

        Attempt<ContentTypeOperationStatus> attempt = await _contentTypeService.UpdateAsync(contentType, UserKey);
        if (attempt.Success is false)
        {
            throw new InvalidOperationException($"Could not set the icon of '{contentType.Alias}': {attempt.Result}.");
        }
    }

    /// <summary>
    ///     Turns a document type into a collection: its children are shown as a sortable list instead
    ///     of expanding the content tree. In 17.x this is <see cref="IContentTypeBase.ListView" /> -
    ///     the key of a List View data type - rather than the old boolean <c>IsContainer</c>.
    ///     Idempotent.
    /// </summary>
    public async Task SetListViewAsync(IContentType contentType, Guid listViewKey)
    {
        if (contentType.ListView == listViewKey)
        {
            return;
        }

        contentType.ListView = listViewKey;

        Attempt<ContentTypeOperationStatus> attempt = await _contentTypeService.UpdateAsync(contentType, UserKey);
        if (attempt.Success is false)
        {
            throw new InvalidOperationException(
                $"Could not set the list view on '{contentType.Alias}': {attempt.Result}.");
        }
    }

    /// <summary>
    ///     Ensures a template exists without attaching it to any document type. Used to pre-create the
    ///     shared "master" layout before any page template that sets <c>Layout = "master.cshtml"</c>
    ///     is created - Umbraco's template service requires the master template to already exist at
    ///     that point, and document types are otherwise created in an order that does not guarantee it.
    /// </summary>
    public Task<ITemplate> EnsureStandaloneTemplateAsync(string name, string templateAlias)
        => EnsureTemplateAsync(name, templateAlias);

    private void AddGroups(
        ContentType contentType,
        (string GroupAlias, string GroupName, PropertyType[] Props)[] groups)
    {
        var groupOrder = 0;

        foreach ((string groupAlias, string groupName, PropertyType[] props) in groups)
        {
            var sortOrder = 0;
            foreach (PropertyType prop in props)
            {
                prop.SortOrder = sortOrder++;
                contentType.AddPropertyType(prop, groupAlias, groupName);
            }

            // Every group is a TAB, not a stacked group. AddPropertyType creates a Group, and
            // groups all pile onto one page - which on the Forside node meant scrolling past the
            // whole settings list to reach anything. Tabs put each one behind its own heading.
            PropertyGroup? group = contentType.PropertyGroups
                .FirstOrDefault(g => string.Equals(g.Alias, groupAlias, StringComparison.Ordinal));

            if (group is not null)
            {
                group.Type = PropertyGroupType.Tab;
                group.SortOrder = groupOrder;
            }

            groupOrder++;
        }
    }

    private async Task<ITemplate> EnsureTemplateAsync(string name, string templateAlias)
    {
        ITemplate? existing = await _templateService.GetAsync(templateAlias);
        if (existing is not null)
        {
            return existing;
        }

        // Never clobber a Razor file that is already on disk (the real templates ship in the repo);
        // only fall back to a placeholder when no file exists yet.
        var viewFile = Path.Combine(_viewsPath, templateAlias + ".cshtml");
        var content = System.IO.File.Exists(viewFile)
            ? await System.IO.File.ReadAllTextAsync(viewFile)
            : DefaultTemplateContent;

        Attempt<ITemplate, TemplateOperationStatus> attempt =
            await _templateService.CreateAsync(name, templateAlias, content, UserKey);

        if (attempt.Success is false || attempt.Result is null)
        {
            throw new InvalidOperationException($"Could not create template '{templateAlias}': {attempt.Status}.");
        }

        return attempt.Result;
    }
}
