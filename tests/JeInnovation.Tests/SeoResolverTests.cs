using JeInnovation.Web.Site.Seo;

namespace JeInnovation.Tests;

/// <summary>
///     Every SEO field is editable on every page; inheritance is only the safety net that keeps a
///     page the editor never filled in from going out empty. The chain is the node itself, then its
///     ancestors nearest-first, then the root - and a value the editor typed is never overwritten.
/// </summary>
public class SeoResolverTests
{
    private const string Template = "{0} — JE Innovation";

    private static SeoValues Blank(string nodeName) => new(nodeName, null, null, null, null, null, false);

    private static SeoDerived Derived(
        string nodeName = "Ydelser",
        string nodeUrl = "https://jeinnovation.dk/ydelser/",
        string? firstTextBlock = null,
        string? firstImage = null,
        string? titleTemplate = Template,
        string? siteDescription = null,
        string? defaultShareImage = null,
        string? ownSummary = null)
        => new(nodeName, nodeUrl, firstTextBlock, firstImage, titleTemplate, siteDescription, defaultShareImage,
            ownSummary);

    // ---- what the editor typed always wins ------------------------------------------------

    [Fact]
    public void TheNodesOwnValueWins()
    {
        var chain = new[]
        {
            Blank("Ydelser") with { MetaTitle = "Hjemmesider i Umbraco", MetaDescription = "Sidens egen" },
            Blank("Forside") with { MetaTitle = "Forsidens titel", MetaDescription = "Forsidens" },
        };

        var resolved = SeoResolver.Resolve(chain, Derived());

        Assert.Equal("Hjemmesider i Umbraco", resolved.Title);
        Assert.Equal("Sidens egen", resolved.Description);
    }

    [Fact]
    public void WhitespaceIsBlank()
    {
        var chain = new[]
        {
            Blank("Ydelser") with { MetaDescription = "   " },
            Blank("Forside") with { MetaDescription = "Forsidens" },
        };

        Assert.Equal("Forsidens", SeoResolver.Resolve(chain, Derived()).Description);
    }

    // ---- description: node -> ancestors -> root -> page content -> site description --------

    [Fact]
    public void DescriptionFallsToTheNearestAncestorNotTheRoot()
    {
        var chain = new[]
        {
            Blank("Hosting"),
            Blank("Ydelser") with { MetaDescription = "Ydelsernes" },
            Blank("Forside") with { MetaDescription = "Forsidens" },
        };

        Assert.Equal("Ydelsernes", SeoResolver.Resolve(chain, Derived()).Description);
    }

    [Fact]
    public void DescriptionFallsToTheRootWhenNoAncestorHasOne()
    {
        var chain = new[] { Blank("Hosting"), Blank("Ydelser"), Blank("Forside") with { MetaDescription = "Forsidens" } };

        Assert.Equal("Forsidens", SeoResolver.Resolve(chain, Derived()).Description);
    }

    [Fact]
    public void DescriptionFallsBackToTheFirstTextBlock()
    {
        var resolved = SeoResolver.Resolve(
            [Blank("Ydelser")],
            Derived(firstTextBlock: "Fra en lille landingsside til en fuld webshop i Umbraco."));

        Assert.Equal("Fra en lille landingsside til en fuld webshop i Umbraco.", resolved.Description);
    }

    [Fact]
    public void ALongFirstTextBlockIsCutOnAWordBoundary()
    {
        var text = string.Join(" ", Enumerable.Repeat("behandling", 30)); // 10 chars + space each
        var resolved = SeoResolver.Resolve([Blank("Ydelser")], Derived(firstTextBlock: text));

        Assert.True(resolved.Description.Length <= 161, $"was {resolved.Description.Length}");
        Assert.EndsWith("…", resolved.Description, StringComparison.Ordinal);
        Assert.DoesNotContain("behandl…", resolved.Description, StringComparison.Ordinal);
    }

    [Fact]
    public void AShortFirstTextBlockIsNotTruncated()
    {
        var resolved = SeoResolver.Resolve([Blank("Ydelser")], Derived(firstTextBlock: "Kort."));

        Assert.Equal("Kort.", resolved.Description);
    }

    [Fact]
    public void DescriptionFallsBackToTheSiteDescriptionWhenThePageHasNoText()
    {
        var resolved = SeoResolver.Resolve(
            [Blank("Kontakt")],
            Derived(firstTextBlock: null, siteDescription: "Webbureau der bygger hjemmesider i Umbraco."));

        Assert.Equal("Webbureau der bygger hjemmesider i Umbraco.", resolved.Description);
    }

    [Fact]
    public void DescriptionIsEmptyRatherThanInventedWhenThereIsNothingToSay() =>
        Assert.Equal(string.Empty, SeoResolver.Resolve([Blank("Tom side")], Derived()).Description);

