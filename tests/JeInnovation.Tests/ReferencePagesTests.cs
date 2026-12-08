using System.Text.Json.Nodes;
using JeInnovation.Web.Site.Seeding;

namespace JeInnovation.Tests;

/// <summary>Each case on Referencer becomes a page of its own, and Referencer shows them as cards.</summary>
public class ReferencePagesTests
{
    private static readonly ReferencePages.Keys Keys = new("hero", "show", "cta", "grid", "card", "bullet", "set");

    private static JsonObject Value(string alias, JsonNode? value) => new() { ["alias"] = alias, ["value"] = value };

    private static JsonObject Block(string key, string type, params JsonObject[] values) =>
        new() { ["key"] = key, ["contentTypeKey"] = type, ["values"] = new JsonArray(values) };

    private static JsonObject List(JsonObject[] content, (string Content, string? Settings)[] layout, JsonObject[] settings) => new()
    {
        ["layout"] = new JsonObject
        {
            ["Umbraco.BlockList"] = new JsonArray(layout.Select(l => (JsonNode)new JsonObject { ["contentKey"] = l.Content, ["settingsKey"] = l.Settings }).ToArray()),
        },
        ["contentData"] = new JsonArray(content),
        ["settingsData"] = new JsonArray(settings),
        ["expose"] = new JsonArray(content.Select(c => (JsonNode)new JsonObject { ["contentKey"] = (string?)c["key"] }).ToArray()),
    };

    private static string Facts(string industry, string delivery) => List(
        [Block("f1", "fact", Value("label", "Branche"), Value("value", industry)), Block("f2", "fact", Value("label", "Leverance"), Value("value", delivery))],
        [("f1", null), ("f2", null)], []).ToJsonString();

    private static JsonObject Case(string key, string name, string industry) => Block(key, "show",
        Value("image", "[{\"key\":\"k\",\"mediaKey\":\"m\"}]"),
        Value("heading", name),
        Value("text", $"<p>Kort om {name}.</p><p>Lang tekst.</p>"),
        Value("facts", Facts(industry, "Design · Udvikling · Hosting og drift")));

    private static string References() => List(
        [
            Block("h", "hero", Value("kicker", "Referencer"), Value("heading", "Websites, vi har udviklet."), Value("headingHighlight", "vi har udviklet.")),
            Case("a", "Stina Hair Studio", "Frisørsalon"),
            Case("b", "JE Performance", "Motorsport og e-handel"),
            Block("c", "cta", Value("heading", "Lad os tale om jeres næste website.")),
        ],
        [("h", null), ("a", "sa"), ("b", "sb"), ("c", "sc")],
        [
            Block("sa", "set", Value("label", "01 · Frisørsalon"), Value("anchorId", "stina")),
            Block("sb", "set", Value("label", "02 · Motorsport og e-handel"), Value("anchorId", "je")),
            Block("sc", "set", Value("label", "Kontakt")),
        ]).ToJsonString();

    private static string? Get(JsonNode block, string alias)
        => block["values"]!.AsArray().FirstOrDefault(v => (string?)v!["alias"] == alias)?["value"]?.ToString();

    [Fact]
    public void ReferencerKeepsItsTopAndContactWithTheCasesAsOneGridBetween()
    {
        var result = ReferencePages.Split(References(), Keys)!;
        var root = JsonNode.Parse(result.References)!;
        var types = root["contentData"]!.AsArray().Select(b => (string?)b!["contentTypeKey"]).ToArray();

        Assert.Equal(["hero", "grid", "cta"], types);
        Assert.Equal(3, root["layout"]!["Umbraco.BlockList"]!.AsArray().Count);
        Assert.Equal(3, root["expose"]!.AsArray().Count);

        var grid = root["contentData"]![1]!;
        Assert.Equal("[\"referencer\"]", Get(grid, "layout"));
        var cards = JsonNode.Parse(Get(grid, "cards")!)!["contentData"]!.AsArray();
        Assert.Equal(["Stina Hair Studio", "JE Performance"], cards.Select(c => Get(c!, "title")));
        Assert.Equal("Frisørsalon", Get(cards[0]!, "kicker"));
        Assert.Equal("Kort om Stina Hair Studio.", Get(cards[0]!, "text"));
        Assert.Contains("/referencer/stina-hair-studio/", Get(cards[0]!, "link"));
        Assert.Equal(3, JsonNode.Parse(Get(cards[0]!, "bullets")!)!["contentData"]!.AsArray().Count);
    }

    [Fact]
    public void EachCaseBecomesAPageWithTheCustomerAtTheTop()
    {
        var result = ReferencePages.Split(References(), Keys)!;

        Assert.Equal(["Stina Hair Studio", "JE Performance"], result.Cases.Select(c => c.Name));
        Assert.Equal(["stina", "je"], result.Cases.Select(c => c.Anchor));

        var page = JsonNode.Parse(result.Cases[0].PageBlocks)!;
        var blocks = page["contentData"]!.AsArray();
        Assert.Equal(["hero", "show", "cta"], blocks.Select(b => (string?)b!["contentTypeKey"]));
        Assert.Equal("Reference · Frisørsalon", Get(blocks[0]!, "kicker"));
        Assert.Equal("Stina Hair Studio", Get(blocks[0]!, "heading"));
        Assert.Null(Get(blocks[0]!, "headingHighlight"));
        Assert.Null(Get(blocks[1]!, "heading"));
        Assert.Contains("Lang tekst.", Get(blocks[1]!, "text"));

        // New keys, so the page and Referencer never share a block.
        Assert.NotEqual("a", (string?)blocks[1]!["key"]);
        var label = page["settingsData"]!.AsArray().Select(s => Get(s!, "label")).ToArray();
        Assert.Contains("Om projektet", label);
        Assert.DoesNotContain(page["settingsData"]!.AsArray(), s => Get(s!, "anchorId") is not null);
    }

    [Fact]
    public void APageWithoutCasesIsLeftAlone()
    {
        var once = ReferencePages.Split(References(), Keys)!;
        Assert.Null(ReferencePages.Split(once.References, Keys));
    }

    [Fact]
    public void LinksToACaseAnchorGoToItsPage()
    {
        var links = new Dictionary<string, string> { ["/referencer/#je"] = "/referencer/je-performance/" };

        Assert.Equal("{\"url\":\"/referencer/je-performance/\"}", ReferencePages.Relink("{\"url\":\"/referencer/#je\"}", links));
        Assert.Null(ReferencePages.Relink("{\"url\":\"/referencer/#jeres\"}", links));
    }
}
