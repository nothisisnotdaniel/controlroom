using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ControlRoom.Server.Tests;

/// <summary><c>GET /api/backlogs</c> sends RoomKit's estimate of each open and proposed item, worked out from the
/// states of the factory's past jobs without a job.py run (docs/estimates.md).</summary>
public sealed class EstimateApiTests
{
    private const string Backlog =
        "# Backlog\n\n- [ ] [#1](backlog/001-open.md) Open item\n- [?] [#2](backlog/002-proposal.md) Proposal\n"
        + "- [h] [#3](backlog/003-task.md) Hand task\n- [x] [#4](backlog/004-done.md) Done item\n"
        + "- [ ] No number: nothing to plan\n- [?] Unnumbered proposal: nothing to plan\n";

    [Fact]
    public void Module_ReadsTheJobStateFile()
    {
        FactoryModule module = ControlRoomApp.Module();

        Assert.Equal(JobReader.StateFileName, module.EstimateStateFile);
        Assert.Same(ControlRoomApp.Jobs, module.Jobs);
    }

    [Fact]
    public async Task FileBacklog_OnlyNumberedOpenAndProposedItemsHaveAnEstimate()
    {
        using TempFactoryRoot root = Root();
        for (int job = 1; job <= 5; job++)
        {
            root.AddJob(job + "-past", State(minutes: job * 10, tokens: job * 1_000_000));
        }

        using ServerFactory server = new(root.Path);
        using HttpClient client = server.CreateTokenClient();

        JsonElement entry = await GithubFixture.Entry(client, "Alpha");

        JsonElement open = Estimate(entry, "open", 0);
        Assert.Equal("project+category", open.GetProperty("group").GetString());
        Assert.Equal(5, open.GetProperty("jobs").GetInt32());
        AssertSpread(open.GetProperty("runtime"), 1200, 1800, 2400);
        AssertSpread(open.GetProperty("tokens"), 2_000_000, 3_000_000, 4_000_000);
        // The proposal's story has no category, so its estimate is the one of all jobs.
        JsonElement proposal = Estimate(entry, "approval", 0);
        Assert.Equal("all", proposal.GetProperty("group").GetString());
        Assert.Equal(5, proposal.GetProperty("jobs").GetInt32());
        AssertNull(entry, ("open", 1), ("approval", 1), ("user", 0), ("done", 0));
        // A file project never runs job.py (AC-5).
        Assert.Empty(server.JobPy.Calls);
    }

    [Fact]
    public async Task JobWithoutTokens_GivesANullTokensPart()
    {
        using TempFactoryRoot root = Root();
        root.AddJob("1-past", State(minutes: 35, tokens: null));

        JsonElement estimate = Estimate(await Alpha(root), "open", 0);

        Assert.Equal("all", estimate.GetProperty("group").GetString());
        AssertSpread(estimate.GetProperty("runtime"), 2100, 2100, 2100);
        Assert.Equal(JsonValueKind.Null, estimate.GetProperty("tokens").ValueKind);
    }

    [Fact]
    public async Task NoCountedJob_EveryEstimateIsNull()
    {
        using TempFactoryRoot root = Root();
        root.AddJob("1-running", State(stage: "build"));
        root.AddJob("2-refused", State(decision: "REJECT"));
        root.AddJob("3-spike", State(path: "spike"));
        root.AddJob("4-backwards", State(minutes: -1));
        root.AddJob("5-no-end", State(ended: null));
        root.AddJob("6-bad-stamp", State(ended: "soon"));

        AssertAllNull(await Alpha(root));
    }

    [Fact]
    public async Task NoJobsFolder_EveryEstimateIsNull()
    {
        using TempFactoryRoot root = Root();

        AssertAllNull(await Alpha(root));
    }

    [Fact]
    public async Task GithubBacklog_HasEstimatesAndTheRequestsStartNoJobPyRun()
    {
        using GithubFixture fixture = new(root => root.AddJob("1-past", State(minutes: 35, tokens: 6_000_000)));
        using HttpClient client = await fixture.Start();
        fixture.Server.Time.Advance(GithubFixture.CacheAge);
        await fixture.JobPy.WaitForCalls(2);
        await GithubFixture.WaitUntil(
            () => fixture.Reader.State(GithubFixture.Project).State == GithubReadState.Ready);
        int before = fixture.JobPy.Calls.Count;

        JsonElement entry = await GithubFixture.Entry(client, GithubFixture.Project);
        JsonElement again = await GithubFixture.Entry(client, GithubFixture.Project);

        Assert.True(entry.GetProperty("readable").GetBoolean());
        foreach (JsonElement estimate in new[]
                 {
                     Estimate(entry, "open", 0), Estimate(entry, "open", 1), Estimate(entry, "approval", 0),
                     Estimate(again, "open", 0),
                 })
        {
            Assert.Equal("all", estimate.GetProperty("group").GetString());
            Assert.Equal(1, estimate.GetProperty("jobs").GetInt32());
            AssertSpread(estimate.GetProperty("runtime"), 2100, 2100, 2100);
            AssertSpread(estimate.GetProperty("tokens"), 6_000_000, 6_000_000, 6_000_000);
        }

        AssertNull(entry, ("user", 0), ("done", 0));
        Assert.Equal(before, fixture.JobPy.Calls.Count);
        Assert.All(fixture.JobPy.Calls,
            call => Assert.Equal(GithubFixture.ShowArguments(GithubFixture.Project), call));
    }