    // ---- title ----------------------------------------------------------------------------

    [Fact]
    public void TitleFallsBackToTheTemplateAppliedToTheNodeName() =>
        Assert.Equal("Ydelser — JE Innovation",
            SeoResolver.Resolve([Blank("Ydelser")], Derived(nodeName: "Ydelser")).Title);

    [Fact]
    public void TitleIsTheNodeNameWhenEvenTheTemplateIsBlank() =>
        Assert.Equal("Ydelser",
            SeoResolver.Resolve([Blank("Ydelser")], Derived(titleTemplate: null)).Title);

    [Fact]
    public void TitleIsNeverInheritedFromAnAncestor()
    {
        // Inheriting a parent's literal title would give every child the same <title>.
        var chain = new[] { Blank("Hosting"), Blank("Ydelser") with { MetaTitle = "Ydelsernes titel" } };

        Assert.Equal("Hosting — JE Innovation",
            SeoResolver.Resolve(chain, Derived(nodeName: "Hosting")).Title);
    }

    [Fact]
    public void ATemplateWithoutAPlaceholderIsUsedAsTheTitleItself() =>
        Assert.Equal("JE Innovation",
            SeoResolver.Resolve([Blank("Ydelser")], Derived(titleTemplate: "JE Innovation")).Title);

    // ---- share image ----------------------------------------------------------------------

    [Fact]
    public void ShareImageFallsBackToTheFirstImageThenTheDefault()
    {
        var withOwnImage = SeoResolver.Resolve(
            [Blank("Ydelser")],
            Derived(firstImage: "/media/share.jpg", defaultShareImage: "/media/default.jpg"));
        var withoutOwnImage = SeoResolver.Resolve(
            [Blank("Ydelser")],
            Derived(firstImage: null, defaultShareImage: "/media/default.jpg"));

        Assert.Equal("/media/share.jpg", withOwnImage.ShareImage);
        Assert.Equal("/media/default.jpg", withoutOwnImage.ShareImage);
    }

    [Fact]
    public void ShareImageInheritsFromAnAncestorBeforeLookingAtThePageContent()
    {
        var chain = new[] { Blank("Hosting"), Blank("Ydelser") with { ShareImage = "/media/ydelser.jpg" } };

        Assert.Equal("/media/ydelser.jpg",
            SeoResolver.Resolve(chain, Derived(firstImage: "/media/side.jpg")).ShareImage);
    }

    [Fact]
    public void ShareImageIsNullWhenThereIsNoImageAnywhere() =>
        Assert.Null(SeoResolver.Resolve([Blank("Ydelser")], Derived()).ShareImage);

    // ---- canonical ------------------------------------------------------------------------

    [Fact]
    public void CanonicalDefaultsToTheNodesOwnUrl() =>
        Assert.Equal("https://jeinnovation.dk/ydelser/",
            SeoResolver.Resolve([Blank("Ydelser")], Derived()).CanonicalUrl);

    [Fact]
    public void CanonicalIsNeverInheritedFromAnAncestor()
    {
        // An inherited canonical would point this page at a different page.
        var chain = new[]
        {
            Blank("Hosting"),
            Blank("Ydelser") with { CanonicalUrl = "https://jeinnovation.dk/ydelser/" },
        };

        Assert.Equal("https://jeinnovation.dk/hosting/",
            SeoResolver.Resolve(chain, Derived(nodeUrl: "https://jeinnovation.dk/hosting/")).CanonicalUrl);
    }

    [Fact]
    public void CanonicalSetOnTheNodeItselfIsRespected() =>
        Assert.Equal("https://jeinnovation.dk/kampagne/",
            SeoResolver.Resolve(
                [Blank("Ydelser") with { CanonicalUrl = "https://jeinnovation.dk/kampagne/" }],
                Derived()).CanonicalUrl);

    // ---- key facts and hide-from-search ---------------------------------------------------

    [Fact]
    public void KeyFactsInheritDownTheTree()
    {
        var chain = new[] { Blank("Hosting"), Blank("Forside") with { KeyFacts = "Servere i Tyskland." } };

        Assert.Equal("Servere i Tyskland.", SeoResolver.Resolve(chain, Derived()).KeyFacts);
    }

    [Fact]
    public void HideFromSearchIsNotInherited()
    {
        var chain = new[] { Blank("Ydelser"), Blank("Forside") with { HideFromSearch = true } };

        Assert.False(SeoResolver.Resolve(chain, Derived()).HideFromSearch);
    }

    [Fact]
    public void HideFromSearchOnTheNodeItselfCounts() =>
        Assert.True(SeoResolver.Resolve([Blank("Ydelser") with { HideFromSearch = true }], Derived()).HideFromSearch);

