using System.Text.RegularExpressions;

namespace JeInnovation.Tests;

/// <summary>
///     Four blocks show the company's own contact data without it being re-typed into a page:
///     Tekst &amp; billeder (the contact rows), Citatbånd, Opfordring ("Links i højre side") and Kontakt read
///     the root and have no fields of their own for any of it. If one of them ever grows a "phone"
///     or "email" property, the no-double-entry rule is broken in the one place an editor would
///     never think to look.
/// </summary>
public class RootReadingBlockTests
{
    private static readonly string[] RootReadingBlocks =
        ["textImagesBlock", "quoteBlock", "ctaBlock", "contactBlock"];

    private static readonly string[] RootOwnedFields =
        ["phone", "email", "address", "postalCode", "city", "cvr", "latitude", "longitude", "instagramUrl", "facebookUrl"];

    [Fact]
    public void RootReadingBlocksDeclareNoFieldForRootOwnedData()
    {
        var seeder = File.ReadAllText(
            RepoPath.Combine("src/JeInnovation.Web/Site/Seeding/SiteSeedHandler.cs"));

        var offenders = new List<string>();

        foreach (var block in RootReadingBlocks)
        {
            var start = seeder.IndexOf($"\"{block}\"", StringComparison.Ordinal);
            Assert.True(start > 0, $"{block} is not created by the seeder");

            // The element type's own definition ends at the next CreateElementAsync call.
            var next = seeder.IndexOf("CreateElementAsync(", start, StringComparison.Ordinal);
            var definition = next > 0 ? seeder[start..next] : seeder[start..];

            offenders.AddRange(RootOwnedFields
                .Where(field => Regex.IsMatch(definition, $@"Prop\(\s*""{field}"""))
                .Select(field => $"{block}.{field}"));
        }

        Assert.Empty(offenders);
    }

    [Fact]
    public void RootReadingBlockPartialsGoThroughTheSettingsAccessor()
    {
        var dir = RepoPath.Combine("src/JeInnovation.Web/Views/Partials/blocklist");

        Assert.All(RootReadingBlocks, block =>
        {
            var partial = File.ReadAllText(Path.Combine(dir, block + ".cshtml"));
            Assert.Contains("SiteSettings", partial, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void NoViewEmbedsAnIframe()
    {
        // An embedded Google map, video or widget would set third-party cookies the consent banner
        // does not cover.
        var views = Directory
            .EnumerateFiles(RepoPath.Combine("src/JeInnovation.Web/Views"), "*.cshtml", SearchOption.AllDirectories)
            .Where(f => File.ReadAllText(f).Contains("<iframe", StringComparison.OrdinalIgnoreCase))
            .Select(Path.GetFileName)
            .ToArray();

        Assert.Empty(views);
    }
}
