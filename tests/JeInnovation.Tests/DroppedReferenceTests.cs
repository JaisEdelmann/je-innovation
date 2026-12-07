using System.Text.Json.Nodes;
using JeInnovation.Web.Site.Seeding;

namespace JeInnovation.Tests;

/// <summary>ChaiChai Studio comes off Referencer and out of the reviews; the rest stays as it was.</summary>
public class DroppedReferenceTests
{
    private static JsonObject Value(string alias, JsonNode? value) => new() { ["alias"] = alias, ["value"] = value };

    private static JsonObject Block(string key, params JsonObject[] values) =>
        new() { ["key"] = key, ["contentTypeKey"] = "t", ["values"] = new JsonArray(values) };

    private static JsonObject Settings(string key, string label) =>
        new() { ["key"] = key, ["contentTypeKey"] = "s", ["values"] = new JsonArray(Value("label", label)) };

    private static JsonObject Item(string content, string? settings = null) =>
        new() { ["contentKey"] = content, ["settingsKey"] = settings };

    private static JsonObject List(JsonObject[] content, JsonObject[] layout, JsonObject[] settings) => new()
    {
        ["layout"] = new JsonObject { ["Umbraco.BlockList"] = new JsonArray(layout) },
        ["contentData"] = new JsonArray(content),
        ["settingsData"] = new JsonArray(settings),
        ["expose"] = new JsonArray(content.Select(c => (JsonNode)new JsonObject { ["contentKey"] = (string?)c["key"] }).ToArray()),
    };

    [Fact]
    public void TheCaseGoesAndTheOthersAreNumberedAgain()
    {
        var raw = List(
            [Block("a", Value("heading", "Stina Hair Studio")), Block("b", Value("heading", DroppedReference.Customer)), Block("c", Value("heading", "JE Performance"))],
            [Item("a", "sa"), Item("b", "sb"), Item("c", "sc")],
            [Settings("sa", "01 · Frisørsalon"), Settings("sb", "02 · Skønhedsklinik"), Settings("sc", "03 · Motorsport og e-handel")]).ToJsonString();

        var result = JsonNode.Parse(DroppedReference.Strip(raw, DroppedReference.Customer)!)!;

        Assert.Equal(["a", "c"], result["contentData"]!.AsArray().Select(b => (string?)b!["key"]));
        Assert.Equal(["a", "c"], result["layout"]!["Umbraco.BlockList"]!.AsArray().Select(i => (string?)i!["contentKey"]));
        Assert.Equal(["a", "c"], result["expose"]!.AsArray().Select(i => (string?)i!["contentKey"]));
        Assert.Equal(["01 · Frisørsalon", "02 · Motorsport og e-handel"],
            result["settingsData"]!.AsArray().Select(s => (string?)s!["values"]![0]!["value"]));
    }

    [Fact]
    public void TheReviewInsideABlockGoesToo()
    {
        var reviews = List(
            [Block("r1", Value("name", "Stina Hair Studio")), Block("r2", Value("name", DroppedReference.Customer))],
            [Item("r1"), Item("r2")],
            []);
        var raw = List([Block("x", Value("reviews", reviews))], [Item("x")], []).ToJsonString();

        var result = JsonNode.Parse(DroppedReference.Strip(raw, DroppedReference.Customer)!)!;
        var rows = result["contentData"]![0]!["values"]![0]!["value"]!;

        Assert.Equal(["r1"], rows["contentData"]!.AsArray().Select(b => (string?)b!["key"]));
        Assert.Single(rows["layout"]!["Umbraco.BlockList"]!.AsArray());
    }

    [Fact]
    public void APageWithoutTheCustomerIsLeftAlone()
    {
        var raw = List([Block("a", Value("heading", "Stina Hair Studio"))], [Item("a")], []).ToJsonString();
        Assert.Null(DroppedReference.Strip(raw, DroppedReference.Customer));
    }
}
