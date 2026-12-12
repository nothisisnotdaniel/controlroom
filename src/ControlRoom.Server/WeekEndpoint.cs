using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace ControlRoom.Server;

/// <summary>One week that has a plan, a row of job.py's plan list (its <c>file</c> is dropped).</summary>
internal sealed record WeekEntry(string Week, string From, string To, bool Current);

/// <summary>A plan's dates.</summary>
internal sealed record WeekDates(string From, string To);

/// <summary>A goal: <c>Status</c> is <c>open</c>, <c>reached</c> or <c>dropped</c>.</summary>
internal sealed record WeekGoal(string Title, string Status, string Note);

/// <summary>The backlog item a task's ref names: its title and mark.</summary>
internal sealed record WeekItem(string Title, string Mark);

/// <summary>A task with its live status; <c>Owner</c> is <c>you</c>, <c>collaborator</c> or <c>factory</c>; refs
/// are <c>&lt;Project&gt;#&lt;n&gt;</c>.</summary>
internal sealed record WeekTask(
    string Text,
    string Owner,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Ref,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? After,
    string Status,
    IReadOnlyList<string> WaitsFor,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] WeekItem? Item);

/// <summary>A release line with its tag state.</summary>
internal sealed record WeekRelease(
    string Project,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Version,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? After,
    string? LastTag,
    int? MergesSince,
    string Status);

/// <summary>The resolved plan, with only the documented fields.</summary>
internal sealed record WeekPlan(
    WeekDates Week,
    string File,
    IReadOnlyList<WeekGoal> Goals,
    IReadOnlyList<WeekTask> Tasks,
    IReadOnlyList<WeekRelease> Releases);

/// <summary>The <c>GET /api/week</c> response.</summary>
internal sealed record WeekResponse(IReadOnlyList<WeekEntry> Weeks, string? Week, WeekPlan? Plan);

/// <summary><c>GET|HEAD /api/week</c>: the weekly plans in the plans folder and one resolved plan, worked out in
/// process by <see cref="WeekPlans"/> and <see cref="WeekResolver"/> with job.py's rules (nothing but read-only git
/// runs; a GitHub backlog comes from one <see cref="GithubBacklogReader.Snapshot"/>, never from Python). Without a
/// query it shows the current week (or <c>"week":null,"plan":null</c>); <c>?week=YYYYWW</c> must be well-formed
/// (else <c>400 invalid</c> before anything is read) and listed (else <c>404 no_plan</c>). A missing plans folder, a
/// doubled week, a plan that breaks the rules, an unreadable backlog or any other failure gives the fixed
/// <c>502 {"error":"week_failed"}</c>. When the only failure is a GitHub backlog that is not read yet or whose read
/// failed, the body adds <c>"reason":"loading"</c> or <c>"reason":"github_failed"</c> (failed wins when both apply;
/// #627); no path, exception or git output is sent or logged. Read-only,
/// <c>no-store</c>. The answer is re-built from typed records, never passed through.</summary>
internal static partial class WeekEndpoint
{
    public const string Route = "/api/week";

    public const string WeekParameter = "week";

    public const string InvalidBody = "{\"error\":\"invalid\"}";

    public const string NoPlanBody = "{\"error\":\"no_plan\"}";

    public const string FailedBody = "{\"error\":\"week_failed\"}";

    public const string LoadingBody = "{\"error\":\"week_failed\",\"reason\":\"loading\"}";

    public const string GithubFailedBody = "{\"error\":\"week_failed\",\"reason\":\"github_failed\"}";

    public static readonly IReadOnlySet<string> GoalStatuses = new HashSet<string>(StringComparer.Ordinal)
    {
        "open", "reached", "dropped",
    };

    public static readonly IReadOnlySet<string> Owners = new HashSet<string>(StringComparer.Ordinal)
    {
        "you", "collaborator", "factory",
    };

    public static readonly IReadOnlySet<string> TaskStatuses = new HashSet<string>(StringComparer.Ordinal)
    {
        "done", "running", "waiting", "blocked", "open", "missing",
    };

