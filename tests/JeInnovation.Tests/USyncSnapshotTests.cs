using JeInnovation.Web.Site.Seeding;

namespace JeInnovation.Tests;

/// <summary>
///     Once a uSync snapshot is committed it is what builds a fresh install, so these guards protect
///     the one artefact a clean checkout depends on - including the two failure modes that are
///     invisible until much later: a snapshot exported on Windows (which then re-imports on every
///     boot, forever) and a snapshot missing a node that configuration points at by key.
///     <para>
///         There is no snapshot yet: the site starts from the seeder. The guards that need one are
///         skipped with <see cref="NoSnapshotYet" />; remove the Skip once the first export from the
///         Linux container is committed under <c>src/JeInnovation.Web/uSync/v17</c>.
///     </para>
/// </summary>
public class USyncSnapshotTests
{
    internal const string NoSnapshotYet =
        "No uSync snapshot is committed yet (the site starts from the seeder). Un-skip after the first export from the Linux container.";

    private static string Snapshot => RepoPath.Combine("src/JeInnovation.Web/uSync/v17");

    private static IReadOnlyList<string> Files(string folder) =>
        Directory.Exists(Path.Combine(Snapshot, folder))
            ? Directory.GetFiles(Path.Combine(Snapshot, folder), "*.config")
            : [];

    [Fact(Skip = NoSnapshotYet)]
    public void TheSnapshotExists() => Assert.True(Directory.Exists(Snapshot), $"missing {Snapshot}");

    [Fact(Skip = NoSnapshotYet)]
    public void NoSnapshotFileWasExportedOnWindows()
    {
        // uSync sorts properties culture-sensitively; a Windows export never matches what the Linux
        // server re-serialises, so those items are re-imported on EVERY boot. CRLF is the tell.
        var offenders = Directory
            .EnumerateFiles(Snapshot, "*.config", SearchOption.AllDirectories)
            .Where(file => File.ReadAllText(file).Contains('\r'))
            .Select(file => Path.GetRelativePath(Snapshot, file))
            .ToArray();

        Assert.Empty(offenders);
    }

    [Fact(Skip = NoSnapshotYet)]
    public void SnapshotCarriesTheFixedGuidNodes()
    {
        var content = Files("Content").Select(File.ReadAllText).ToArray();

        Assert.Contains(content, file =>
            file.Contains(SiteSeedKeys.NotFoundNode.ToString(), StringComparison.OrdinalIgnoreCase));
        Assert.Contains(content, file =>
            file.Contains(SiteSeedKeys.FooterLinksFolder.ToString(), StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void NoCustomerDataIsCommitted()
    {
        // There is no contact form, so no message nodes should ever appear here. If one does, it is
        // a visitor's words, and it does not belong in version control. Passes trivially until a
        // snapshot exists.
        var offenders = Files("Content")
            .Where(f => File.ReadAllText(f).Contains("<ContentType>message</ContentType>", StringComparison.Ordinal))
            .Select(Path.GetFileName)
            .ToArray();

        Assert.Empty(offenders);
    }
}
