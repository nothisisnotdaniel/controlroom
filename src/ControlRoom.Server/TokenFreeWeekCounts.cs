namespace ControlRoom.Server;

/// <summary>The body of a <c>/week-counts.json</c> answer with counts: the current plan's two dates
/// (<c>YYYY-MM-DD</c>), the tasks per status, their sum, and the waiting tasks whose owner is <c>you</c>. Nothing
/// else of the plan may ever be added here (decision record 003).</summary>
internal sealed record PlanCounts(
    string From,
    string To,
    int Total,
    int Done,
    int Running,
    int Open,
    int Blocked,
    int Waiting,
    int Missing,
    int WaitingForYou);

/// <summary>One result of reading the plan: its counts, no plan for today (<c>Counts</c> <c>null</c>), or a
/// failure.</summary>
internal sealed record PlanCountsResult(PlanCounts? Counts, bool Failed);

/// <summary><c>GET|HEAD /week-counts.json</c> (#246): how many tasks of this week's plan have each status, readable
/// without the access token. It is the one deliberate exception to the token rule (decision record 003), so it lies
/// outside <c>/api/</c> and its answer is built only from two dates and numbers. The plan is read exactly as
/// <see cref="WeekEndpoint"/> reads it. No plan for today gives <c>200</c> with RoomKit's fixed no-plan body, any
/// failure <c>502</c> with its fixed failed body, without the reason <c>/api/week</c> may add. The query is never
/// read. Results are kept for a short time by <see cref="PlanCountsCache"/>. Read-only and <c>no-store</c>.</summary>
internal static class TokenFreeWeekCounts
{
    public const string Route = "/week-counts.json";

    private static readonly PlanCountsResult Failure = new(null, true);

    private static readonly Action<ILogger, string, Exception?> LogUnexpected = LoggerMessage.Define<string>(
        LogLevel.Error,
        new EventId(1, "WeekCountsReadFailed"),
        "Reading the week counts failed unexpectedly: {ExceptionType}");

    public static void Map(WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        PlanCountsCache cache = new(app.Services.GetRequiredService<TimeProvider>());
        ILogger logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(TokenFreeWeekCounts));
        app.MapMethods(Route, [HttpMethods.Get, HttpMethods.Head], async (
            FactoryRoot root, IConfiguration config, TimeProvider time, GithubBacklogReader github,
            HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            PlanCountsResult result = await cache.Get(() => Guarded(() => Read(root, config, time, github), logger));
            if (result.Failed)
            {
                return Results.Content(
                    WeekPlanReader.FailedBody, "application/json", statusCode: StatusCodes.Status502BadGateway);
            }

            return result.Counts is null
                ? Results.Content(WeekPlanReader.NoPlanBody, "application/json")
                : Results.Json(result.Counts);
        });
    }

    /// <summary>The result of <paramref name="read"/>, or a failure when it throws. Only the exception's type name is
    /// logged: its text can hold a path, and left to the framework it would be logged.</summary>
    internal static async Task<PlanCountsResult> Guarded(Func<Task<PlanCountsResult>> read, ILogger logger)
    {
        try
        {
            return await read();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            LogUnexpected(logger, exception.GetType().Name, null);
            return Failure;
        }
    }

    /// <summary>Reads the current plan. The result is shared between callers, so no request's cancellation reaches
    /// the read.</summary>
    private static async Task<PlanCountsResult> Read(
        FactoryRoot root, IConfiguration config, TimeProvider time, GithubBacklogReader github)
    {
        WeekAnswer answer = await WeekEndpoint.Reader(root, config)
            .Answer(null, WeekEndpoint.Today(time), github.Snapshot());
        if (answer.Response is null)
        {
            return Failure;
        }

        return new PlanCountsResult(answer.Response.Plan is WeekPlan plan ? Count(plan) : null, false);
    }

    private static PlanCounts Count(WeekPlan plan)
    {
        int done = CountStatus(plan, "done");
        int running = CountStatus(plan, "running");
        int open = CountStatus(plan, "open");
        int blocked = CountStatus(plan, "blocked");
        int waiting = CountStatus(plan, "waiting");
        int missing = CountStatus(plan, "missing");
        return new PlanCounts(
            plan.Week.From,
            plan.Week.To,
            done + running + open + blocked + waiting + missing,
            done,
            running,
            open,
            blocked,
            waiting,
            missing,
            plan.Tasks.Count(task => task.Status == "waiting" && task.Owner == "you"));
    }

    private static int CountStatus(WeekPlan plan, string status)
    {
        return plan.Tasks.Count(task => task.Status == status);
    }
}

/// <summary>Keeps the last <see cref="PlanCountsResult"/> of one app: counts and "no plan" while they are less than
/// <see cref="KeepCounts"/> old, a failure while it is less than <see cref="KeepFailure"/> old. A result from another
/// local date, or one that is newer than the clock, is never reused. One read runs at a time; callers that arrive
/// meanwhile wait and use its result.</summary>
internal sealed class PlanCountsCache
{
    public static readonly TimeSpan KeepCounts = TimeSpan.FromMinutes(5);

    public static readonly TimeSpan KeepFailure = TimeSpan.FromMinutes(1);

    private readonly TimeProvider time;

    private readonly SemaphoreSlim gate = new(1, 1);

    private Kept? kept;

    public PlanCountsCache(TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        this.time = time;
    }

    /// <summary>The kept result, or a new one from <paramref name="read"/>.</summary>
    public async Task<PlanCountsResult> Get(Func<Task<PlanCountsResult>> read)
    {
        ArgumentNullException.ThrowIfNull(read);
        await gate.WaitAsync();
        try
        {
            if (kept is not null && IsFresh(kept))
            {
                return kept.Result;
            }

            // The date from before the read (what it was asked for), the age from its end (so waiting callers get it).
            DateOnly day = WeekEndpoint.Today(time);
            PlanCountsResult result = await read();
            kept = new Kept(result, day, time.GetUtcNow());
            return result;
        }
        finally
        {
            gate.Release();
        }
    }

    private bool IsFresh(Kept last)
    {
        TimeSpan age = time.GetUtcNow() - last.At;
        return last.Day == WeekEndpoint.Today(time)
            && age >= TimeSpan.Zero
            && age < (last.Result.Failed ? KeepFailure : KeepCounts);
    }

    private sealed record Kept(PlanCountsResult Result, DateOnly Day, DateTimeOffset At);
}
