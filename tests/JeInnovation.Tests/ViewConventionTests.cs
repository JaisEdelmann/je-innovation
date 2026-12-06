using JeInnovation.Web.Site.Blocks;
using System.Text.RegularExpressions;

namespace JeInnovation.Tests;

/// <summary>
///     Static checks over the Razor files - the only kind of test that can hold a template
///     convention without an Umbraco test host, and the kind that catches exactly the two mistakes
///     that would quietly undo the design: a fact typed into a view instead of read from the root,
///     and a colour typed into a view instead of taken from the theme.
/// </summary>
public class ViewConventionTests
{
    private static string ViewsDir => RepoPath.Combine("src/JeInnovation.Web/Views");

    private static IReadOnlyList<(string Name, string Text)> AllViews() =>
        Directory.EnumerateFiles(ViewsDir, "*.cshtml", SearchOption.AllDirectories)
            .Select(f => (Name: Path.GetRelativePath(RepoPath.Root, f), Text: File.ReadAllText(f)))
            .ToArray();

    private static IReadOnlyList<(string Name, string Text)> PageViews() =>
        Directory.EnumerateFiles(ViewsDir, "*.cshtml", SearchOption.TopDirectoryOnly)
            .Where(f => !Path.GetFileName(f).StartsWith('_'))
            .Where(f => Path.GetFileName(f) != "master.cshtml")
            .Select(f => (Name: Path.GetFileName(f), Text: File.ReadAllText(f)))
            .ToArray();

    [Fact]
    public void TheViewScanIsNotVacuous()
    {
        Assert.NotEmpty(AllViews());
        Assert.NotEmpty(PageViews());
    }

    [Fact]
    public void EveryPageViewUsesTheMasterLayout()
    {
        var offenders = PageViews()
            .Where(v => !v.Text.Contains("Layout = \"master.cshtml\"", StringComparison.Ordinal))
            .Select(v => v.Name)
            .ToArray();

        Assert.Empty(offenders);
    }

    [Fact]
    public void MasterRendersHeadHeaderBodyAndFooter()
    {
        var master = File.ReadAllText(Path.Combine(ViewsDir, "master.cshtml"));

        Assert.Contains("_Head", master, StringComparison.Ordinal);
        Assert.Contains("_Header", master, StringComparison.Ordinal);
        Assert.Contains("@RenderBody()", master, StringComparison.Ordinal);
        Assert.Contains("_Footer", master, StringComparison.Ordinal);
    }

