using JeInnovation.Web.Site;

namespace JeInnovation.Tests;

/// <summary>
///     Umbraco hands back the empty string, not null, for a textstring the editor never filled in.
///     Every "her egen tekst, ellers navnet" fallback in the views was written as <c>?? name</c>,
///     which an empty string sails straight past: the link rendered with no text at all and the
///     image with an empty alt. The fallback has to be "first one that actually says something".
/// </summary>
public class FallbackTextTests
{
    [Fact]
    public void AnEmptyStringIsNotAnAnswer() =>
        Assert.Equal("Find vej", FallbackText.First("", "Find vej"));

    [Fact]
    public void NeitherIsWhitespace() =>
        Assert.Equal("Find vej", FallbackText.First("   ", "Find vej"));

    [Fact]
    public void NullFallsThroughToo() =>
        Assert.Equal("Find vej", FallbackText.First(null, "Find vej"));

    [Fact]
    public void HerOwnTextWins() =>
        Assert.Equal("Se alle ydelser", FallbackText.First("Se alle ydelser", "Ydelser"));

    [Fact]
    public void TheFirstOfSeveralThatSaysSomethingWins() =>
        Assert.Equal("Ydelser", FallbackText.First(null, "", "Ydelser", "Side 3"));

    [Fact]
    public void NothingAtAllIsNullSoTheViewCanDropTheAttribute() =>
        Assert.Null(FallbackText.First(null, "", "  "));

    [Fact]
    public void NoViewFallsBackWithTheCoalescingOperatorAnyMore()
    {
        // `?? link.Name` / `?? image.Name` is the bug, not a style: it compiles, it reads correctly,
        // and it silently renders nothing. The fallback belongs to FallbackText.First.
        var offenders = Directory
            .EnumerateFiles(RepoPath.Combine("src/JeInnovation.Web/Views"), "*.cshtml", SearchOption.AllDirectories)
            .Where(f => File.ReadAllText(f).Contains("?? ", StringComparison.Ordinal)
                        && System.Text.RegularExpressions.Regex.IsMatch(
                            File.ReadAllText(f), @"\?\?\s*[\w\[\]\.]+\.Name"))
            .Select(Path.GetFileName)
            .ToArray();

        Assert.Empty(offenders);
    }
}