    public static readonly IReadOnlySet<string> ReleaseStatuses = new HashSet<string>(StringComparer.Ordinal)
    {
        "released", "blocked", "up-to-date", "due", "missing",
    };

    public static void Map(WebApplication app)
    {
        app.MapMethods(Route, [HttpMethods.Get, HttpMethods.Head], async (
            FactoryRoot root, IConfiguration config, TimeProvider time, GithubBacklogReader github,
            HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            if (!TryReadQuery(context.Request.Query, out string? asked))
            {
                return Content(InvalidBody, StatusCodes.Status400BadRequest);
            }

            try
            {
                return await Answer(root.Path, config, time, github, asked);
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                return Content(FailedBody, StatusCodes.Status502BadGateway);
            }
        });
    }

    /// <summary>The answer for a well-formed query: the list, then the asked or current week's resolved plan.
    /// </summary>
    private static async Task<IResult> Answer(
        string root, IConfiguration config, TimeProvider time, GithubBacklogReader github, string? asked)
    {
        string folder = WeekPlans.PlansDir(root, config[WeekPlans.ConfigKey]);
        DateOnly today = DateOnly.FromDateTime(time.GetLocalNow().DateTime);
        IReadOnlyList<WeekEntry>? weeks = ReadList(WeekPlans.ListPlans(folder, today)?.ToJsonString());
        if (weeks is null)
        {
            return Content(FailedBody, StatusCodes.Status502BadGateway);
        }

        string? week = asked is null
            ? weeks.FirstOrDefault(entry => entry.Current)?.Week
            : weeks.FirstOrDefault(entry => string.Equals(entry.Week, asked, StringComparison.Ordinal))?.Week;
        if (week is null)
        {
            return asked is null
                ? Results.Json(new WeekResponse(weeks, null, null))
                : Content(NoPlanBody, StatusCodes.Status404NotFound);
        }

        string? path = WeekPlans.WeekPlan(folder, week);
        JsonObject? loaded = path is null ? null : WeekPlans.LoadPlan(path);
        if (path is null || loaded is null)
        {
            return Content(FailedBody, StatusCodes.Status502BadGateway);
        }

        // One snapshot of RoomKit's GitHub backlog memory per request; it never runs job.py.
        WeekResolver resolver = new(root, config[FactoryBacklog.ConfigKey], github.Snapshot());
        WeekPlan? plan = ReadPlan((await resolver.ResolvePlan(loaded, path)).ToJsonString());
        if (plan is null)
        {
            return Content(FailedBody, StatusCodes.Status502BadGateway);
        }

        // The plan resolved, so a GitHub backlog that is not ready was the only failure: its fixed reason.
        return resolver.GithubNotReady switch
        {
            null => Results.Json(new WeekResponse(weeks, week, plan)),
            WeekResolver.FailedReason => Content(GithubFailedBody, StatusCodes.Status502BadGateway),
            _ => Content(LoadingBody, StatusCodes.Status502BadGateway),
        };
    }

    /// <summary>Whether the value is <c>YYYYWW</c> with a week 01–53.</summary>
    public static bool IsWeek(string? value)
    {
        return value is not null && WeekPattern().IsMatch(value);
    }

    /// <summary>No query (week <c>null</c>), or exactly one <c>week</c> parameter with one well-formed value; anything
    /// else is invalid.</summary>
    public static bool TryReadQuery(IQueryCollection query, out string? week)
    {
        week = null;
        if (query.Count == 0)
        {
            return true;
        }

        if (query.Count != 1)
        {
            return false;
        }

        KeyValuePair<string, Microsoft.Extensions.Primitives.StringValues> only = query.First();
        if (!string.Equals(only.Key, WeekParameter, StringComparison.Ordinal) || only.Value.Count != 1
            || !IsWeek(only.Value[0]))
        {
            return false;
        }

        week = only.Value[0];
        return true;
    }

