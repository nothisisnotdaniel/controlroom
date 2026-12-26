using System.Globalization;
using System.Text.Json;

namespace ControlRoom.Server.Tests;

/// <summary>The <c>severity</c> the pill is built from (#188), as the pinned RoomKit sends it on
/// <c>GET /api/backlogs</c> and <c>GET /api/story</c>, for a file backlog and a GitHub backlog.</summary>
public sealed class SeverityApiTests
{
    [Theory]
    [InlineData("Category: security\nSeverity: low\n", "low")]
    [InlineData("Category: security\nSeverity: medium\n", "medium")]
    [InlineData("Category: security\nSeverity: high\n", "high")]
    [InlineData("Category: security\nSeverity: critical\n", "critical")]
    [InlineData("Category: security\n", null)]
    [InlineData("Category: security\nSeverity: urgent\n", null)]
    [InlineData("Category: security\nSeverity: High\n", null)]
    [InlineData("Category: bug\nSeverity: high\n", null)]
    [InlineData("Severity: high\n", null)]
    public async Task FileBacklog_GivesTheLevelOfASecurityStoryElseNull(string lines, string? expected)
    {
        using TempFactoryRoot root = new();
        string alpha = root.AddProject("Alpha", "# Alpha\n\n- [?] [#1](backlog/001-a.md) A hole\n");
        TempFactoryRoot.AddStory(alpha, "001-a.md", "# 001 A hole\n\n" + lines + "\n## What\n\nx\n");
        using ServerFactory factory = new(root.Path);
        using HttpClient client = factory.CreateTokenClient();

        JsonElement entry = await GithubFixture.Entry(client, "Alpha");

        Assert.Equal(expected, Severity(entry.GetProperty("approval")[0]));
        Assert.Equal(expected, await StorySeverity(client, "Alpha", 1));
    }

    [Fact]
    public async Task GithubBacklog_GivesTheSeverityOfTheItemsJson()
    {
        string?[] levels = ["low", "medium", "high", "critical", null, "urgent"];
        using GithubFixture fixture = new();
        fixture.Items =
        [
            .. levels.Select((level, index) =>
                new GithubItem(index + 1, "?", "Hole", Category: "security", Story: "Text", Severity: level)),
            new GithubItem(7, "?", "Not security", Category: "bug", Story: "Text", Severity: "high"),
        ];
        fixture.Stop = null;
        using HttpClient client = await fixture.Start();

        JsonElement approval = (await GithubFixture.Entry(client, GithubFixture.Project)).GetProperty("approval");

        string?[] expected = ["low", "medium", "high", "critical", null, null, null];
        Assert.Equal(expected, approval.EnumerateArray().Select(Severity).ToArray());
        for (int index = 0; index < expected.Length; index++)
        {
            Assert.Equal(expected[index], await StorySeverity(client, GithubFixture.Project, index + 1));
        }
    }

    private static async Task<string?> StorySeverity(HttpClient client, string project, int number)
    {
        using JsonDocument json = JsonDocument.Parse(await client.GetStringAsync(
            "/api/story?project=" + project + "&number=" + number.ToString(CultureInfo.InvariantCulture)));
        return Severity(json.RootElement);
    }

    /// <summary>The <c>severity</c> property, which must be there: a string or JSON <c>null</c>.</summary>
    private static string? Severity(JsonElement element)
    {
        return element.GetProperty("severity").GetString();
    }
}
