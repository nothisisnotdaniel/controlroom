using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;

namespace ControlRoom.Server.Tests;

/// <summary>AC-1, AC-3, AC-4, AC-6: the C# week code against what the factory's job.py printed for the same files
/// (<c>WeekCases/README.md</c>). Each case's <c>root/</c> is copied to its own temp root outside any git repo, its
/// <c>develop/</c> to a second one, and the result must equal the expected JSON exactly.</summary>
public sealed class WeekParityTests
{
    /// <summary>The cases the spec asks for at least.</summary>
    public static readonly string[] Required =
    [
        "tasks", "jobs", "refs-missing", "releases-no-repo", "list", "invalid-unknown-key", "invalid-format-float",
        "invalid-monday", "invalid-name-mismatch", "invalid-done-with-ref", "invalid-ref-long", "github",
    ];

    public static string CasesFolder => Path.Combine(AppContext.BaseDirectory, "WeekCases");

    public static TheoryData<string> Cases()
    {
        return [.. Names()];
    }

    private static IEnumerable<string> Names()
    {
        return Directory.GetDirectories(CasesFolder).Select(folder => Path.GetFileName(folder))
            .Order(StringComparer.Ordinal);
    }

    [Fact]
    public void EveryRequiredCaseIsThere()
    {
        Assert.Subset(Names().ToHashSet(), Required.ToHashSet());
        Assert.True(File.Exists(Path.Combine(CasesFolder, "README.md")));
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task Case_MatchesJobPy(string name)
    {
        string folder = Path.Combine(CasesFolder, name);
        using TempFactoryRoot root = new();
        using TempFactoryRoot develop = new();
        RepoCopy.CopyFolder(Path.Combine(folder, "root"), root.Path);
        string developRoot = Path.Combine(develop.Path, "develop");
        if (Directory.Exists(Path.Combine(folder, "develop")))
        {
            RepoCopy.CopyFolder(Path.Combine(folder, "develop"), developRoot);
        }

        JsonObject spec = (JsonObject)JsonNode.Parse(File.ReadAllText(Path.Combine(folder, "case.json")))!;
        string plans = WeekPlans.PlansDir(root.Path, null);

        JsonArray rows = WeekPlans.ListPlans(plans, new DateOnly(2026, 12, 3))!;
        foreach (JsonNode? row in rows)
        {
            Assert.True(((JsonObject)row!).Remove("current"));
        }

        AssertSame(Path.Combine(folder, "expected-list.json"), rows);

        string week = (string)spec["week"]!;
        string? path = WeekPlans.WeekPlan(plans, week);
        JsonObject? plan = path is null ? null : WeekPlans.LoadPlan(path);
        if (spec["fails"]?.GetValue<bool>() == true)
        {
            Assert.Null(plan);
            Assert.False(File.Exists(Path.Combine(folder, "expected.json")));
            return;
        }

        Assert.NotNull(path);
        Assert.NotNull(plan);
        JsonObject resolved = await new WeekResolver(root.Path, developRoot, await Github(folder, root.Path))
            .ResolvePlan(plan, path);
        AssertSame(Path.Combine(folder, "expected.json"), resolved);
    }

    /// <summary>The release lines of a case run git in the temp root, which is in no repo: all <c>missing</c>.
    /// </summary>
    [Fact]
    public void TempRootsAreOutsideAnyGitRepo()
    {
        using TempFactoryRoot root = new();
        DirectoryInfo? current = new(root.Path);
        while (current is not null)
        {
            Assert.False(Path.Exists(Path.Combine(current.FullName, ".git")), current.FullName);
            current = current.Parent;
        }
    }

    /// <summary>The GitHub backlogs of a case (#193): none without a <c>github/</c> folder; else a host over the
    /// case's root whose fake job.py prints <c>github/&lt;P&gt;.json</c> for <c>backlog show --project=P</c>, once
    /// every one of those projects is read.</summary>
    private static async Task<GithubBacklogs> Github(string folder, string root)
    {
        string shows = Path.Combine(folder, "github");
        if (!Directory.Exists(shows))
        {
            return GithubBacklogs.None;
        }

        Dictionary<string, string> outputs = Directory.GetFiles(shows, "*.json")
            .ToDictionary(file => Path.GetFileNameWithoutExtension(file), File.ReadAllText, StringComparer.Ordinal);
        using ServerFactory factory = new(root);
        factory.JobPy.Respond = arguments =>
        {
            // RoomKit 0.8.0 passes the project as one --project=<name> argument.
            string? project = arguments.FirstOrDefault(argument => argument.StartsWith("--project=", StringComparison.Ordinal));
            return FakeJobPy.IsShow(arguments) && project is not null
                && outputs.TryGetValue(project["--project=".Length..], out string? output)
                ? new JobPyResult(0, output, "", false)
                : new JobPyResult(1, "", "", false);
        };
        using HttpClient client = factory.CreateTokenClient();
        GithubBacklogReader reader = factory.Services.GetRequiredService<GithubBacklogReader>();
        await GithubFixture.WaitUntil(() => outputs.Keys.All(project => reader.State(project).IsReady));
        return reader.Snapshot();
    }

    private static void AssertSame(string expectedFile, JsonNode actual)
    {
        JsonNode? expected = JsonNode.Parse(File.ReadAllText(expectedFile));
        JsonNode? reparsed = JsonNode.Parse(actual.ToJsonString());
        Assert.True(JsonNode.DeepEquals(expected, reparsed), expectedFile + "\n" + reparsed!.ToJsonString());
    }
}