    /// <summary>The list output as entries, or <c>null</c> when it is not a list of well-formed entries.</summary>
    public static IReadOnlyList<WeekEntry>? ReadList(string? output)
    {
        JsonElement? parsed = Parse(output);
        if (parsed is not JsonElement list || list.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        List<WeekEntry> entries = [];
        foreach (JsonElement row in list.EnumerateArray())
        {
            if (row.ValueKind != JsonValueKind.Object
                || Text(row, "week") is not string week || !IsWeek(week)
                || Date(row, "from") is not string from || Date(row, "to") is not string to
                || !row.TryGetProperty("current", out JsonElement current)
                || current.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            {
                return null;
            }

            entries.Add(new WeekEntry(week, from, to, current.GetBoolean()));
        }

        return entries;
    }

    /// <summary>The plan output as a typed plan with only the documented fields, or <c>null</c> when a field is
    /// missing, has the wrong type, or an owner, status or ref is outside job.py's documented sets.</summary>
    public static WeekPlan? ReadPlan(string? output)
    {
        JsonElement? parsed = Parse(output);
        if (parsed is not JsonElement plan || plan.ValueKind != JsonValueKind.Object
            || !plan.TryGetProperty("week", out JsonElement dates) || dates.ValueKind != JsonValueKind.Object
            || Date(dates, "from") is not string from || Date(dates, "to") is not string to
            || Text(plan, "file") is not string file
            || ArrayOf(plan, "goals") is not JsonElement goalList
            || ArrayOf(plan, "tasks") is not JsonElement taskList
            || ArrayOf(plan, "releases") is not JsonElement releaseList)
        {
            return null;
        }

        List<WeekGoal> goals = [];
        foreach (JsonElement goal in goalList.EnumerateArray())
        {
            if (goal.ValueKind != JsonValueKind.Object || Text(goal, "title") is not string title
                || Text(goal, "status") is not string status || !GoalStatuses.Contains(status)
                || Text(goal, "note") is not string note)
            {
                return null;
            }

            goals.Add(new WeekGoal(title, status, note));
        }

        List<WeekTask> tasks = [];
        foreach (JsonElement task in taskList.EnumerateArray())
        {
            WeekTask? read = ReadTask(task);
            if (read is null)
            {
                return null;
            }

            tasks.Add(read);
        }

        List<WeekRelease> releases = [];
        foreach (JsonElement release in releaseList.EnumerateArray())
        {
            WeekRelease? read = ReadRelease(release);
            if (read is null)
            {
                return null;
            }

            releases.Add(read);
        }

        return new WeekPlan(new WeekDates(from, to), file, goals, tasks, releases);
    }

    private static WeekTask? ReadTask(JsonElement task)
    {
        if (task.ValueKind != JsonValueKind.Object || Text(task, "text") is not string text
            || Text(task, "owner") is not string owner || !Owners.Contains(owner)
            || Text(task, "status") is not string status || !TaskStatuses.Contains(status)
            || !OptionalRef(task, "ref", out string? reference) || !OptionalRef(task, "after", out string? after)
            || ArrayOf(task, "waitsFor") is not JsonElement waitList)
        {
            return null;
        }

        List<string> waitsFor = [];
        foreach (JsonElement wait in waitList.EnumerateArray())
        {
            if (wait.ValueKind != JsonValueKind.String || wait.GetString() is not string waitRef || !IsRef(waitRef))
            {
                return null;
            }

            waitsFor.Add(waitRef);
        }

        WeekItem? item = null;
        if (task.TryGetProperty("item", out JsonElement itemElement) && itemElement.ValueKind != JsonValueKind.Null)
        {
            if (itemElement.ValueKind != JsonValueKind.Object || Text(itemElement, "title") is not string itemTitle
                || Text(itemElement, "mark") is not string mark)
            {
                return null;
            }

            item = new WeekItem(itemTitle, mark);
        }

        return new WeekTask(text, owner, reference, after, status, waitsFor, item);
    }

    private static WeekRelease? ReadRelease(JsonElement release)
    {
        if (release.ValueKind != JsonValueKind.Object || Text(release, "project") is not string project
            || !ProjectPattern().IsMatch(project)
            || Text(release, "status") is not string status || !ReleaseStatuses.Contains(status)
            || !OptionalRef(release, "after", out string? after)
            || !release.TryGetProperty("lastTag", out JsonElement lastTagElement)
            || lastTagElement.ValueKind is not (JsonValueKind.String or JsonValueKind.Null)
            || !release.TryGetProperty("mergesSince", out JsonElement mergesElement))
        {
            return null;
        }

        string? version = null;
        if (release.TryGetProperty("version", out JsonElement versionElement))
        {
            if (versionElement.ValueKind != JsonValueKind.String
                || versionElement.GetString() is not string versionText || !VersionPattern().IsMatch(versionText))
            {
                return null;
            }

            version = versionText;
        }

        int? merges = null;
        if (mergesElement.ValueKind != JsonValueKind.Null)
        {
            if (mergesElement.ValueKind != JsonValueKind.Number || !mergesElement.TryGetInt32(out int count)
                || count < 0)
            {
                return null;
            }

            merges = count;
        }

        string? lastTag = lastTagElement.ValueKind == JsonValueKind.String ? lastTagElement.GetString() : null;
        return new WeekRelease(project, version, after, lastTag, merges, status);
    }

    /// <summary>Whether the value is a <c>&lt;Project&gt;#&lt;n&gt;</c> ref (job.py's <c>PLAN_REF</c>).</summary>
    public static bool IsRef(string? value)
    {
        return value is not null && RefPattern().IsMatch(value);
    }

    private static JsonElement? Parse(string? output)
    {
        if (output is null)
        {
            return null;
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(output);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? Text(JsonElement value, string name)
    {
        return value.TryGetProperty(name, out JsonElement field) && field.ValueKind == JsonValueKind.String
            ? field.GetString()
            : null;
    }

    private static string? Date(JsonElement value, string name)
    {
        string? text = Text(value, name);
        return text is not null && DatePattern().IsMatch(text) ? text : null;
    }

    private static JsonElement? ArrayOf(JsonElement value, string name)
    {
        return value.TryGetProperty(name, out JsonElement field) && field.ValueKind == JsonValueKind.Array
            ? field
            : null;
    }

    /// <summary>False when the field is there but is not a ref; a missing field is <c>null</c>.</summary>
    private static bool OptionalRef(JsonElement value, string name, out string? reference)
    {
        reference = null;
        if (!value.TryGetProperty(name, out JsonElement field))
        {
            return true;
        }

        if (field.ValueKind != JsonValueKind.String || !IsRef(field.GetString()))
        {
            return false;
        }

        reference = field.GetString();
        return true;
    }

    private static IResult Content(string body, int status)
    {
        return Results.Content(body, "application/json", statusCode: status);
    }

    [GeneratedRegex(@"\A[0-9]{4}(0[1-9]|[1-4][0-9]|5[0-3])\z", RegexOptions.CultureInvariant)]
    private static partial Regex WeekPattern();

    [GeneratedRegex(@"\A[0-9]{4}-[0-9]{2}-[0-9]{2}\z", RegexOptions.CultureInvariant)]
    private static partial Regex DatePattern();

    [GeneratedRegex(@"\A[A-Za-z0-9_][A-Za-z0-9_.-]*#[0-9]{1,6}\z", RegexOptions.CultureInvariant)]
    private static partial Regex RefPattern();

    [GeneratedRegex(@"\A[A-Za-z0-9_][A-Za-z0-9_.-]*\z", RegexOptions.CultureInvariant)]
    private static partial Regex ProjectPattern();

    [GeneratedRegex(@"\A[0-9]+\.[0-9]+\.[0-9]+\z", RegexOptions.CultureInvariant)]
    private static partial Regex VersionPattern();
}
