using System.Text.RegularExpressions;

namespace JeInnovation.Tests;

/// <summary>
///     The page must make no third-party request before cookie consent: no external stylesheet,
///     font, script or iframe. Plain links to Instagram, Facebook or Google Maps are fine - a link is
///     not a resource request - so anchor tags are stripped before matching. The Google tag, when the
///     editor has set one, is built in site.js after a yes in the cookie banner, which is why no view
///     may name a Google URL.
/// </summary>
public class NoExternalResourcesTests
{
    private static readonly string[] Roots =
    [
        "src/JeInnovation.Web/Views",
        "src/JeInnovation.Web/wwwroot/css",
    ];

    private static readonly Regex AnchorTag = new("<a\\b[^>]*>", RegexOptions.IgnoreCase);

    private static readonly Regex ExternalResource = new(
        """(?:href|src|srcset|data-src)\s*=\s*["']?https?://|@import\s+(?:url\()?\s*["']?https?://""",
        RegexOptions.IgnoreCase);

    [Fact]
    public void NoFileRequestsAThirdPartyHost()
    {
        var offenders = ScannedFiles()
            .Where(f => ExternalResource.IsMatch(AnchorTag.Replace(File.ReadAllText(f), string.Empty)))
            .Select(f => Path.GetRelativePath(RepoPath.Root, f))
            .ToArray();

        Assert.Empty(offenders);
    }

    [Fact]
    public void TheScanIsNotVacuous()
    {
        // A missing directory contributes no files, so without this the first test could pass
        // by scanning nothing at all.
        Assert.NotEmpty(ScannedFiles());
    }

    private static IEnumerable<string> ScannedFiles() =>
        Roots
            .Select(RepoPath.Combine)
            .Where(Directory.Exists)
            .SelectMany(d => Directory.EnumerateFiles(d, "*.*", SearchOption.AllDirectories));
}