    // ---- Review Focus 1: a page with nothing on it ----------------------------------------

    [Fact]
    public void APageWithNoValuesAndNoContentStillGetsATitleAndACanonical()
    {
        var resolved = SeoResolver.Resolve([Blank("Ny side")], Derived(
            nodeName: "Ny side",
            nodeUrl: "https://jeinnovation.dk/ny-side/",
            titleTemplate: Template));

        Assert.Equal("Ny side — JE Innovation", resolved.Title);
        Assert.Equal("https://jeinnovation.dk/ny-side/", resolved.CanonicalUrl);
    }

    [Fact]
    public void AnEmptyChainStillProducesATitleAndACanonical()
    {
        var resolved = SeoResolver.Resolve([], Derived(nodeName: "Ny side"));

        Assert.Equal("Ny side — JE Innovation", resolved.Title);
        Assert.Equal("https://jeinnovation.dk/ydelser/", resolved.CanonicalUrl);
    }

    // ---- the backoffice panel -------------------------------------------------------------

    [Fact]
    public void ExplainNamesTheSourceNodeForAnInheritedValue()
    {
        var chain = new[] { Blank("Hosting"), Blank("Ydelser") with { MetaDescription = "Ydelsernes" } };

        var description = SeoResolver.Explain(chain, Derived()).Single(e => e.Field == "Beskrivelse");

        Assert.Equal("Ydelsernes", description.Value);
        Assert.Equal("arvet fra Ydelser", description.Source);
    }

    [Fact]
    public void ExplainSaysWhenTheValueIsTheNodesOwn()
    {
        var chain = new[] { Blank("Hosting") with { MetaDescription = "Sidens egen" } };

        Assert.Equal("siden selv",
            SeoResolver.Explain(chain, Derived()).Single(e => e.Field == "Beskrivelse").Source);
    }

    [Fact]
    public void ExplainSaysWhenTheValueComesFromTheContent()
    {
        var explained = SeoResolver.Explain([Blank("Ydelser")], Derived(firstTextBlock: "Noget tekst."));

        Assert.Equal("udledt af indholdet",
            explained.Single(e => e.Field == "Beskrivelse").Source);
    }

    [Fact]
    public void ExplainCoversEveryFieldTheEditorCanFillIn()
    {
        var fields = SeoResolver.Explain([Blank("Ydelser")], Derived()).Select(e => e.Field);

        Assert.Equal(["Titel", "Beskrivelse", "Delebillede", "Canonical", "Nøglefakta"], fields);
    }

    // ---- the page's own summary beats an inherited description -----------------------------

    [Fact]
    public void APagesOwnSummaryBeatsTheDescriptionItWouldInherit()
    {
        // Every child page would otherwise carry its parent's description, so ten pages would share
        // one snippet in Google and one answer for an AI crawler. A summary written for the page IS
        // the page saying something about itself.
        var chain = new[]
        {
            new SeoValues("Ny webshop til kunde", null, null, null, null, null, false),
            new SeoValues("Cases", null, "Udvalgte opgaver.", null, null, null, false),
        };

        var resolved = SeoResolver.Resolve(chain, Derived(ownSummary: "En webshop bygget i Umbraco."));

        Assert.Equal("En webshop bygget i Umbraco.", resolved.Description);
    }

    [Fact]
    public void WhatTheEditorTypedOnThePageStillWinsOverItsSummary()
    {
        var chain = new[]
        {
            new SeoValues("Ny webshop til kunde", null, "Skrevet i hånden.", null, null, null, false),
        };

        var resolved = SeoResolver.Resolve(chain, Derived(ownSummary: "En webshop bygget i Umbraco."));

        Assert.Equal("Skrevet i hånden.", resolved.Description);
    }

    [Fact]
    public void WithoutASummaryTheDescriptionStillInherits()
    {
        var chain = new[]
        {
            new SeoValues("Ny webshop til kunde", null, null, null, null, null, false),
            new SeoValues("Cases", null, "Udvalgte opgaver.", null, null, null, false),
        };

        Assert.Equal("Udvalgte opgaver.", SeoResolver.Resolve(chain, Derived()).Description);
    }

    [Fact]
    public void TheExplanationSaysTheSummaryIsTheSource()
    {
        var chain = new[]
        {
            new SeoValues("Ny webshop til kunde", null, null, null, null, null, false),
            new SeoValues("Cases", null, "Udvalgte opgaver.", null, null, null, false),
        };

        var description = SeoResolver
            .Explain(chain, Derived(ownSummary: "En webshop bygget i Umbraco."))
            .Single(e => e.Field == "Beskrivelse");

        Assert.Equal("En webshop bygget i Umbraco.", description.Value);
        Assert.Equal("sidens resumé", description.Source);
    }
}
