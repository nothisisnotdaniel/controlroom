using System.Net;
using System.Text.Json;

namespace ControlRoom.Server.Tests;

/// <summary><c>GET|HEAD /week-counts.json</c> (#246): the dates and task counts of this week's plan without the
/// token, the fixed answers when there are none, how long a result is kept, and that nothing else gets out.</summary>
public static class TokenFreeWeekCountsTests
{
    private const string Route = "/week-counts.json";

    private const string NoPlan = "{\"error\":\"no_plan\"}";

    private const string AllCounts =
        "{\"from\":\"2026-12-01\",\"to\":\"2026-12-07\",\"total\":9,\"done\":2,\"running\":1,\"open\":1,"
        + "\"blocked\":1,\"waiting\":3,\"missing\":1,\"waitingForYou\":2}";

    private const string EmptyCounts =
        "{\"from\":\"2026-12-01\",\"to\":\"2026-12-07\",\"total\":0,\"done\":0,\"running\":0,\"open\":0,"
        + "\"blocked\":0,\"waiting\":0,\"missing\":0,\"waitingForYou\":0}";

    private const string OneOpen =
        "{\"from\":\"2026-12-01\",\"to\":\"2026-12-07\",\"total\":1,\"done\":0,\"running\":0,\"open\":1,"
        + "\"blocked\":0,\"waiting\":0,\"missing\":0,\"waitingForYou\":0}";

    /// <summary>Words of the plan, the backlog and the names around them that no answer or log line may hold.</summary>
    private static readonly string[] Markers =
    [
        "Markerproject", "markertask", "markergoal", "markernote", "markeritem", "202649", "backlog.md", "plans",
    ];

    private static string PlanWith(string tasks, string from = "2026-12-01", string to = "2026-12-07")
    {
        return "{\"format\":1,\"week\":{\"from\":\"" + from + "\",\"to\":\"" + to + "\"},"
            + "\"goals\":[{\"title\":\"markergoal\",\"status\":\"open\",\"note\":\"markernote\"}],"
            + "\"tasks\":[" + tasks + "],\"releases\":[{\"project\":\"Markerproject\"}]}";
    }

    private static string TaskOf(string owner, string more)
    {
        return "{\"text\":\"markertask\",\"owner\":\"" + owner + "\"" + more + "}";
    }

    /// <summary>A root whose current plan has every status, waiting tasks of <c>you</c> and of another owner, and
    /// marker words in every text.</summary>
    private static TempFactoryRoot EveryStatus()
    {
        TempFactoryRoot root = new();
        root.AddProject(
            "Markerproject",
            "# Backlog\n"
            + "- [x] [#1](backlog/001-one.md) markeritem one\n"
            + "- [ ] [#2](backlog/002-two.md) markeritem two\n"
            + "- [ ] [#3](backlog/003-three.md) markeritem three\n"
            + "- [h] [#4](backlog/004-four.md) markeritem four\n"
            + "- [?] [#5](backlog/005-five.md) markeritem five\n");
        root.AddJob("200-two", "{\"project\":\"Markerproject\",\"stage\":\"build\","
            + "\"stories\":[\"Markerproject/backlog/002-two.md\"]}");
        string tasks = string.Join(
            ',',
            TaskOf("factory", ",\"ref\":\"Markerproject#1\""),
            TaskOf("you", ",\"done\":true"),
            TaskOf("factory", ",\"ref\":\"Markerproject#2\""),
            TaskOf("you", ",\"ref\":\"Markerproject#3\""),
            TaskOf("you", ",\"after\":\"Markerproject#3\""),
            TaskOf("you", ",\"ref\":\"Markerproject#4\""),
            TaskOf("you", ",\"ref\":\"Markerproject#5\""),
            TaskOf("collaborator", ",\"ref\":\"Markerproject#5\""),
            TaskOf("factory", ",\"ref\":\"Markerproject#99\""));
        WeekApiTests.AddPlan(root.Path, WeekApiTests.WeekTwo, PlanWith(tasks));
        return root;
    }

