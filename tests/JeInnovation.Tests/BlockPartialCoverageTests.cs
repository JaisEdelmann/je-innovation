using JeInnovation.Web.Site.Seeding;

namespace JeInnovation.Tests;

/// <summary>
///     Schema and views must stay in step. A block whose element type exists but whose partial does
///     not renders as nothing - the editor adds the block, publishes, and sees an empty gap with no
///     error anywhere. A partial with no element type is dead code. Both are caught here.
/// </summary>
public class BlockPartialCoverageTests
{
    private static string PartialsDir => RepoPath.Combine("src/JeInnovation.Web/Views/Partials/blocklist");

    [Fact]
    public void ThereAreSeventeenBlocks() => Assert.Equal(17, DocTypeBuilder.BlockAliases.Count);

    [Fact]
    public void EveryBlockAliasHasARenderingPartial()
    {
        var missing = DocTypeBuilder.BlockAliases
            .Where(alias => !File.Exists(Path.Combine(PartialsDir, alias + ".cshtml")))
            .ToArray();

        Assert.Empty(missing);
    }

    [Fact]
    public void ThereAreNoPartialsWithoutABlockAlias()
    {
        var orphans = Directory.EnumerateFiles(PartialsDir, "*.cshtml")
            .Select(Path.GetFileNameWithoutExtension)
            .Except(DocTypeBuilder.BlockAliases)
            .ToArray();

        Assert.Empty(orphans);
    }

    [Fact]
    public void BlockAliasesAreUnique() =>
        Assert.Equal(DocTypeBuilder.BlockAliases.Count, DocTypeBuilder.BlockAliases.Distinct().Count());

    [Fact]
    public void BlockAliasesAreCamelCaseAndEndInBlock() =>
        Assert.All(DocTypeBuilder.BlockAliases, alias =>
        {
            Assert.EndsWith("Block", alias, StringComparison.Ordinal);
            Assert.True(char.IsLower(alias[0]), $"'{alias}' must start lowercase");
        });
}