    [Fact]
    public async Task LinkedAndBrokenStates_AreNotCounted()
    {
        using TempFactoryRoot root = Root();
        root.AddJob("1-good", State(minutes: 35, tokens: 6_000_000));
        string outside = Path.Combine(root.Path, ".outside");
        Directory.CreateDirectory(outside);
        string outsideState = Path.Combine(outside, JobReader.StateFileName);
        File.WriteAllText(outsideState, State(minutes: 600, tokens: 90_000_000));
        Directory.CreateSymbolicLink(Path.Combine(root.JobsPath, "2-linked"), outside);
        File.CreateSymbolicLink(
            Path.Combine(root.AddJob("3-linked-state", null), JobReader.StateFileName), outsideState);
        root.AddJob("4-broken", "{");
        root.AddJob("5-array", "[]");
        root.AddJob("6-empty", null);

        JsonElement estimate = Estimate(await Alpha(root), "open", 0);

        Assert.Equal(1, estimate.GetProperty("jobs").GetInt32());
        AssertSpread(estimate.GetProperty("runtime"), 2100, 2100, 2100);
        AssertSpread(estimate.GetProperty("tokens"), 6_000_000, 6_000_000, 6_000_000);
    }

    [Fact]
    public async Task LinkedJobsFolder_NoJobIsCounted()
    {
        using TempFactoryRoot root = Root();
        string real = Path.Combine(root.Path, ".real");
        Directory.CreateDirectory(Path.Combine(real, "1-past"));
        File.WriteAllText(Path.Combine(real, "1-past", JobReader.StateFileName), State());
        Directory.CreateDirectory(Path.Combine(root.Path, "factory"));
        Directory.CreateSymbolicLink(root.JobsPath, real);

        AssertAllNull(await Alpha(root));
    }

    /// <summary>#236 (RoomKit 0.9.0): job records are never read through a linked <c>&lt;root&gt;/factory</c>. The same
    /// job in a real factory folder is counted, so the null does not come from bad data.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LinkedFactoryFolder_NoJobIsCounted(bool linked)
    {
        using TempFactoryRoot root = Root();
        root.AddJob("1-past", State(minutes: 35, tokens: 6_000_000));
        if (linked)
        {
            root.LinkFactoryFolder();
        }

        JsonElement alpha = await Alpha(root);

        if (linked)
        {
            AssertAllNull(alpha);
            return;
        }

        JsonElement estimate = Estimate(alpha, "open", 0);
        Assert.Equal(1, estimate.GetProperty("jobs").GetInt32());
        AssertSpread(estimate.GetProperty("runtime"), 2100, 2100, 2100);
    }

    [Fact]
    public void ServerFactory_NeverReadsARealRecordsClone()
    {
        using TempFactoryRoot root = new();
        using ServerFactory server = new(root.Path);

        string? folder = server.Services.GetRequiredService<IConfiguration>()[EstimateReader.RecordsConfigKey];

        Assert.Equal(root.Path + "-factory-records", folder);
        Assert.False(Directory.Exists(folder));
    }

    private static TempFactoryRoot Root()
    {
        TempFactoryRoot root = new();
        string alpha = root.AddProject("Alpha", Backlog);
        TempFactoryRoot.AddStory(alpha, "001-open.md", "# 1. Open item\n\nCategory: bug\n\n## What\nText.\n");
        TempFactoryRoot.AddStory(alpha, "002-proposal.md", "# 2. Proposal\n\n## What\nText.\n");
        return root;
    }

    /// <summary>The <c>state.json</c> of a past job of Alpha's item 1 that ran for <paramref name="minutes"/>; by
    /// default one that counts.</summary>
    private static string State(
        int minutes = 10, long? tokens = 1_000_000, string stage = "done", string? decision = "APPROVE",
        string path = "full", string? ended = "")
    {
        DateTime start = new(2026, 3, 1, 9, 0, 0, DateTimeKind.Utc);
        JsonObject state = new()
        {
            ["project"] = "Alpha",
            ["stage"] = stage,
            ["decision"] = decision,
            ["path"] = path,
            ["stories"] = new JsonArray("Alpha/backlog/001-open.md"),
            ["started"] = Stamp(start),
            ["ended"] = ended == "" ? Stamp(start.AddMinutes(minutes)) : ended,
        };
        if (tokens is not null)
        {
            state["tokens"] = new JsonObject { ["builder"] = new JsonObject { ["input"] = tokens } };
        }

        return state.ToJsonString();
    }

    private static string Stamp(DateTime time)
    {
        return time.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>Alpha's entry from a server on <paramref name="root"/>; the answer must be 200.</summary>
    private static async Task<JsonElement> Alpha(TempFactoryRoot root)
    {
        using ServerFactory server = new(root.Path);
        using HttpClient client = server.CreateTokenClient();
        using HttpResponseMessage response = await client.GetAsync("/api/backlogs");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await GithubFixture.Entry(client, "Alpha");
    }

    private static JsonElement Estimate(JsonElement project, string group, int index)
    {
        return project.GetProperty(group)[index].GetProperty("estimate");
    }

    private static void AssertSpread(JsonElement spread, long p25, long median, long p75)
    {
        Assert.Equal(p25, spread.GetProperty("p25").GetInt64());
        Assert.Equal(median, spread.GetProperty("median").GetInt64());
        Assert.Equal(p75, spread.GetProperty("p75").GetInt64());
    }

    private static void AssertNull(JsonElement project, params (string Group, int Index)[] entries)
    {
        foreach ((string group, int index) in entries)
        {
            Assert.Equal(JsonValueKind.Null, Estimate(project, group, index).ValueKind);
        }
    }

    private static void AssertAllNull(JsonElement project)
    {
        AssertNull(project, ("open", 0), ("open", 1), ("approval", 0), ("approval", 1), ("user", 0), ("done", 0));
    }
}
