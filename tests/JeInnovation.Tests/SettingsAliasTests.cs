using System.Reflection;
using JeInnovation.Web.Site.Settings;

namespace JeInnovation.Tests;

/// <summary>
///     The no-double-entry rule, made mechanical. Phone, address, e-mail, CVR and
///     the rest exist in exactly one place - the Forside node - and everything reaches them through
///     <see cref="SiteSettings" />. A view that reads a raw alias has opened a second door to the
///     same data, and the next editor who changes one of them will not find the other.
/// </summary>
public class SettingsAliasTests
{
    private static IEnumerable<FieldInfo> AliasFields =>
        typeof(SettingsAliases)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral && f.FieldType == typeof(string));

    [Fact]
    public void EverySettingsAliasIsReadByTheAccessor()
    {
        var source = File.ReadAllText(RepoPath.Combine("src/JeInnovation.Web/Site/Settings/SiteSettings.cs"));

        var unused = AliasFields
            .Where(f => !source.Contains($"SettingsAliases.{f.Name}", StringComparison.Ordinal))
            .Select(f => f.Name)
            .ToArray();

        Assert.Empty(unused);
    }

    [Fact]
    public void AllListsEveryAlias()
    {
        var declared = AliasFields.Select(f => (string)f.GetRawConstantValue()!).OrderBy(a => a, StringComparer.Ordinal);

        Assert.Equal(declared, SettingsAliases.All.OrderBy(a => a, StringComparer.Ordinal));
    }

    [Fact]
    public void AliasesAreUnique() =>
        Assert.Equal(SettingsAliases.All.Count, SettingsAliases.All.Distinct(StringComparer.Ordinal).Count());

    [Fact]
    public void NoRazorViewReadsASettingsAliasAsALiteral()
    {
        var views = RepoPath.Combine("src/JeInnovation.Web/Views");
        if (!Directory.Exists(views))
        {
            // Views arrive in Task 13a; TheViewScanIsNotVacuous turns this into a real check then.
            return;
        }

        var offenders = Directory
            .EnumerateFiles(views, "*.cshtml", SearchOption.AllDirectories)
            .Select(file => (File: Path.GetRelativePath(RepoPath.Root, file), Text: File.ReadAllText(file)))
            .Where(v => SettingsAliases.All.Any(alias => v.Text.Contains($"\"{alias}\"", StringComparison.Ordinal)))
            .Select(v => v.File)
            .ToArray();

        Assert.Empty(offenders);
    }

    [Fact]
    public void TheSettingsTheCompanyIsIdentifiedByAreAllPresent()
    {
        // The facts that appear in the footer, the header, JSON-LD and llms.txt. If one of these
        // ever leaves SettingsAliases, it has moved into a view or a block - which is the failure
        // this whole class exists to prevent.
        Assert.All(
            new[] { "phone", "email", "address", "postalCode", "city", "cvr", "colorBackground" },
            alias => Assert.Contains(alias, SettingsAliases.All));
    }
}
