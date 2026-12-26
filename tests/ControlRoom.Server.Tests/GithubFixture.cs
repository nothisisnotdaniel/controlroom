using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;

namespace ControlRoom.Server.Tests;

/// <summary>One GitHub backlog item as <c>job.py backlog show --stories</c> prints it; <see cref="Story"/> is its
/// issue text, or <c>null</c> when it has none; <see cref="Severity"/> a security item's level.</summary>
internal sealed record GithubItem(
    int Number, string Mark, string Title, string After = "", string? Category = "feature", string Job = "",
    string? Story = null, string? Severity = null);

/// <summary>A temp factory root whose project <see cref="Project"/> has a <c>"backlog": "github"</c> row in
/// <c>factory/projects.json</c> and a stale, differing <c>backlog.md</c>, plus a file project <see cref="FileProject"/>;
/// and its own <see cref="ServerFactory"/> whose fake job.py prints <see cref="Items"/> and <see cref="Stop"/> for
/// <c>backlog show</c>. Every test builds its own.</summary>
internal sealed class GithubFixture : IDisposable
{
    public const string Project = "Gh";

    public const string FileProject = "Plain";

    /// <summary>job.py's <c>CACHE_AGE</c> (seconds a snapshot is used), which RoomKit's watcher interval follows; the
    /// watcher's own constant is internal.</summary>
    public static readonly TimeSpan CacheAge = TimeSpan.FromSeconds(30);

    /// <summary>The project's <c>backlog.md</c>, which a GitHub row must never show.</summary>
    public const string StaleBacklog =
        "# Backlog\n\n- [ ] [#90](backlog/090-stale-file-item.md) Stale file item\n"
        + "- [h] [#91](backlog/091-stale-task.md) Stale task\n";

    public const string FileBacklog =
        "# Backlog\n\n- [ ] [#1](backlog/001-plain-item.md) Plain item\n- [h] [#2](backlog/002-plain-task.md) Plain task\n";

    public GithubFixture()
        : this(null)
    {
    }

    /// <summary>A fixture; <paramref name="before"/> runs on the root before the server is built.</summary>
    public GithubFixture(Action<TempFactoryRoot>? before)
    {
        Root = new TempFactoryRoot();
        ProjectPath = Root.AddProject(Project, StaleBacklog);
        Root.AddProject(FileProject, FileBacklog);
        Directory.CreateDirectory(Path.Combine(Root.Path, "factory"));
        File.WriteAllText(Path.Combine(Root.Path, "factory", "projects.json"),
            "{\"" + Project + "\":{\"merge\":\"pr\",\"backlog\":\"github\",\"backlogRepo\":\"o/backlog\","
            + "\"backlogProject\":2},\"" + FileProject + "\":{\"merge\":\"local\"}}\n");
        before?.Invoke(Root);
        Server = new ServerFactory(Root.Path);
        Server.JobPy.Respond = Answer;
    }

    public TempFactoryRoot Root { get; }

    public string ProjectPath { get; }

    public ServerFactory Server { get; }

    public FakeJobPy JobPy => Server.JobPy;

    /// <summary>What <c>backlog show</c> prints next.</summary>
    public List<GithubItem> Items { get; set; } =
    [
        new(1, " ", "First open"),
        new(2, " ", "Second open", After: "#1", Category: "bug"),
        new(3, "h", "Hand task"),
        new(4, "?", "Proposal"),
        new(5, "x", "Done thing", Category: "bug", Job: "5-done-thing"),
    ];

    /// <summary>The stop row of the next <c>backlog show</c>, or <c>null</c>.</summary>
    public int? Stop { get; set; } = 1;

    /// <summary>When set, the next <c>backlog show</c> runs answer this instead (a failure).</summary>
    public JobPyResult? ShowFails { get; set; }

    /// <summary>The answer for any other command (a write): exit 0 by default.</summary>
    public JobPyResult WriteAnswer { get; set; } = new(0, "moved\n", "", false);