    /// <summary>A root without projects whose current plan has <paramref name="tasks"/>.</summary>
    private static TempFactoryRoot WithTasks(string tasks)
    {
        TempFactoryRoot root = new();
        SetTasks(root, tasks);
        return root;
    }

    private static void SetTasks(TempFactoryRoot root, string tasks)
    {
        WeekApiTests.AddPlan(root.Path, WeekApiTests.WeekTwo, PlanWith(tasks));
    }

    private static ServerFactory Server(TempFactoryRoot root)
    {
        return WeekApiTests.Server(root, WeekApiTests.InWeekTwo);
    }

    /// <summary>Asks without the token and checks the whole answer.</summary>
    private static async Task AssertAnswer(
        ServerFactory factory, HttpStatusCode status, string body, string path = Route)
    {
        using HttpClient client = factory.CreateClient();
        using HttpResponseMessage response = await client.GetAsync(path);
        Assert.Equal(body, await response.Content.ReadAsStringAsync());
        Assert.Equal(status, response.StatusCode);
    }

    private static Task AssertFailed(ServerFactory factory)
    {
        return AssertAnswer(factory, HttpStatusCode.BadGateway, WeekApiTests.Failed);
    }

    /// <summary>AC-12: no log line has a marker word, the GitHub project's name or the root path.</summary>
    private static void AssertLogIsClean(ServerFactory factory, string rootPath)
    {
        string log = string.Join('\n', factory.Logs.Lines);
        Assert.All(
            Markers.Append(rootPath),
            marker => Assert.DoesNotContain(marker, log, StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotMatch(@"\b" + GithubFixture.Project + @"\b", log);
    }

    /// <summary>AC-1, AC-2, AC-6, AC-8, AC-10: the counts, read without the token.</summary>
    public sealed class Counts
    {
        [Fact]
        public async Task EveryStatus_IsCountedInTheFixedOrder()
        {
            using TempFactoryRoot root = EveryStatus();
            using ServerFactory factory = Server(root);

            await AssertAnswer(factory, HttpStatusCode.OK, AllCounts);
        }

        [Fact]
        public async Task PlanWithoutTasks_GivesZeros()
        {
            using TempFactoryRoot root = WithTasks("");
            using ServerFactory factory = Server(root);

            await AssertAnswer(factory, HttpStatusCode.OK, EmptyCounts);
        }

        [Fact]
        public async Task Head_IsAlso200()
        {
            using TempFactoryRoot root = EveryStatus();
            using ServerFactory factory = Server(root);
            using HttpClient client = factory.CreateClient();
            using HttpRequestMessage request = new(HttpMethod.Head, Route);

            using HttpResponseMessage response = await client.SendAsync(request);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore);
        }

        [Fact]
        public async Task TheNumbersAndDates_AreThoseOfApiWeek()
        {
            using TempFactoryRoot root = EveryStatus();
            using ServerFactory factory = Server(root);
            using HttpClient open = factory.CreateClient();
            using HttpClient withToken = factory.CreateTokenClient();

            using JsonDocument counts = JsonDocument.Parse(await open.GetStringAsync(Route));
            using JsonDocument week = JsonDocument.Parse(await withToken.GetStringAsync(WeekApiTests.Route));

            JsonElement plan = week.RootElement.GetProperty("plan");
            (string Status, string Owner)[] tasks =
            [
                .. plan.GetProperty("tasks").EnumerateArray().Select(task =>
                    (task.GetProperty("status").GetString()!, task.GetProperty("owner").GetString()!)),
            ];
            JsonElement shown = counts.RootElement;
            foreach (string date in new[] { "from", "to" })
            {
                Assert.Equal(
                    plan.GetProperty("week").GetProperty(date).GetString(), shown.GetProperty(date).GetString());
            }

            Assert.Equal(tasks.Length, shown.GetProperty("total").GetInt32());
            foreach (string status in new[] { "done", "running", "open", "blocked", "waiting", "missing" })
            {
                int expected = tasks.Count(task => task.Status == status);
                Assert.True(expected > 0, "the plan has no task that is " + status);
                Assert.Equal(expected, shown.GetProperty(status).GetInt32());
            }

            Assert.Equal(
                tasks.Count(task => task.Status == "waiting" && task.Owner == "you"),
                shown.GetProperty("waitingForYou").GetInt32());
        }

        [Fact]
        public async Task ProjectWithoutABacklog_CountsAsMissing()
        {
            using TempFactoryRoot root = WithTasks(TaskOf("factory", ",\"ref\":\"Markerproject#1\""));
            root.AddProject("Markerproject", null);
            using ServerFactory factory = Server(root);

            await AssertAnswer(
                factory,
                HttpStatusCode.OK,
                EmptyCounts.Replace("\"total\":0", "\"total\":1", StringComparison.Ordinal)
                    .Replace("\"missing\":0", "\"missing\":1", StringComparison.Ordinal));
        }

        [Theory]
        [InlineData("?week=202648")]
        [InlineData("?x=1")]
        public async Task TheQuery_IsIgnoredAndCausesNoRead(string query)
        {
            using TempFactoryRoot root = WithTasks(TaskOf("you", ""));
            WeekApiTests.AddPlan(root.Path, WeekApiTests.WeekOne, PlanWith("", "2026-11-24", "2026-11-30"));
            using ServerFactory factory = Server(root);

            await AssertAnswer(factory, HttpStatusCode.OK, OneOpen, Route + query);
            SetTasks(root, "");
            await AssertAnswer(factory, HttpStatusCode.OK, OneOpen);
            await AssertAnswer(factory, HttpStatusCode.OK, OneOpen, Route + query);
        }
    }

    /// <summary>AC-3, AC-7: the two fixed answers without counts.</summary>
    public sealed class WithoutCounts
    {
        [Fact]
        public async Task NoPlanCoversToday_Is200NoPlan()
        {
            using TempFactoryRoot root = new();
            WeekApiTests.AddPlan(root.Path, WeekApiTests.WeekOne, PlanWith("", "2026-11-24", "2026-11-30"));
            using ServerFactory factory = Server(root);

            await AssertAnswer(factory, HttpStatusCode.OK, NoPlan);
        }

        [Fact]
        public async Task MissingPlansFolder_Is502()
        {
            using TempFactoryRoot root = new();
            using ServerFactory factory = Server(root);

            await AssertFailed(factory);
        }

        [Fact]
        public async Task BrokenPlan_Is502()
        {
            using TempFactoryRoot root = new();
            WeekApiTests.AddPlan(root.Path, WeekApiTests.WeekTwo, "{\"format\":1,\"tasks\":");
            using ServerFactory factory = Server(root);

            await AssertFailed(factory);
        }

        [Fact]
        public async Task UnreadableBacklog_Is502()
        {
            using TempFactoryRoot root = EveryStatus();
            BreakBacklog(root);
            using ServerFactory factory = Server(root);

            await AssertFailed(factory);
        }

        [Fact]
        public async Task GithubBacklogThatIsLoading_Is502WithoutTheReason()
        {
            using GithubFixture fixture = Github();
            fixture.JobPy.Hold();

            await AssertFailed(fixture.Server);
            AssertLogIsClean(fixture.Server, fixture.Root.Path);
        }

        [Fact]
        public async Task GithubBacklogThatFailed_Is502WithoutTheReason()
        {
            using GithubFixture fixture = Github();
            fixture.ShowFails = new JobPyResult(1, "", "markertask\n", false);
            using HttpClient client = await fixture.Start();

            await AssertFailed(fixture.Server);
            AssertLogIsClean(fixture.Server, fixture.Root.Path);
        }

        private static GithubFixture Github()
        {
            GithubFixture fixture = new(root => SetTasks(root, TaskOf("you", ",\"ref\":\"Gh#1\"")));
            fixture.Server.Time.Now = WeekApiTests.InWeekTwo;
            return fixture;
        }
    }

    /// <summary>A folder in place of the backlog file, which can't be read on any OS.</summary>
    private static void BreakBacklog(TempFactoryRoot root)
    {
        string file = Path.Combine(root.Path, "Markerproject", "backlog.md");
        File.Delete(file);
        Directory.CreateDirectory(file);
    }

    /// <summary>AC-4, AC-9 over HTTP: the plan changes after the first call, so the body shows whether a call read it
    /// again.</summary>
    public sealed class Keeping
    {
        private static readonly TimeSpan Tick = TimeSpan.FromTicks(1);

        [Fact]
        public async Task ManyCallsWithinFiveMinutes_ReadThePlanOnce()
        {
            using TempFactoryRoot root = WithTasks(TaskOf("you", ""));
            using ServerFactory factory = Server(root);
            await AssertAnswer(factory, HttpStatusCode.OK, OneOpen);
            SetTasks(root, "");

            for (int minute = 0; minute < 5; minute++)
            {
                factory.Time.Now = WeekApiTests.InWeekTwo.AddMinutes(minute);
                await AssertAnswer(factory, HttpStatusCode.OK, OneOpen);
            }

            factory.Time.Now = WeekApiTests.InWeekTwo.AddMinutes(5) - Tick;
            await AssertAnswer(factory, HttpStatusCode.OK, OneOpen);
            factory.Time.Now = WeekApiTests.InWeekTwo.AddMinutes(5);
            await AssertAnswer(factory, HttpStatusCode.OK, EmptyCounts);
        }

        [Fact]
        public async Task NoPlan_IsKeptFiveMinutes()
        {
            using TempFactoryRoot root = new();
            WeekApiTests.AddPlan(root.Path, WeekApiTests.WeekOne, PlanWith("", "2026-11-24", "2026-11-30"));
            using ServerFactory factory = Server(root);
            await AssertAnswer(factory, HttpStatusCode.OK, NoPlan);
            SetTasks(root, "");

            factory.Time.Now = WeekApiTests.InWeekTwo.AddMinutes(5) - Tick;
            await AssertAnswer(factory, HttpStatusCode.OK, NoPlan);
            factory.Time.Now = WeekApiTests.InWeekTwo.AddMinutes(5);
            await AssertAnswer(factory, HttpStatusCode.OK, EmptyCounts);
        }

        [Fact]
        public async Task AFailure_IsKeptOneMinute()
        {
            using TempFactoryRoot root = new();
            using ServerFactory factory = Server(root);
            await AssertFailed(factory);
            SetTasks(root, "");

            factory.Time.Now = WeekApiTests.InWeekTwo.AddMinutes(1) - Tick;
            await AssertFailed(factory);
            factory.Time.Now = WeekApiTests.InWeekTwo.AddMinutes(1);
            await AssertAnswer(factory, HttpStatusCode.OK, EmptyCounts);
        }

        [Fact]
        public async Task ANewLocalDay_StartsFresh()
        {
            using TempFactoryRoot root = WithTasks("");
            WeekApiTests.AddPlan(root.Path, WeekApiTests.WeekOne, PlanWith("", "2026-11-24", "2026-11-30"));
            // 23:58 on 2026-11-30 at UTC+14; three minutes later it is 2026-12-01 there, but not in UTC.
            using ServerFactory factory =
                WeekApiTests.Server(root, new DateTimeOffset(2026, 11, 30, 9, 58, 0, TimeSpan.Zero));
            factory.Time.Zone = TimeZoneInfo.CreateCustomTimeZone("plus14", TimeSpan.FromHours(14), "plus14", "plus14");
            await AssertAnswer(
                factory,
                HttpStatusCode.OK,
                EmptyCounts.Replace("2026-12-01", "2026-11-24", StringComparison.Ordinal)
                    .Replace("2026-12-07", "2026-11-30", StringComparison.Ordinal));

            factory.Time.Now += TimeSpan.FromMinutes(3);

            await AssertAnswer(factory, HttpStatusCode.OK, EmptyCounts);
        }

        [Fact]
        public async Task AResultNewerThanTheClock_IsNotUsed()
        {
            using TempFactoryRoot root = WithTasks(TaskOf("you", ""));
            using ServerFactory factory = Server(root);
            await AssertAnswer(factory, HttpStatusCode.OK, OneOpen);
            SetTasks(root, "");

            factory.Time.Now -= TimeSpan.FromMinutes(1);

            await AssertAnswer(factory, HttpStatusCode.OK, EmptyCounts);
        }
    }

    /// <summary>AC-4, AC-9 on <see cref="PlanCountsCache"/> with a delegate that counts the reads.</summary>
    public sealed class Cache
    {
        private static readonly PlanCountsResult Result = new(null, false);

        [Fact]
        public async Task ManyCalls_GiveOneRead()
        {
            PlanCountsCache cache = new(new FakeTime());
            int reads = 0;

            for (int call = 0; call < 50; call++)
            {
                Assert.Same(Result, await cache.Get(() =>
                {
                    reads++;
                    return Task.FromResult(Result);
                }));
            }

            Assert.Equal(1, reads);
        }

        [Fact]
        public async Task CallsDuringARead_UseItsResult()
        {
            PlanCountsCache cache = new(new FakeTime());
            TaskCompletionSource<PlanCountsResult> reading = new(TaskCreationOptions.RunContinuationsAsynchronously);
            int reads = 0;
            Task<PlanCountsResult>[] calls =
            [
                .. Enumerable.Range(0, 20).Select(_ => cache.Get(() =>
                {
                    Interlocked.Increment(ref reads);
                    return reading.Task;
                })),
            ];
            Assert.All(calls, call => Assert.False(call.IsCompleted));

            reading.SetResult(Result);
            PlanCountsResult[] results =
                await Task.WhenAll(calls).WaitAsync(FakeJobPy.WaitLimit);

            Assert.All(results, result => Assert.Same(Result, result));
            Assert.Equal(1, reads);
        }

        [Fact]
        public async Task AReadThatThrows_LetsTheNextCallRead()
        {
            PlanCountsCache cache = new(new FakeTime());
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => cache.Get(() => throw new InvalidOperationException()));

            Task<PlanCountsResult> next = cache.Get(() => Task.FromResult(Result));

            Assert.Same(Result, await next.WaitAsync(FakeJobPy.WaitLimit));
        }
    }

