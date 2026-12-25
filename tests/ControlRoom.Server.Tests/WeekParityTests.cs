using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;

namespace ControlRoom.Server.Tests;

/// <summary>AC-1, AC-3, AC-4, AC-6 (#202 AC-5): RoomKit's <see cref="WeekPlanReader"/> against what the factory's
/// job.py printed for the same files (<c>WeekCases/README.md</c>). Each case's <c>root/</c> is copied to its own temp
/// root outside any git repo, its <c>develop/</c> to a second one, and the result must equal the expected JSON
/// exactly. A case with <c>github/</c> goes through <see cref="WeekPlanReader.Answer(string, DateOnly,
/// GithubBacklogs, CancellationToken)"/> over the snapshot of a host whose fake job.py prints those files.</summary>
public sealed class WeekParityTests
{
    /// <summary>The cases the spec asks for at least.</summary>
    public static readonly string[] Required =
    [
        "tasks", "jobs", "refs-missing", "releases-no-repo", "list", "invalid-unknown-key", "invalid-format-float",
        "invalid-monday", "invalid-name-mismatch", "invalid-done-with-ref", "invalid-ref-long", "github",
    ];

    /// <summary>The day the cases are read on: Thursday of week 202649.</summary>
    internal static readonly DateOnly Today = new(2026, 12, 3);

    /// <summary>The job files of the factory's own layout, as in the cases.</summary>
    internal static readonly WeekJobFiles FactoryJobs = new("factory/jobs", "state.json");

    /// <summary>The options the endpoint's <c>Results.Json</c> writes with.</summary>
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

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
        WeekPlanReader reader = new(root.Path, null, developRoot, FactoryJobs);

        // job.py's rows without the file name, which WeekEntry drops.
        JsonArray rows = [.. reader.ListWeeks(Today)!.Select(entry => (JsonNode?)new JsonObject
        {
            ["week"] = entry.Week,
            ["from"] = entry.From,
            ["to"] = entry.To,
        })];
        JsonArray expectedList = (JsonArray)JsonNode.Parse(File.ReadAllText(Path.Combine(folder, "expected-list.json")))!;
        foreach (JsonNode? row in expectedList)
        {
            Assert.True(((JsonObject)row!).Remove("file"));
        }

        AssertSame(expectedList, rows);

        string week = (string)spec["week"]!;
        string expectedFile = Path.Combine(folder, "expected.json");
        GithubBacklogs? github = await Github(folder, root.Path);
        if (github is null)
        {
            JsonObject? resolved = await reader.ResolveJson(week);
            if (spec["fails"]?.GetValue<bool>() == true)
            {
                Assert.Null(resolved);
                Assert.False(File.Exists(expectedFile));
                return;
            }

            Assert.NotNull(resolved);
            AssertSame(JsonNode.Parse(File.ReadAllText(expectedFile))!, resolved);
            return;
        }

        // A GitHub case resolves only over the snapshot: the answer is 200 with expected.json's typed plan.
        Assert.NotEqual(true, spec["fails"]?.GetValue<bool>());
        WeekAnswer answer = await reader.Answer(week, Today, github);
        Assert.Equal(200, answer.StatusCode);
        Assert.Null(answer.ErrorBody);
        WeekPlan expected = JsonSerializer.Deserialize<WeekPlan>(File.ReadAllText(expectedFile), JsonOptions)!;
        Assert.Equal(JsonSerializer.Serialize(expected, JsonOptions), JsonSerializer.Serialize(answer.Response!.Plan, JsonOptions));
    }

    /// <summary>The GitHub backlogs of a case (#193): <c>null</c> without a <c>github/</c> folder; else a host over
    /// the case's root whose fake job.py prints <c>github/&lt;P&gt;.json</c> for <c>backlog show --project=P</c>, once
    /// every one of those projects is read.</summary>
    private static async Task<GithubBacklogs?> Github(string folder, string root)
    {
        string shows = Path.Combine(folder, "github");
        if (!Directory.Exists(shows))
        {
            return null;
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

    private static void AssertSame(JsonNode expected, JsonNode actual)
    {
        JsonNode? reparsed = JsonNode.Parse(actual.ToJsonString());
        Assert.True(JsonNode.DeepEquals(expected, reparsed), expected.ToJsonString() + "\n" + reparsed!.ToJsonString());
    }
}
