using JeInnovation.Web.Site.Analytics;

namespace JeInnovation.Tests;

/// <summary>
///     The ID the editor pastes into the Forside node ends up in a script URL, so only the shapes
///     Google issues are accepted - and anything else means no statistics.
/// </summary>
public class GoogleTagTests
{
    [Theory]
    [InlineData("G-AB12CD34EF", "G-AB12CD34EF", false)]
    [InlineData("GTM-AB12CD3", "GTM-AB12CD3", true)]
    [InlineData("GT-ABCD1234", "GT-ABCD1234", false)]
    [InlineData("  g-ab12cd34ef  ", "G-AB12CD34EF", false)]
    public void AValidIdIsAccepted(string raw, string id, bool tagManager)
    {
        var tag = GoogleTag.Parse(raw);

        Assert.NotNull(tag);
        Assert.Equal(id, tag.Id);
        Assert.Equal(tagManager, tag.IsTagManager);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("UA-12345-1")]
    [InlineData("G-")]
    [InlineData("G-AB12\"><script>")]
    [InlineData("https://www.googletagmanager.com/gtag/js?id=G-AB12CD34EF")]
    public void AnythingElseMeansNoTag(string? raw) => Assert.Null(GoogleTag.Parse(raw));
}
