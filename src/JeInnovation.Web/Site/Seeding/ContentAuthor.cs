using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Serialization;
using Umbraco.Cms.Core.Services;

namespace JeInnovation.Web.Site.Seeding;

/// <summary>
///     A ONE-OFF that writes the site's pages and settings from code, so a uSync snapshot can be
///     exported from a real install. It runs only when <c>Site:AuthorMockupContent</c> is true, and
///     only when the site has no content at all.
///     <para>
///         This is not how content reaches a fresh install - a committed uSync snapshot is. This type
///         exists so the content can be authored once without a human clicking through several
///         hundred backoffice fields. Build the block list values with <see cref="BlockJson" />.
///     </para>
///     <para>
///         TODO: author JE Innovation's own content here (Forside, the pages under it and the
///         settings on the Forside node). Today it is an empty skeleton and writes nothing.
///     </para>
/// </summary>
public class ContentAuthor
{
    private readonly IContentService _contentService;
    private readonly IContentTypeService _contentTypeService;
    private readonly IMediaService _mediaService;
    private readonly IJsonSerializer _json;
    private readonly ILogger _logger;
    private readonly Dictionary<string, Guid> _elementKeys = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Guid> _mediaKeys = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The media library folder the author looks up images in, by name.</summary>
    private const string MediaFolderName = "JE Innovation";

    public ContentAuthor(
        IContentService contentService,
        IContentTypeService contentTypeService,
        IMediaService mediaService,
        IJsonSerializer json,
        ILogger logger)
    {
        _contentService = contentService;
        _contentTypeService = contentTypeService;
        _mediaService = mediaService;
        _json = json;
        _logger = logger;
    }

    public void Author()
    {
        if (_contentService.GetRootContent().Any())
        {
            _logger.LogInformation("Content already exists; the content author did nothing.");
            return;
        }

        LoadKeys();

        // TODO: JE Innovation's content. A sketch of the shape:
        //
        //   var home = Create("Forside", null, SiteSchema.DocTypes.Home);
        //   home.SetValue(SiteSchema.Props.Blocks, new BlockJson()
        //       .Add(ElementKey("heroBlock"), "heroBlock", [new Field("heading", "...")])
        //       .ToJson(_json));
        //   Publish(home);
        _logger.LogInformation(
            "The content author has no content to write yet ({ElementTypes} element types, {Media} media items found).",
            _elementKeys.Count,
            _mediaKeys.Count);
    }

    private void LoadKeys()
    {
        foreach (var type in _contentTypeService.GetAll())
        {
            _elementKeys[type.Alias] = type.Key;
        }

        var folder = _mediaService.GetRootMedia()
            .FirstOrDefault(m => string.Equals(m.Name, MediaFolderName, StringComparison.Ordinal));

        if (folder is null)
        {
            return;
        }

        foreach (var media in _mediaService.GetPagedChildren(folder.Id, 0, 500, out _))
        {
            if (media.Name is not null)
            {
                _mediaKeys[media.Name] = media.Key;
            }
        }
    }

    /// <summary>The key of an element type, for <see cref="BlockJson.Add" />.</summary>
    internal Guid ElementKey(string alias)
        => _elementKeys.TryGetValue(alias, out var key)
            ? key
            : throw new InvalidOperationException($"Element type '{alias}' was not found.");

    /// <summary>A block list value as Umbraco stores it.</summary>
    internal string ToJson(BlockJson blocks) => blocks.ToJson(_json);

    internal IContent Create(string name, IContent? parent, string docTypeAlias)
        => parent is null
            ? _contentService.Create(name, Constants.System.Root, docTypeAlias)
            : _contentService.Create(name, parent.Key, docTypeAlias);

    internal void Publish(IContent content)
    {
        _contentService.Save(content);
        var result = _contentService.Publish(content, ["*"]);
        if (result.Success is false)
        {
            _logger.LogWarning("Could not publish '{Name}': {Status}.", content.Name, result.Result);
        }
    }
}
