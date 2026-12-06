using System.Text.Json;
using JeInnovation.Web.Site.Seeding;

namespace JeInnovation.Tests;

public class ErrorPageConfigurationTests
{
    [Fact]
    public void AppSettingsPointsAtTheSeededNotFoundNode()
    {
        var json = File.ReadAllText(RepoPath.Combine("src/JeInnovation.Web/appsettings.json"));
        using var doc = JsonDocument.Parse(json);
        var key = doc.RootElement
            .GetProperty("Umbraco").GetProperty("CMS").GetProperty("Content")
            .GetProperty("Error404Collection")[0].GetProperty("ContentKey").GetString();
        Assert.Equal(SiteSeedKeys.NotFoundNode.ToString(), key);
    }
}
