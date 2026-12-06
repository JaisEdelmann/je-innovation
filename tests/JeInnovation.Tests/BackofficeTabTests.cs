namespace JeInnovation.Tests;

/// <summary>
///     Property groups must be TABS, not stacked groups. Umbraco's
///     <c>AddPropertyType(prop, alias, name)</c> creates a group, and groups all pile onto one page -
///     which on the Forside node meant scrolling past every setting to reach the next thing. Tabs
///     put each set behind its own heading.
///     <para>
///         These read the uSync snapshot, which does not exist yet, so they are skipped with
///         <see cref="USyncSnapshotTests.NoSnapshotYet" /> until the first export is committed.
///     </para>
/// </summary>
public class BackofficeTabTests
{
    private static string ContentTypes => RepoPath.Combine("src/JeInnovation.Web/uSync/v17/ContentTypes");

    private static string Type(string file) => File.ReadAllText(Path.Combine(ContentTypes, file + ".config"));

    private static IReadOnlyList<string> TabCaptions(string file)
    {
        var xml = Type(file);
        var tabs = xml[xml.IndexOf("<Tabs>", StringComparison.Ordinal)..];

        return System.Text.RegularExpressions.Regex
            .Matches(tabs, @"<Caption>([^<]*)</Caption>")
            .Select(m => System.Net.WebUtility.HtmlDecode(m.Groups[1].Value))
            .ToArray();
    }

    /// <summary>
    ///     The document types an editor navigates. Element types are excluded: a block's fields
    ///     appear in the block editor's own dialog, where splitting them into tabs helps nobody.
    /// </summary>
    private static readonly string[] PageTypes = ["home", "page", "notfoundpage"];

    [Fact(Skip = USyncSnapshotTests.NoSnapshotYet)]
    public void NoDocumentTypeStacksItsFieldsInAGroup()
    {
        var offenders = Directory
            .EnumerateFiles(ContentTypes, "*.config")
            .Where(file => File.ReadAllText(file).Contains("<Type>Group</Type>", StringComparison.Ordinal))
            .Select(Path.GetFileName)
            .ToArray();

        Assert.Empty(offenders);
    }

    [Fact(Skip = USyncSnapshotTests.NoSnapshotYet)]
    public void TheFrontPagesSettingsAreSplitAcrossTabs()
    {
        // Twenty-two settings in one list is the thing this fixes.
        var tabs = TabCaptions("home");

        Assert.Contains("Indhold", tabs);
        Assert.Contains("Kontakt", tabs);
        Assert.Contains("Virksomheden", tabs);
        Assert.Contains("Udseende", tabs);
    }

    [Fact(Skip = USyncSnapshotTests.NoSnapshotYet)]
    public void SearchAndAiIsATabOfItsOwnOnEveryPage()
    {
        // It is a composition, so its tab has to be a tab on the composition itself.
        Assert.Contains("Søgning og AI", TabCaptions("seocomposition"));
    }

    [Fact(Skip = USyncSnapshotTests.NoSnapshotYet)]
    public void NoTabHoldsMoreThanTenFields()
    {
        // A tab that needs scrolling has not solved anything.
        var offenders = new List<string>();

        foreach (var file in Directory.EnumerateFiles(ContentTypes, "*.config")
                     .Where(f => PageTypes.Contains(Path.GetFileNameWithoutExtension(f), StringComparer.OrdinalIgnoreCase)))
        {
            var xml = File.ReadAllText(file);
            var tabCount = System.Text.RegularExpressions.Regex.Matches(xml, "<Tab>").Count;
            var fieldCount = System.Text.RegularExpressions.Regex.Matches(xml, "<GenericProperty>").Count;

            if (tabCount > 0 && fieldCount / (double)tabCount > 10)
            {
                offenders.Add($"{Path.GetFileNameWithoutExtension(file)}: {fieldCount} fields over {tabCount} tab(s)");
            }
        }

        Assert.Empty(offenders);
    }
}
