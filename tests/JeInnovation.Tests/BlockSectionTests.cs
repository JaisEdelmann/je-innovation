using JeInnovation.Web.Site.Blocks;

namespace JeInnovation.Tests;

/// <summary>
///     The mockup spaces most sections with <c>.section</c>'s padding-top, but gives the quote band,
///     the image band, the anchor menu and the hero their own margin-top instead. Wrapping one of
///     those in a <c>.section</c> as well doubles the gap.
/// </summary>
public class BlockSectionTests
{
    [Theory]
    [InlineData("heroBlock")]
    [InlineData("quoteBlock")]
    [InlineData("imageBandBlock")]
    [InlineData("anchorMenuBlock")]
    public void ASelfSpacingBlockGetsNoSectionClass(string alias)
    {
        Assert.True(BlockSections.IsSelfSpacing(alias));
        Assert.Null(BlockSections.SectionClass(alias, background: null, hideRule: false));
    }

    [Theory]
    [InlineData("showcaseBlock")]
    [InlineData("textImagesBlock")]
    [InlineData("cardGridBlock")]
    [InlineData("reviewsBlock")]
    [InlineData("galleryBlock")]
    [InlineData("timelineBlock")]
    [InlineData("valuesBlock")]
    [InlineData("faqBlock")]
    [InlineData("ctaBlock")]
    [InlineData("cookieListBlock")]
    [InlineData("featureSplitBlock")]
    [InlineData("priceCardsBlock")]
    [InlineData("contactBlock")]
    public void AnOrdinaryBlockIsASection(string alias)
    {
        Assert.False(BlockSections.IsSelfSpacing(alias));
        Assert.Equal("section", BlockSections.SectionClass(alias, background: null, hideRule: false));
    }

    [Fact]
    public void EveryBlockIsAccountedFor() =>
        Assert.Equal(
            17,
            DocTypeBuilderAliases().Count(alias =>
                BlockSections.IsSelfSpacing(alias) || BlockSections.SectionClass(alias, null, false) is not null));

    [Fact]
    public void ABackgroundFlavourIsAddedToAnOrdinarySection()
    {
        Assert.Equal("section section--tint", BlockSections.SectionClass("faqBlock", "tint", false));
        Assert.Equal("section section--accent", BlockSections.SectionClass("faqBlock", "accent", false));
    }

    [Fact]
    public void ABackgroundOnASelfSpacingBlockIsIgnored() =>
        // The block brings its own element; a background on top of it would only show as an extra
        // coloured strip above it.
        Assert.Null(BlockSections.SectionClass("quoteBlock", "accent", false));

    [Fact]
    public void HidingTheRuleAddsItsClass() =>
        Assert.Equal("section section--no-rule", BlockSections.SectionClass("faqBlock", null, true));

    [Fact]
    public void AnUnknownBackgroundIsJustASection() =>
        Assert.Equal("section", BlockSections.SectionClass("faqBlock", "regnbue", false));

    private static IReadOnlyList<string> DocTypeBuilderAliases() =>
        JeInnovation.Web.Site.Seeding.DocTypeBuilder.BlockAliases;
}