    [Fact]
    public void MasterWritesTheChosenColoursOntoTheDocument()
    {
        var master = File.ReadAllText(Path.Combine(ViewsDir, "master.cshtml"));

        Assert.Contains("<html lang=\"da\" style=\"@settings.Colors.CssVariables\">", master, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(@"\+45[\s\d]", "a phone number")]
    [InlineData(@"jeinnovation\.dk", "the e-mail or domain")]
    [InlineData(@"\bCVR\s*\d", "the CVR number")]
    public void NoViewHardCodesAFactThatLivesOnTheRootNode(string pattern, string what)
    {
        var regex = new Regex(pattern, RegexOptions.IgnoreCase);
        var offenders = AllViews().Where(v => regex.IsMatch(v.Text)).Select(v => v.Name).ToArray();

        Assert.True(offenders.Length == 0, $"{what} is written into: {string.Join(", ", offenders)}");
    }

    [Fact]
    public void NoViewHardCodesAColour()
    {
        // Colours come from the theme tokens; a hex in a view cannot follow the colour scheme.
        var hex = new Regex(@"#[0-9a-fA-F]{3,8}\b");
        var offenders = AllViews().Where(v => hex.IsMatch(v.Text)).Select(v => v.Name).ToArray();

        Assert.Empty(offenders);
    }

    [Theory]
    [InlineData("notFoundPage.cshtml")]
    public void APageTypeWithNoHeroStillRendersItsOwnH1(string view)
    {
        // home and page get their h1 from a hero block; the 404 page has no hero, so the template
        // owns the one h1 the page is required to have.
        Assert.Contains("<h1", File.ReadAllText(Path.Combine(ViewsDir, view)), StringComparison.Ordinal);
    }

    [Fact]
    public void NoPageTemplateRendersTwoH1Elements()
    {
        var offenders = PageViews()
            .Where(v => v.Text.Split("<h1").Length - 1 > 1)
            .Select(v => v.Name)
            .ToArray();

        Assert.Empty(offenders);
    }

    [Fact]
    public void TheMenusGoThroughTheNavigationRules()
    {
        // A partial that filters the menu itself is a second set of rules, and the 404 page slipped
        // through exactly that gap.
        // The footer has no page menu (removed on request - it repeated the header), so it only has to
        // stay clear of its own filtering; any partial that does render a <nav> must use the rules.
        foreach (var partial in new[] { "_Header.cshtml", "_Footer.cshtml" })
        {
            var text = File.ReadAllText(Path.Combine(ViewsDir, "Partials", partial));

            if (text.Contains("<nav", StringComparison.Ordinal))
            {
                Assert.Contains("SiteNavigation.MenuItems", text, StringComparison.Ordinal);
            }

            Assert.DoesNotContain("HideFromNavigation", text, StringComparison.Ordinal);
            Assert.DoesNotContain("Path.Contains", text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void OnlyASelfSpacingBlockRendersItsOwnOuterElement()
    {
        // The label, the rule and the background are the wrapper's job (_Blocks.cshtml), so a block
        // partial that renders its own <section> would double the markup and break the numbering.
        // The exception is the handful of blocks the mockup gives their own element - the hero, the
        // two bands and the anchor menu - which _Blocks deliberately does not wrap.
        var dir = Path.Combine(ViewsDir, "Partials", "blocklist");
        var offenders = Directory.EnumerateFiles(dir, "*.cshtml")
            .Where(f => File.ReadAllText(f).Contains("<section", StringComparison.OrdinalIgnoreCase))
            .Select(f => Path.GetFileNameWithoutExtension(f)!)
            .Where(alias => BlockSections.IsSelfSpacing(alias) is false)
            .ToArray();

        Assert.Empty(offenders);
    }

    [Fact]
    public void EverySelfSpacingBlockDoesRenderOne()
    {
        // The other half of the same rule: _Blocks renders nothing around these, so a partial that
        // forgot its own element would lose the mockup's spacing entirely.
        var dir = Path.Combine(ViewsDir, "Partials", "blocklist");
        var missing = Directory.EnumerateFiles(dir, "*.cshtml")
            .Where(f => BlockSections.IsSelfSpacing(Path.GetFileNameWithoutExtension(f)!))
            .Where(f => OwnOuterElement(File.ReadAllText(f)) is false)
            .Select(Path.GetFileName)
            .ToArray();

        Assert.Empty(missing);
    }

    [Fact]
    public void EveryContentImageCropsAroundItsFocalPoint()
    {
        // Every slot fills its box with object-fit: cover, so any picture an editor chooses fits -
        // but only ImageFocus keeps the part the editor marked in view. A new image slot without it
        // would quietly crop around the middle again.
        var img = new Regex("""<img [^>]*src="@[\w\[\]]+\.GetCropUrl\([^)]*\)"[^>]*>""");
        var offenders = AllViews()
            .SelectMany(v => img.Matches(v.Text).Select(m => (v.Name, Tag: m.Value)))
            .Where(x => !x.Tag.Contains("ImageFocus.Style(", StringComparison.Ordinal))
            .Select(x => $"{x.Name}: {x.Tag}")
            .ToArray();

        Assert.NotEmpty(AllViews().Where(v => img.IsMatch(v.Text)));
        Assert.Empty(offenders);
    }

    /// <summary>
    ///     A self-spacing block renders the element the mockup gives it: a &lt;section&gt; for the
    ///     hero and the two bands, a &lt;nav&gt; for the anchor menu.
    /// </summary>
    private static bool OwnOuterElement(string partial) =>
        partial.Contains("<section", StringComparison.OrdinalIgnoreCase)
        || partial.Contains("<nav", StringComparison.OrdinalIgnoreCase);
}