    /// <summary>AC-12: an exception nobody expected is a failure, and only its type name is logged.</summary>
    public sealed class Unexpected
    {
        [Fact]
        public async Task AReadThatThrows_IsAFailureAndLogsOnlyTheType()
        {
            using LogCapture logs = new();

            PlanCountsResult result = await TokenFreeWeekCounts.Guarded(
                () => throw new InvalidOperationException("markertask /plans/202649"), logs.For<Safety>());

            Assert.True(result.Failed);
            Assert.Null(result.Counts);
            string line = Assert.Single(logs.Lines);
            Assert.Contains(nameof(InvalidOperationException), line, StringComparison.Ordinal);
            Assert.All(Markers, marker => Assert.DoesNotContain(marker, line, StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>AC-5, AC-11, AC-12: the token rule elsewhere, the headers, the Host and method rules, and that no
    /// text or name gets out.</summary>
    public sealed class Safety
    {
        private const string ExpectedPolicy =
            "default-src 'none'; script-src 'self'; style-src 'self'; img-src 'self'; connect-src 'self'; "
            + "manifest-src 'self'; worker-src 'self'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'";

        [Fact]
        public async Task ApiWeek_StillNeedsTheToken()
        {
            using TempFactoryRoot root = EveryStatus();
            using ServerFactory factory = Server(root);
            using HttpClient client = factory.CreateClient();

            using HttpResponseMessage before = await client.GetAsync(WeekApiTests.Route);
            await AssertAnswer(factory, HttpStatusCode.OK, AllCounts);
            using HttpResponseMessage after = await client.GetAsync(WeekApiTests.Route);

            Assert.Equal(HttpStatusCode.Unauthorized, before.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, after.StatusCode);
        }

        /// <summary>Every kind of answer has the headers, and none has a marker word or the root path in its body, its
        /// headers or the log.</summary>
        [Theory]
        [InlineData("counts", 200)]
        [InlineData("no plan", 200)]
        [InlineData("no plans folder", 502)]
        [InlineData("broken plan", 502)]
        [InlineData("unreadable backlog", 502)]
        public async Task EveryAnswer_HasTheHeadersAndNoText(string kind, int status)
        {
            using TempFactoryRoot root = EveryStatus();
            string plans = Path.Combine(root.Path, "plans");
            string plan = Path.Combine(plans, WeekApiTests.WeekTwo);
            switch (kind)
            {
                case "no plan":
                    File.Move(plan, Path.Combine(plans, WeekApiTests.WeekOne));
                    break;
                case "no plans folder":
                    Directory.Delete(plans, true);
                    break;
                case "broken plan":
                    File.WriteAllText(plan, File.ReadAllText(plan)[..^1]);
                    break;
                case "unreadable backlog":
                    BreakBacklog(root);
                    break;
            }

            using ServerFactory factory = Server(root);
            using HttpClient client = factory.CreateClient();

            using HttpResponseMessage response = await client.GetAsync(Route);

            Assert.Equal(status, (int)response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore);
            Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
            Assert.Equal(ExpectedPolicy, string.Join(",", response.Headers.GetValues("Content-Security-Policy")));
            Assert.Equal("nosniff", string.Join(",", response.Headers.GetValues("X-Content-Type-Options")));
            string sent = response.Headers.ToString() + response.Content.Headers
                + await response.Content.ReadAsStringAsync();
            Assert.All(
                Markers.Append(root.Path),
                marker => Assert.DoesNotContain(marker, sent, StringComparison.OrdinalIgnoreCase));
            if (status == 502)
            {
                AssertLogIsClean(factory, root.Path);
            }
        }

        [Fact]
        public async Task AWrongHost_Is421()
        {
            using TempFactoryRoot root = EveryStatus();
            using ServerFactory factory = Server(root);
            using HttpClient client = factory.CreateClient();
            using HttpRequestMessage request = new(HttpMethod.Get, Route);
            request.Headers.Host = "evil.example:8100";

            using HttpResponseMessage response = await client.SendAsync(request);

            Assert.Equal(HttpStatusCode.MisdirectedRequest, response.StatusCode);
            Assert.Equal("{\"error\":\"bad_host\"}", await response.Content.ReadAsStringAsync());
        }

        [Theory]
        [InlineData("POST")]
        [InlineData("PUT")]
        [InlineData("DELETE")]
        public async Task OtherMethods_Are405(string method)
        {
            using TempFactoryRoot root = EveryStatus();
            using ServerFactory factory = Server(root);
            using HttpClient client = factory.CreateClient();
            using HttpRequestMessage request = new(new HttpMethod(method), Route);

            using HttpResponseMessage response = await client.SendAsync(request);

            Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
        }
    }

    /// <summary>AC-13: the address and its exception are documented.</summary>
    public sealed class Docs
    {
        [Fact]
        public void TheDocs_NameTheAddressAndTheDecision()
        {
            Assert.Contains(Route, RepoDocs.Doc("week.md"), StringComparison.Ordinal);
            string safety = RepoDocs.Doc("server-safety.md");
            Assert.Contains(Route, safety, StringComparison.Ordinal);
            Assert.Contains("(decisions/003-token-free-week-counts.md)", safety, StringComparison.Ordinal);
        }
    }
}
