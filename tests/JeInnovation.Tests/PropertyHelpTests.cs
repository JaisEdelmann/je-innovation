using System.Text.RegularExpressions;

namespace JeInnovation.Tests;

/// <summary>
///     The spec promises the editor help text where a field's behaviour is not obvious from its
///     caption: what a blank SEO field falls back to, and what a machine-readable dropdown token
///     means. The editor works without support, so a field they cannot interpret is a field they will not use.
/// </summary>
public class PropertyHelpTests
{
    private static string Seeder => File.ReadAllText(
        RepoPath.Combine("src/JeInnovation.Web/Site/Seeding/SiteSeedHandler.cs"));

    /// <summary>The seeder's `Prop(...)` call for one alias, up to the end of its argument list.</summary>
    private static string PropCall(string alias)
    {
        var match = Regex.Match(
            Seeder,
            $@"Prop\(\s*(?:SiteSchema\.Props\.\w+|SettingsAliases\.\w+|""{Regex.Escape(alias)}"")[^;]*?\),\n",
            RegexOptions.Singleline);

        return match.Success ? match.Value : string.Empty;
    }

    private static string PropCallByReference(string reference)
    {
        var start = Seeder.IndexOf($"Prop({reference},", StringComparison.Ordinal);
        if (start < 0)
        {
            start = Seeder.IndexOf($"Prop({reference}, ", StringComparison.Ordinal);
        }

        Assert.True(start > 0, $"the seeder has no Prop({reference}, …) call");

        var end = Seeder.IndexOf("),\n", start, StringComparison.Ordinal);

        return Seeder[start..(end < 0 ? Seeder.Length : end)];
    }

    [Theory]
    [InlineData("SiteSchema.Props.MetaTitle")]
    [InlineData("SiteSchema.Props.MetaDescription")]
    [InlineData("SiteSchema.Props.ShareImage")]
    [InlineData("SiteSchema.Props.CanonicalUrl")]
    [InlineData("SiteSchema.Props.KeyFacts")]
    [InlineData("SiteSchema.Props.HideFromSearch")]
    public void EverySeoFieldExplainsItself(string reference) =>
        Assert.Contains("description:", PropCallByReference(reference), StringComparison.Ordinal);

    [Fact]
    public void TheDescriptionSaysWhatABlankDescriptionInherits()
    {
        // The whole point of the inheritance is lost if the editor cannot tell "empty" from "inherited".
        var call = PropCallByReference("SiteSchema.Props.MetaDescription");

        Assert.Contains("arves", call, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Forside", call, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("SiteSchema.Props.Background")]
    [InlineData("SiteSchema.Props.Label")]
    [InlineData("SiteSchema.Props.HideRule")]
    [InlineData("SiteSchema.Props.AnchorId")]
    [InlineData("SiteSchema.Props.HideFromNavigation")]
    [InlineData("SettingsAliases.ColorBackground")]
    [InlineData("SettingsAliases.ColorText")]
    [InlineData("SettingsAliases.ColorAccent")]
    [InlineData("SettingsAliases.ColorSurface")]
    [InlineData("SettingsAliases.ColorLink")]
    public void TheFieldWhoseBehaviourIsNotObviousExplainsItself(string reference) =>
        Assert.Contains("description:", PropCallByReference(reference), StringComparison.Ordinal);

    [Theory]
    [InlineData("\"mediaType\"")]
    [InlineData("\"height\"")]
    [InlineData("\"headingLevel\"")]
    [InlineData("\"imagePosition\"")]
    [InlineData("\"style\"")]
    [InlineData("\"variant\"")]
    [InlineData("\"layout\"")]
    [InlineData("\"illustration\"")]
    public void EveryTokenDropdownTranslatesItsValues(string reference)
    {
        // The stored values are machine tokens (billede/video, foer/efter, moerk) precisely so the
        // code can match on them; the caption is where they are turned back into Danish.
        Assert.Contains("description:", PropCallByReference(reference), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("SettingsAliases.ColorText")]
    [InlineData("SettingsAliases.ColorLink")]
    public void TheTextColoursSayAnUnreadablePickIsCorrected(string reference) =>
        Assert.Contains("automatisk mørkere", PropCallByReference(reference), StringComparison.Ordinal);
}
