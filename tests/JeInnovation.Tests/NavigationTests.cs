using JeInnovation.Web.Site;
using JeInnovation.Web.Site.Seeding;

namespace JeInnovation.Tests;

/// <summary>
///     The menus are generated from the front page's children, so that creating a page puts it in
///     the menu without a developer. The flip side is that anything published under Forside shows
///     up - including the 404 page, which is a node like any other. These are the rules that decide
///     what a visitor sees in the header and the footer.
/// </summary>
public class NavigationTests
{
    [Fact]
    public void AnOrdinaryPageIsInTheMenu() =>
        Assert.True(SiteNavigation.ShowsInMenu(SiteSchema.DocTypes.Page, hideFromNavigation: false, isVisible: true));

    [Fact]
    public void TheEditorsToggleRemovesAPage() =>
        Assert.False(SiteNavigation.ShowsInMenu(SiteSchema.DocTypes.Page, hideFromNavigation: true, isVisible: true));

    [Fact]
    public void UmbracosOwnHideFlagIsRespected() =>
        Assert.False(SiteNavigation.ShowsInMenu(SiteSchema.DocTypes.Page, hideFromNavigation: false, isVisible: false));

    [Fact]
    public void The404PageIsNeverInTheMenu()
    {
        // It is published under Forside like every other page, it carries no hideFromNavigation
        // property, and Value<bool> on a missing property is false - so without this rule it
        // renders as a sixth menu item linking to a 404, on every page of the site.
        Assert.False(SiteNavigation.ShowsInMenu(
            SiteSchema.DocTypes.NotFoundPage, hideFromNavigation: false, isVisible: true));
    }

    [Theory]
    [InlineData(SiteSchema.DocTypes.FooterLinks)]
    public void StructuralAndChildNodesAreNeverInTheMenu(string alias) =>
        Assert.False(SiteNavigation.ShowsInMenu(alias, hideFromNavigation: false, isVisible: true));

    // ---- the Footer-links folder: short addresses ----------------------------------------

    [Theory]
    [InlineData("/privatlivspolitik/", "privatlivspolitik")]
    [InlineData("/privatlivspolitik", "privatlivspolitik")]
    [InlineData("/", null)]
    [InlineData("", null)]
    [InlineData("/ydelser/hosting/", null)]
    public void OnlyASingleSegmentCanBeAFooterPage(string path, string? expected) =>
        Assert.Equal(expected, FooterLinks.SingleSegment(path));

    [Fact]
    public void AFooterPageHasAShortAddress() =>
        Assert.Equal("/privatlivspolitik/", FooterLinks.ShortPath("privatlivspolitik"));

    // ---- which item is marked as the current one ----------------------------------------

    [Fact]
    public void TheItemTheVisitorIsOnIsCurrent() =>
        Assert.True(SiteNavigation.IsCurrent("-1,1057,1083", itemId: 1083));

    [Fact]
    public void AnAncestorOfTheCurrentPageIsCurrent() =>
        Assert.True(SiteNavigation.IsCurrent("-1,1057,1083,1120", itemId: 1083));

    [Fact]
    public void AnUnrelatedItemIsNotCurrent() =>
        Assert.False(SiteNavigation.IsCurrent("-1,1057,1083", itemId: 1099));

    [Fact]
    public void AnIdThatIsOnlyASubstringOfAnAncestorIsNotCurrent()
    {
        // "105" appears inside "1057"; a substring match would highlight the wrong menu item.
        Assert.False(SiteNavigation.IsCurrent("-1,1057,1083", itemId: 105));
        Assert.False(SiteNavigation.IsCurrent("-1,1057,1083", itemId: 83));
    }

    [Fact]
    public void AnEmptyPathIsNeverCurrent() =>
        Assert.False(SiteNavigation.IsCurrent(string.Empty, itemId: 1083));
}
