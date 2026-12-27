using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using RoomKit;

namespace ControlRoom.Server.Tests;

/// <summary>#185 (finished by #222): with RoomKit 0.8.0 every push carries the app badge, the blocked-job count that
/// FactoryModule's default badge source reads fresh at each push. ControlRoom sets no source of its own, so the badge is
/// the count of needs-human jobs, the same count the board shows.</summary>
public sealed class PushBadgeTests
{
    [Fact]
    public async Task TestPush_CarriesTheBlockedCount_TheSameAsTheBoardsNeedsHumanJobs()
    {
        using TempFactoryRoot root = new();
        root.AddJob("1-blocked", JobSamples.State("Alpha", "needs-human", 1));
        root.AddJob("2-blocked", JobSamples.State("Beta", "needs-human", 2));
        root.AddJob("3-build", JobSamples.State("Alpha", "build", 1));
        using ServerFactory factory = new(root.Path);
        using HttpClient client = factory.CreateTokenClient();
        using PushReceiver receiver = new();
        (await PushTestData.Subscribe(client, receiver, PushTestData.AppleEndpoint)).Dispose();

        using HttpResponseMessage response = await client.PostAsync(PushEndpoint.TestRoute, null);

        Assert.Equal("{\"sent\":1}", await response.Content.ReadAsStringAsync());
        using JsonDocument payload = JsonDocument.Parse(receiver.DecryptText(factory.Push.Requests.Single().Body));
        int badge = payload.RootElement.GetProperty("badge").GetInt32();
        Assert.Equal(2, badge);
        using JsonDocument board = JsonDocument.Parse(await client.GetStringAsync("/api/board"));
        int needsHuman = board.RootElement.GetProperty("jobs").EnumerateArray()
            .Count(job => job.GetProperty("stage").GetString() == "needs-human");
        Assert.Equal(needsHuman, badge);
    }

    [Fact]
    public async Task TestPush_CarriesBadgeZero_WhenNoJobIsBlocked()
    {
        using TempFactoryRoot root = new();
        root.AddJob("1-build", JobSamples.State("Alpha", "build", 1));
        root.AddJob("2-done", JobSamples.State("Alpha", "done", 1));
        using ServerFactory factory = new(root.Path);
        using HttpClient client = factory.CreateTokenClient();
        using PushReceiver receiver = new();
        (await PushTestData.Subscribe(client, receiver, PushTestData.AppleEndpoint)).Dispose();

        (await client.PostAsync(PushEndpoint.TestRoute, null)).Dispose();

        using JsonDocument payload = JsonDocument.Parse(receiver.DecryptText(factory.Push.Requests.Single().Body));
        Assert.Equal(0, payload.RootElement.GetProperty("badge").GetInt32());
    }

    [Fact]
    public void BadgeSource_IsRoomKitsDefault_AndControlRoomSetsNoneOfItsOwn()
    {
        using TempFactoryRoot root = new();
        using ServerFactory factory = new(root.Path);

        IPushBadgeSource source = Assert.Single(factory.Services.GetServices<IPushBadgeSource>());
        Assert.Equal(typeof(IPushBadgeSource).Assembly, source.GetType().Assembly);
        string src = AccessTokenTests.SourceFolder();
        foreach (string file in Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar, StringComparison.Ordinal)
                || file.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            {
                continue;
            }

            string text = File.ReadAllText(file);
            Assert.DoesNotContain("IPushBadgeSource", text, StringComparison.Ordinal);
            Assert.DoesNotContain("SetPushBadge", text, StringComparison.Ordinal);
        }
    }

    /// <summary>#185 AC-7 and #222 AC-10: the App badge section of docs/push.md says server pushes carry the badge
    /// (and neither it nor CLAUDE.md that they do not yet), and CLAUDE.md's Docs index lists docs/search.md, which
    /// exists. Whitespace is collapsed.</summary>
    [Fact]
    public void PushDoc_AppBadgeSaysPushesCarryTheBadge_AndTheDocsIndexListsSearch()
    {
        string folder = Path.GetDirectoryName(Path.GetDirectoryName(AccessTokenTests.SourceFolder()))!;
        string claude = RepoDocs.Claude();
        string push = RepoDocs.Doc("push.md");
        int from = push.IndexOf("- App badge (#476):", StringComparison.Ordinal);
        Assert.True(from >= 0);
        int to = push.IndexOf(" ## Server", from, StringComparison.Ordinal);
        Assert.True(to > from);
        string badge = push[from..to];

        Assert.Contains("every server push carries `badge` = the blocked count", badge, StringComparison.Ordinal);
        Assert.Contains("ControlRoom registers no badge source of its own", badge, StringComparison.Ordinal);
        Assert.DoesNotContain("do not carry `badge` yet", badge, StringComparison.Ordinal);
        Assert.DoesNotContain("stale while the app is closed", badge, StringComparison.Ordinal);
        Assert.DoesNotContain("do not carry `badge` yet", claude, StringComparison.Ordinal);
        Assert.DoesNotContain("stale while the app is closed", claude, StringComparison.Ordinal);
        string docs = claude[claude.IndexOf("## Docs", StringComparison.Ordinal)..];
        Assert.Contains("- `docs/search.md`:", docs, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(folder, "docs", "search.md")));
    }
}
