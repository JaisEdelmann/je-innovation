using System.Text.Json;
using System.Text.Json.Nodes;
using JeInnovation.Web.Site.Blocks;
using UmbracoBlockList = Umbraco.Cms.Core.PropertyEditors.BlockListConfiguration;

namespace JeInnovation.Tests;

/// <summary>
///     The one part of the seeder that can be tested without a running Umbraco, and the part most
///     likely to be silently wrong: the configuration dictionary handed to the Block List data type.
///     A wrong key name here produces a data type that saves fine and then shows the editor nothing.
/// </summary>
public class BlockListConfigTests
{
    private static readonly Guid Hero = new("aaaaaaaa-0000-4000-8000-000000000001");
    private static readonly Guid Quote = new("aaaaaaaa-0000-4000-8000-000000000002");
    private static readonly Guid Settings = new("bbbbbbbb-0000-4000-8000-000000000001");

    private static IReadOnlyList<(Guid ContentElementTypeKey, Guid? SettingsElementTypeKey, string? Label)> Blocks(
        IDictionary<string, object> config) =>
        Assert.IsType<JsonArray>(config["blocks"])
            .Select(node => node!.AsObject())
            .Select(entry => (
                Guid.Parse(entry["contentElementTypeKey"]!.GetValue<string>()),
                entry["settingsElementTypeKey"]?.GetValue<string>() is { } settings ? Guid.Parse(settings) : (Guid?)null,
                entry["label"]?.GetValue<string>()))
            .ToArray();

    /// <summary>The blocks as Umbraco hands them back from the database: JSON, not our own types.</summary>
    private static IDictionary<string, object> Stored(string json) =>
        new Dictionary<string, object> { ["blocks"] = JsonNode.Parse(json)!.AsArray() };

    [Fact]
    public void EveryBlockBecomesABlocksEntryWithItsContentElementType()
    {
        var config = BlockListConfig.Build(
        [
            new BlockDefinition(Hero, Settings),
            new BlockDefinition(Quote, Settings),
        ]);

        Assert.Equal([Hero, Quote], Blocks(config).Select(b => b.ContentElementTypeKey));
    }

    [Fact]
    public void TheSettingsElementTypeIsAttachedToEveryBlock()
    {
        var config = BlockListConfig.Build([new BlockDefinition(Hero, Settings)]);

        Assert.Equal(Settings, Blocks(config).Single().SettingsElementTypeKey);
    }

    [Fact]
    public void SettingsElementTypeIsOmittedWhenNull()
    {
        var config = BlockListConfig.Build([new BlockDefinition(Hero, null)]);

        Assert.Null(Blocks(config).Single().SettingsElementTypeKey);
    }

    [Fact]
    public void BlockOrderIsTheOrderGiven()
    {
        var config = BlockListConfig.Build([new BlockDefinition(Quote, null), new BlockDefinition(Hero, null)]);

        Assert.Equal([Quote, Hero], Blocks(config).Select(b => b.ContentElementTypeKey));
    }

    [Fact]
    public void AnEmptyBlockListIsStillAValidConfiguration()
    {
        var config = BlockListConfig.Build([]);

        Assert.Empty(Blocks(config));
        Assert.True(config.ContainsKey("blocks"));
    }

    [Fact]
    public void NoValidationLimitIsSetUnlessAskedFor()
    {
        var config = BlockListConfig.Build([new BlockDefinition(Hero, null)]);

        Assert.False(config.ContainsKey("validationLimit"));
    }

    [Fact]
    public void AValidationLimitIsWrittenAsUmbracosNumberRange()
    {
        var config = BlockListConfig.Build([new BlockDefinition(Hero, null)], min: 1, max: 3);

        var limit = Assert.IsType<UmbracoBlockList.NumberRange>(config["validationLimit"]);
        Assert.Equal(1, limit.Min);
        Assert.Equal(3, limit.Max);
    }

    [Fact]
    public void TheKeysAreUmbracosOwnConfigurationFieldKeys()
    {
        // "blocks" and "validationLimit" come from ConfigurationFieldAttribute on
        // Umbraco.Cms.Core.PropertyEditors.BlockListConfiguration - not from our own spelling.
        var keys = typeof(UmbracoBlockList)
            .GetProperties()
            .Select(p => p.GetCustomAttributes(typeof(Umbraco.Cms.Core.PropertyEditors.ConfigurationFieldAttribute), false))
            .SelectMany(a => a.Cast<Umbraco.Cms.Core.PropertyEditors.ConfigurationFieldAttribute>())
            .Select(a => a.Key)
            .ToArray();

        Assert.Contains("blocks", keys);
        Assert.Contains("validationLimit", keys);
        Assert.All(
            BlockListConfig.Build([new BlockDefinition(Hero, null)], 1, 2).Keys,
            key => Assert.Contains(key, keys));
    }

    // ---- adding a block to a data type that already exists --------------------------------

    [Fact]
    public void MergeAddsABlockTheDataTypeDoesNotHaveYet()
    {
        // A data type is created once and then never touched again, so a nineteenth block would
        // get an element type and never reach the editor's block picker. Merge is what makes a
        // later block actually appear.
        var existing = BlockListConfig.Build([new BlockDefinition(Hero, Settings)]);

        var merged = BlockListConfig.Merge(
            existing,
            [new BlockDefinition(Hero, Settings), new BlockDefinition(Quote, Settings)]);

        Assert.Equal([Hero, Quote], Blocks(merged!).Select(b => b.ContentElementTypeKey));
    }

    [Fact]
    public void MergeReturnsNullWhenThereIsNothingToAdd()
    {
        // Null means "no change", so the seeder can skip the write entirely on every ordinary boot.
        var existing = BlockListConfig.Build([new BlockDefinition(Hero, Settings)]);

        Assert.Null(BlockListConfig.Merge(existing, [new BlockDefinition(Hero, Settings)]));
    }