    /// <summary>The argument list RoomKit's watcher runs for a read of <paramref name="project"/>.</summary>
    public static string[] ShowArguments(string project)
    {
        return ["backlog", "show", "--project=" + project, "--stories"];
    }

    /// <summary>The JSON <c>backlog show --project=Gh</c> prints for the current items; with
    /// <paramref name="stories"/> (<c>--stories</c>) each item has its <c>story</c> (a string or <c>null</c>).</summary>
    public string ShowJson(bool stories = true)
    {
        return ShowJsonFor(Project, Items, Stop, stories);
    }

    /// <summary>The JSON <c>backlog show --project=<paramref name="project"/></c> prints for <paramref name="rows"/>
    /// and the stop row <paramref name="stop"/> (for example the factory's own row, #211).</summary>
    public static string ShowJsonFor(string project, IEnumerable<GithubItem> rows, int? stop, bool stories = true)
    {
        JsonArray items = [];
        foreach (GithubItem item in rows)
        {
            JsonObject row = new()
            {
                ["number"] = item.Number,
                ["mark"] = item.Mark,
                ["title"] = item.Title,
                ["after"] = item.After,
                ["category"] = item.Category,
                ["severity"] = item.Severity,
                ["job"] = item.Job,
                ["issue"] = 100 + item.Number,
            };
            if (stories)
            {
                row["story"] = item.Story;
            }

            items.Add(row);
        }

        JsonObject show = new()
        {
            ["project"] = project,
            ["fetched"] = "2026-03-01T09:30:00Z",
            ["items"] = items,
            ["stop"] = stop,
        };
        return show.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n";
    }

    private JobPyResult Answer(IReadOnlyList<string> arguments)
    {
        if (FakeJobPy.IsShow(arguments))
        {
            return ShowFails ?? new JobPyResult(0, ShowJson(arguments.Contains("--stories")), "", false);
        }

        return WriteAnswer;
    }

    /// <summary>The app's GitHub backlog reader (memory only; never runs job.py).</summary>
    public GithubBacklogReader Reader => Server.Services.GetRequiredService<GithubBacklogReader>();

    /// <summary>Starts the host (the watcher's first read) and waits until the project is no longer loading.
    /// </summary>
    public async Task<HttpClient> Start()
    {
        HttpClient client = Server.CreateTokenClient();
        await WaitUntil(() => Reader.State(Project).State != GithubReadState.Loading);
        return client;
    }

    /// <summary>Waits for an observable state, polling it, bounded by <see cref="FakeJobPy.WaitLimit"/>.</summary>
    public static async Task WaitUntil(Func<bool> done)
    {
        DateTime limit = DateTime.UtcNow + FakeJobPy.WaitLimit;
        while (!done())
        {
            Assert.True(DateTime.UtcNow < limit, "the expected state did not appear within the wait limit");
            await Task.Delay(10);
        }
    }

    /// <summary>Waits for an observable state that takes a request, polling it, bounded by
    /// <see cref="FakeJobPy.WaitLimit"/>.</summary>
    public static async Task WaitUntilAsync(Func<Task<bool>> done)
    {
        DateTime limit = DateTime.UtcNow + FakeJobPy.WaitLimit;
        while (!await done())
        {
            Assert.True(DateTime.UtcNow < limit, "the expected state did not appear within the wait limit");
            await Task.Delay(10);
        }
    }

    /// <summary>The <c>/api/backlogs</c> entry of a project.</summary>
    public static async Task<JsonElement> Entry(HttpClient client, string name)
    {
        using JsonDocument document = JsonDocument.Parse(await client.GetStringAsync("/api/backlogs"));
        foreach (JsonElement project in document.RootElement.GetProperty("projects").EnumerateArray())
        {
            if (project.GetProperty("name").GetString() == name)
            {
                return project.Clone();
            }
        }

        throw new InvalidOperationException("no entry " + name);
    }

    public void Dispose()
    {
        JobPy.Release();
        Server.Dispose();
        Root.Dispose();
    }
}
