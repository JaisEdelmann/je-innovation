namespace JeInnovation.Tests;

/// <summary>
///     The documentation carries the things that are not in the code: how a snapshot is exported
///     without breaking it, and how the site is deployed. Each of
///     those is something a future reader cannot work out from the source, so each is asserted.
/// </summary>
public class DocumentationTests
{
    private static string Readme => File.ReadAllText(RepoPath.Combine("README.md"));
    private static string Deploy => File.ReadAllText(RepoPath.Combine("docs/deploy.md"));

    [Fact]
    public void ReadmeDocumentsTheLinuxOnlyUSyncExport()
    {
        Assert.Contains("uSync", Readme, StringComparison.Ordinal);
        Assert.Contains("docker compose run", Readme, StringComparison.Ordinal);
        Assert.True(
            Readme.Contains("never", StringComparison.OrdinalIgnoreCase)
            && Readme.Contains("Windows", StringComparison.Ordinal),
            "README must say the export is never made on Windows");
    }

    [Fact]
    public void ReadmeExplainsTheIdentifierLanguageRule()
    {
        Assert.Contains("English", Readme, StringComparison.Ordinal);
        Assert.Contains("Danish", Readme, StringComparison.Ordinal);
    }

    [Fact]
    public void DeployDocNamesCoolifyAndTheThreeVolumes()
    {
        Assert.Contains("Coolify", Deploy, StringComparison.Ordinal);
        Assert.Contains("/app/umbraco/Data", Deploy, StringComparison.Ordinal);
        Assert.Contains("/app/wwwroot/media", Deploy, StringComparison.Ordinal);
        Assert.Contains("/app/uSync", Deploy, StringComparison.Ordinal);
    }

    [Fact]
    public void DeployDocCarriesTheGoLiveChecklist()
    {
        Assert.Contains("Vis sitet i Google og AI", Deploy, StringComparison.Ordinal);
        Assert.Contains("DNS", Deploy, StringComparison.Ordinal);
        Assert.Contains("Search Console", Deploy, StringComparison.Ordinal);
    }

    [Fact]
    public void DeployDocWarnsAboutTheImagingKey() =>
        Assert.Contains("UMBRACO_IMAGING_HMAC", Deploy, StringComparison.Ordinal);
}