    [Fact]
    public void MergeKeepsBlocksTheEditorAddedByHand()
    {
        var existing = BlockListConfig.Build(
            [new BlockDefinition(Hero, Settings), new BlockDefinition(Quote, null)]);

        var merged = BlockListConfig.Merge(existing, [new BlockDefinition(Hero, Settings)]);

        Assert.Null(merged);
    }

    [Fact]
    public void MergeAppendsRatherThanReordering()
    {
        var existing = BlockListConfig.Build([new BlockDefinition(Quote, Settings)]);

        var merged = BlockListConfig.Merge(
            existing,
            [new BlockDefinition(Hero, Settings), new BlockDefinition(Quote, Settings)]);

        Assert.Equal([Quote, Hero], Blocks(merged!).Select(b => b.ContentElementTypeKey));
    }

    [Fact]
    public void MergeHandlesAConfigurationWithNoBlocksKey() =>
        Assert.Equal(
            [Hero],
            Blocks(BlockListConfig.Merge(
                new Dictionary<string, object>(),
                [new BlockDefinition(Hero, Settings)])!).Select(b => b.ContentElementTypeKey));

    // ---- the configuration as it comes back from the database -------------------------------

    [Fact]
    public void MergeReadsTheJsonUmbracoReturnsAndChangesNothingWhenItIsComplete()
    {
        // The regression this guards: Umbraco returns the stored blocks as a JsonArray. Merge used
        // to recognise only its own typed array, took every stored data type for empty and rewrote
        // all twelve on every boot - wiping whatever the editor had set in the backoffice.
        var stored = Stored($$"""[{"contentElementTypeKey":"{{Hero}}","settingsElementTypeKey":null,"label":"Hero · {=heading}"}]""");

        Assert.Null(BlockListConfig.Merge(stored, [new BlockDefinition(Hero, null, "Hero · {=heading}")]));
    }

    [Fact]
    public void MergeKeepsALabelTheEditorChanged()
    {
        var stored = Stored($$"""[{"contentElementTypeKey":"{{Hero}}","settingsElementTypeKey":null,"label":"Redaktørens egen"}]""");

        Assert.Null(BlockListConfig.Merge(stored, [new BlockDefinition(Hero, null, "Hero · {=heading}")]));
    }

    [Fact]
    public void MergeKeepsEverythingElseTheBackofficeStoredOnABlock()
    {
        var stored = Stored($$"""[{"contentElementTypeKey":"{{Hero}}","settingsElementTypeKey":null,"editorSize":"large"}]""");

        var merged = BlockListConfig.Merge(stored, [new BlockDefinition(Hero, null, "Hero · {=heading}")]);

        var entry = Assert.IsType<JsonArray>(merged!["blocks"]).Single()!.AsObject();
        Assert.Equal("large", entry["editorSize"]!.GetValue<string>());
        Assert.Equal("Hero · {=heading}", entry["label"]!.GetValue<string>());
    }

    [Fact]
    public void MergeGivesAnUnlabelledBlockItsLabel()
    {
        var stored = Stored($$"""[{"contentElementTypeKey":"{{Hero}}","settingsElementTypeKey":null}]""");

        var merged = BlockListConfig.Merge(stored, [new BlockDefinition(Hero, null, "Hero · {=heading}")]);

        Assert.Equal("Hero · {=heading}", Blocks(merged!).Single().Label);
    }

    [Fact]
    public void MergeDoesNotTouchTheStoredConfiguration()
    {
        var stored = Stored($$"""[{"contentElementTypeKey":"{{Hero}}","settingsElementTypeKey":null}]""");

        BlockListConfig.Merge(stored, [new BlockDefinition(Hero, null, "Hero · {=heading}")]);

        Assert.Null(Blocks(stored).Single().Label);
    }

    [Fact]
    public void BuildWritesTheLabel() =>
        Assert.Equal(
            "Kort · {=title}",
            Blocks(BlockListConfig.Build([new BlockDefinition(Hero, null, "Kort · {=title}")])).Single().Label);

    [Fact]
    public void ConfigurationSerialisesToUmbracosCamelCasePropertyNames()
    {
        var json = JsonSerializer.Serialize(
            BlockListConfig.Build([new BlockDefinition(Hero, Settings)]),
            new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });

        Assert.Contains("\"contentElementTypeKey\"", json, StringComparison.Ordinal);
        Assert.Contains("\"settingsElementTypeKey\"", json, StringComparison.Ordinal);
        Assert.Contains(Hero.ToString(), json, StringComparison.OrdinalIgnoreCase);
    }

    // ---- what each block is called in the backoffice list ----------------------------------

    [Fact]
    public void EveryBlockAndRowSaysWhatItIsInTheBackofficeList()
    {
        // The anchor menu alone has nothing that tells one from another, so it keeps its bare name.
        var expected = JeInnovation.Web.Site.Seeding.DocTypeBuilder.BlockAliases
            .Where(alias => alias != "anchorMenuBlock")
            .Concat(typeof(JeInnovation.Web.Site.Seeding.SiteSchema.Rows)
                .GetFields()
                .Select(field => (string)field.GetValue(null)!));

        Assert.Empty(expected.Except(BlockEditorLabels.Aliases));
    }

    [Fact]
    public void ALabelIsTheBlocksNameFollowedByItsOwnWords()
    {
        Assert.Equal("Kort · {=kicker} {=title}", BlockEditorLabels.For("cardRow", "Kort"));
        Assert.Equal("Ankermenu", BlockEditorLabels.For("anchorMenuBlock", "Ankermenu"));
    }
}
