using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ControlRoom.Server.Tests;

/// <summary><c>GET /api/week</c> (#192) over temp factory roots with real plan files: the current week from the
/// fake clock's local date, the query rules, the fixed error answers and the typed plan. Nothing starts a program
/// but git, and no test reads a real factory root.</summary>
public static class WeekApiTests
{
    internal const string Route = "/api/week";

    internal const string Failed = "{\"error\":\"week_failed\"}";

    internal const string WeekOne = "202648_2026-11-24-2026-11-30.json";

    internal const string WeekTwo = "202649_2026-12-01-2026-12-07.json";

    internal const string Backlog =
        "# Backlog\n"
        + "- [x] [#1](backlog/001-done.md) Done item → 100-done\n"
        + "- [ ] [#2](backlog/002-open.md) Open item\n";

    /// <summary>Thursday of week 202649, 12:00 UTC.</summary>
    internal static readonly DateTimeOffset InWeekTwo = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);

    internal static string Plan(string from, string to)
    {
        return "{\"format\":1,\"week\":{\"from\":\"" + from + "\",\"to\":\"" + to + "\"},"
            + "\"goals\":[{\"title\":\"Ship week page\",\"status\":\"open\",\"note\":\"by Friday\"}],"
            + "\"tasks\":["
            + "{\"text\":\"Build it\",\"owner\":\"factory\",\"ref\":\"Times#2\"},"
            + "{\"text\":\"Review it\",\"owner\":\"you\",\"after\":\"Times#2\",\"done\":false},"
            + "{\"text\":\"Lost\",\"owner\":\"collaborator\",\"ref\":\"Kessa#1\"}"
            + "],"
            + "\"releases\":[{\"project\":\"Times\",\"version\":\"0.9.0\"},{\"project\":\"Kessa\"}]}";
    }

    /// <summary>A root with the project <c>Times</c> and the plans of weeks 202648 and 202649.</summary>
    internal static TempFactoryRoot TwoWeeks()
    {
        TempFactoryRoot root = new();
        root.AddProject("Times", Backlog);
        AddPlan(root.Path, WeekOne, Plan("2026-11-24", "2026-11-30"));
        AddPlan(root.Path, WeekTwo, Plan("2026-12-01", "2026-12-07"));
        return root;
    }

    internal static string AddPlan(string folder, string name, string text, string plans = "plans")
    {
        string where = Path.Combine(folder, plans);
        Directory.CreateDirectory(where);
        string file = Path.Combine(where, name);
        File.WriteAllText(file, text);
        return file;
    }

    internal static ServerFactory Server(TempFactoryRoot root, DateTimeOffset now)
    {
        ServerFactory factory = new(root.Path);
        factory.Time.Now = now;
        return factory;
    }

    internal static async Task<(HttpStatusCode Status, string Body, HttpResponseMessage Response)> Get(
        ServerFactory factory, string path)
    {
        using HttpClient client = factory.CreateTokenClient();
        HttpResponseMessage response = await client.GetAsync(path);
        return (response.StatusCode, await response.Content.ReadAsStringAsync(), response);
    }

    internal static async Task AssertFailed(ServerFactory factory, string path)
    {
        (HttpStatusCode status, string body, HttpResponseMessage response) = await Get(factory, path);
        response.Dispose();
        Assert.Equal(HttpStatusCode.BadGateway, status);
        Assert.Equal(Failed, body);
    }

    /// <summary>AC-1, AC-2: the current week from the clock's local date, no current week, empty and missing
    /// folders, and the plans folder from config.</summary>
    public sealed class Current
    {
        [Fact]
        public async Task NoQuery_ShowsTheCurrentWeekAndItsResolvedPlan()
        {
            using TempFactoryRoot root = TwoWeeks();
            using ServerFactory factory = Server(root, InWeekTwo);

            (HttpStatusCode status, string body, HttpResponseMessage response) = await Get(factory, Route);
            using (response)
            {
                Assert.Equal(HttpStatusCode.OK, status);
                Assert.True(response.Headers.CacheControl?.NoStore);
                Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
            }

            using JsonDocument json = JsonDocument.Parse(body);
            Assert.Equal(["weeks", "week", "plan"], json.RootElement.EnumerateObject().Select(p => p.Name));
            Assert.Equal("202649", json.RootElement.GetProperty("week").GetString());
            Assert.Equal(
                "[{\"week\":\"202648\",\"from\":\"2026-11-24\",\"to\":\"2026-11-30\",\"current\":false},"
                + "{\"week\":\"202649\",\"from\":\"2026-12-01\",\"to\":\"2026-12-07\",\"current\":true}]",
                json.RootElement.GetProperty("weeks").GetRawText());
            JsonElement plan = json.RootElement.GetProperty("plan");
            Assert.Equal(WeekTwo, plan.GetProperty("file").GetString());
            JsonElement[] tasks = [.. plan.GetProperty("tasks").EnumerateArray()];
            Assert.Equal("open", tasks[0].GetProperty("status").GetString());
            Assert.Equal("Open item", tasks[0].GetProperty("item").GetProperty("title").GetString());
            Assert.Equal("blocked", tasks[1].GetProperty("status").GetString());
            Assert.Equal("Times#2", tasks[1].GetProperty("waitsFor")[0].GetString());
            Assert.Equal("missing", tasks[2].GetProperty("status").GetString());
            Assert.Equal("missing", plan.GetProperty("releases")[1].GetProperty("status").GetString());
        }

        [Fact]
        public async Task Head_IsAlso200NoStore()
        {
            using TempFactoryRoot root = TwoWeeks();
            using ServerFactory factory = Server(root, InWeekTwo);
            using HttpClient client = factory.CreateTokenClient();
            using HttpRequestMessage request = new(HttpMethod.Head, Route);

            using HttpResponseMessage response = await client.SendAsync(request);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore);
        }

        [Fact]
        public async Task TheLocalDateDecides_NotTheUtcDate()
        {
            using TempFactoryRoot root = TwoWeeks();
            // Monday 2026-11-30 20:00 UTC is already Tuesday 2026-12-01 at UTC+14.
            using ServerFactory factory = Server(root, new DateTimeOffset(2026, 11, 30, 20, 0, 0, TimeSpan.Zero));
            factory.Time.Zone = TimeZoneInfo.CreateCustomTimeZone("plus14", TimeSpan.FromHours(14), "plus14", "plus14");

            (HttpStatusCode status, string body, HttpResponseMessage response) = await Get(factory, Route);
            response.Dispose();

            Assert.Equal(HttpStatusCode.OK, status);
            using JsonDocument json = JsonDocument.Parse(body);
            Assert.Equal("202649", json.RootElement.GetProperty("week").GetString());
        }

        [Fact]
        public async Task TwoPlansHoldTheDay_TheLastByNameIsCurrent()
        {
            using TempFactoryRoot root = TwoWeeks();
            AddPlan(root.Path, "202650_2026-12-01-2026-12-07.json", Plan("2026-12-01", "2026-12-07"));
            using ServerFactory factory = Server(root, InWeekTwo);

            (HttpStatusCode status, string body, HttpResponseMessage response) = await Get(factory, Route);
            response.Dispose();

            Assert.Equal(HttpStatusCode.OK, status);
            using JsonDocument json = JsonDocument.Parse(body);
            Assert.Equal("202650", json.RootElement.GetProperty("week").GetString());
            Assert.Equal(
                [false, false, true],
                json.RootElement.GetProperty("weeks").EnumerateArray()
                    .Select(w => w.GetProperty("current").GetBoolean()));
        }

        [Fact]
        public async Task NoCurrentEntry_AnswersNullWeekAndPlan()
        {
            using TempFactoryRoot root = new();
            AddPlan(root.Path, WeekOne, Plan("2026-11-24", "2026-11-30"));
            using ServerFactory factory = Server(root, InWeekTwo);

            (HttpStatusCode status, string body, HttpResponseMessage response) = await Get(factory, Route);
            response.Dispose();

            Assert.Equal(HttpStatusCode.OK, status);
            Assert.Equal(
                "{\"weeks\":[{\"week\":\"202648\",\"from\":\"2026-11-24\",\"to\":\"2026-11-30\",\"current\":false}],"
                + "\"week\":null,\"plan\":null}",
                body);
        }

        [Fact]
        public async Task EmptyFolder_AnswersNoWeeks()
        {
            using TempFactoryRoot root = new();
            AddPlan(root.Path, "notes.txt", "not a plan");
            using ServerFactory factory = Server(root, InWeekTwo);

            (HttpStatusCode status, string body, HttpResponseMessage response) = await Get(factory, Route);
            response.Dispose();

            Assert.Equal(HttpStatusCode.OK, status);
            Assert.Equal("{\"weeks\":[],\"week\":null,\"plan\":null}", body);
        }

        [Fact]
        public async Task MissingFolder_Is502WithoutThePath()
        {
            using TempFactoryRoot root = new();
            using ServerFactory factory = Server(root, InWeekTwo);

            await AssertFailed(factory, Route);
            Assert.DoesNotContain(factory.Logs.Lines, line => line.Contains(root.Path, StringComparison.Ordinal));
        }

        [Fact]
        public async Task PlansFolderFromConfig_IsTheOneRead()
        {
            using TempFactoryRoot root = TwoWeeks();
            string name = "202640_2026-12-01-2026-12-07.json";
            AddPlan(root.Path, name, Plan("2026-12-01", "2026-12-07"), plans: "elsewhere");
            using ServerFactory factory = Server(root, InWeekTwo);
            factory.PlansDir = Path.Combine(root.Path, "elsewhere");

            (HttpStatusCode status, string body, HttpResponseMessage response) = await Get(factory, Route);
            response.Dispose();

            Assert.Equal(HttpStatusCode.OK, status);
            using JsonDocument json = JsonDocument.Parse(body);
            Assert.Equal(
                "[{\"week\":\"202640\",\"from\":\"2026-12-01\",\"to\":\"2026-12-07\",\"current\":true}]",
                json.RootElement.GetProperty("weeks").GetRawText());
            Assert.Equal(name, json.RootElement.GetProperty("plan").GetProperty("file").GetString());
        }
    }

    /// <summary>AC-2: the <c>week</c> query rules, checked before anything is read.</summary>
    public sealed class Query
    {
        [Theory]
        [InlineData("?week=20261")]
        [InlineData("?week=202654")]
        [InlineData("?week=202600")]
        [InlineData("?week=abc123")]
        [InlineData("?week=2026-01")]
        [InlineData("?week=")]
        [InlineData("?week=2026490")]
        [InlineData("?week=202649&week=202648")]
        [InlineData("?week=202649&x=1")]
        [InlineData("?other=1")]
        [InlineData("?Week=202649")]
        [InlineData("?week")]
        public async Task BadQuery_Is400InvalidBeforeAnythingIsRead(string query)
        {
            // No plans folder: a read would give 502.
            using TempFactoryRoot root = new();
            using ServerFactory factory = Server(root, InWeekTwo);

            (HttpStatusCode status, string body, HttpResponseMessage response) = await Get(factory, Route + query);
            response.Dispose();

            Assert.Equal(HttpStatusCode.BadRequest, status);
            Assert.Equal("{\"error\":\"invalid\"}", body);
        }

        [Fact]
        public async Task ListedWeek_GetsThatWeeksPlan()
        {
            using TempFactoryRoot root = TwoWeeks();
            using ServerFactory factory = Server(root, InWeekTwo);

            (HttpStatusCode status, string body, HttpResponseMessage response) =
                await Get(factory, Route + "?week=202648");
            response.Dispose();

            Assert.Equal(HttpStatusCode.OK, status);
            using JsonDocument json = JsonDocument.Parse(body);
            Assert.Equal("202648", json.RootElement.GetProperty("week").GetString());
            Assert.Equal(WeekOne, json.RootElement.GetProperty("plan").GetProperty("file").GetString());
        }

        [Fact]
        public async Task WellFormedWeekNotListed_Is404NoPlan()
        {
            using TempFactoryRoot root = TwoWeeks();
            using ServerFactory factory = Server(root, InWeekTwo);

            (HttpStatusCode status, string body, HttpResponseMessage response) =
                await Get(factory, Route + "?week=202601");
            response.Dispose();

            Assert.Equal(HttpStatusCode.NotFound, status);
            Assert.Equal("{\"error\":\"no_plan\"}", body);
        }

        [Theory]
        [InlineData("")]
        [InlineData("?week=202649")]
        public async Task TwoFilesForTheWeek_Is502(string query)
        {
            using TempFactoryRoot root = TwoWeeks();
            AddPlan(root.Path, "202649_2026-12-08-2026-12-14.json", Plan("2026-12-08", "2026-12-14"));
            using ServerFactory factory = Server(root, InWeekTwo);

            await AssertFailed(factory, Route + query);
        }
    }

    /// <summary>AC-3, AC-7: a plan file that is not a small regular file or breaks a rule, or a backlog that can't
    /// be read, is the one fixed <c>week_failed</c> answer, with nothing of it logged.</summary>
    public sealed class Failures
    {
        [Fact]
        public async Task BrokenPlan_Is502WithTheFixedText()
        {
            using TempFactoryRoot root = TwoWeeks();
            AddPlan(root.Path, WeekTwo, Plan("2026-12-01", "2026-12-07").Replace(
                "\"format\":1,", "\"format\":1.0,", StringComparison.Ordinal));
            using ServerFactory factory = Server(root, InWeekTwo);

            await AssertFailed(factory, Route);
            Assert.DoesNotContain(factory.Logs.Lines, line => line.Contains(root.Path, StringComparison.Ordinal));
        }

        [Fact]
        public async Task LinkedPlanFile_Is502()
        {
            using TempFactoryRoot root = TwoWeeks();
            string target = Path.Combine(root.Path, "outside.json");
            File.WriteAllText(target, Plan("2026-12-01", "2026-12-07"));
            string plan = Path.Combine(root.Path, "plans", WeekTwo);
            File.Delete(plan);
            File.CreateSymbolicLink(plan, target);
            using ServerFactory factory = Server(root, InWeekTwo);

            await AssertFailed(factory, Route);
        }

        [Fact]
        public async Task PlanOverOneMebibyte_Is502AndOneOfExactlyOneMebibyteLoads()
        {
            using TempFactoryRoot root = TwoWeeks();
            string plan = Plan("2026-12-01", "2026-12-07");
            string file = AddPlan(root.Path, WeekTwo, plan + new string(' ', 1024 * 1024 - plan.Length));
            Assert.Equal(1024 * 1024, new FileInfo(file).Length);
            using ServerFactory factory = Server(root, InWeekTwo);

            (HttpStatusCode status, _, HttpResponseMessage response) = await Get(factory, Route);
            response.Dispose();
            Assert.Equal(HttpStatusCode.OK, status);

            File.AppendAllText(file, " ");
            await AssertFailed(factory, Route);
        }

        [Fact]
        public async Task EmptyPlanFile_Is502()
        {
            using TempFactoryRoot root = TwoWeeks();
            AddPlan(root.Path, WeekTwo, string.Empty);
            using ServerFactory factory = Server(root, InWeekTwo);

            await AssertFailed(factory, Route);
        }

        [Fact]
        public async Task FifoPlan_Is502WithoutOpeningIt()
        {
            if (OperatingSystem.IsWindows())
            {
                return;
            }

            using TempFactoryRoot root = TwoWeeks();
            string plan = Path.Combine(root.Path, "plans", WeekTwo);
            File.Delete(plan);
            TempFactoryRoot.MakeFifo(plan);
            using ServerFactory factory = Server(root, InWeekTwo);

            await AssertFailed(factory, Route);
        }

        [Fact]
        public async Task BacklogThatIsNotUtf8_Is502()
        {
            using TempFactoryRoot root = TwoWeeks();
            File.WriteAllBytes(
                Path.Combine(root.Path, "Times", "backlog.md"),
                [.. Encoding.UTF8.GetBytes("- [ ] [#2](backlog/002-open.md) Open "), 0xff, (byte)'\n']);
            using ServerFactory factory = Server(root, InWeekTwo);

            await AssertFailed(factory, Route);
            Assert.DoesNotContain(factory.Logs.Lines, line => line.Contains("backlog.md", StringComparison.Ordinal));
        }

        [Fact]
        public async Task LinkedBacklog_Is502AndItsTargetIsNotShown()
        {
            using TempFactoryRoot root = TwoWeeks();
            string target = Path.Combine(root.Path, "elsewhere.md");
            File.WriteAllText(target, Backlog.Replace("Open item", "Secret line", StringComparison.Ordinal));
            string backlog = Path.Combine(root.Path, "Times", "backlog.md");
            File.Delete(backlog);
            File.CreateSymbolicLink(backlog, target);
            using ServerFactory factory = Server(root, InWeekTwo);

            await AssertFailed(factory, Route);
        }

        [Fact]
        public async Task FifoBacklog_Is502WithoutOpeningIt()
        {
            if (OperatingSystem.IsWindows())
            {
                return;
            }

            using TempFactoryRoot root = TwoWeeks();
            string backlog = Path.Combine(root.Path, "Times", "backlog.md");
            File.Delete(backlog);
            TempFactoryRoot.MakeFifo(backlog);
            using ServerFactory factory = Server(root, InWeekTwo);

            await AssertFailed(factory, Route);
        }

        [Fact]
        public async Task BacklogOverTheCap_Is502AndOneAtTheCapLoads()
        {
            using TempFactoryRoot root = TwoWeeks();
            string backlog = Path.Combine(root.Path, "Times", "backlog.md");
            int padding = 4 * 1024 * 1024 - Encoding.UTF8.GetByteCount(Backlog);
            File.WriteAllText(backlog, Backlog + new string('\n', padding));
            Assert.Equal(4 * 1024 * 1024, new FileInfo(backlog).Length);
            using ServerFactory factory = Server(root, InWeekTwo);

            (HttpStatusCode status, string body, HttpResponseMessage response) = await Get(factory, Route);
            response.Dispose();
            Assert.Equal(HttpStatusCode.OK, status);
            Assert.Contains("\"Open item\"", body, StringComparison.Ordinal);

            File.AppendAllText(backlog, "\n");
            await AssertFailed(factory, Route);
        }
    }

    /// <summary>#202 AC-3, AC-7, AC-8: links are handled the way RoomKit's <see cref="WeekPlanReader"/> handles them
    /// (job 564): the answer equals the reader's own over the same root and config, a linked plans folder gives the
    /// status recorded here, and a linked project folder or <c>CLAUDE.md</c> is no project.</summary>
    public sealed class Links
    {
        private const string KessaBacklog = "# Backlog\n- [ ] [#1](backlog/001-kessa.md) Kessa item\n";

        /// <summary>The status RoomKit 0.8.0 gives for a plans folder that is a directory link (recorded in
        /// <c>build.md</c>).</summary>
        private const HttpStatusCode LinkedPlansStatus = HttpStatusCode.OK;

        /// <summary>The <c>/api/week</c> status and body, after checking both equal what
        /// <see cref="WeekEndpoint.Reader"/> answers for the same root, config, day and GitHub snapshot.</summary>
        private static async Task<(HttpStatusCode Status, string Body)> GetAndCompare(ServerFactory factory, string root)
        {
            (HttpStatusCode status, string body, HttpResponseMessage response) = await Get(factory, Route);
            response.Dispose();
            IConfiguration config = factory.Services.GetRequiredService<IConfiguration>();
            GithubBacklogReader github = factory.Services.GetRequiredService<GithubBacklogReader>();
            WeekAnswer answer = await WeekEndpoint.Reader(new FactoryRoot(root), config)
                .Answer(null, WeekEndpoint.Today(factory.Time), github.Snapshot());
            Assert.Equal(answer.StatusCode, (int)status);
            string expected = answer.Response is null
                ? answer.ErrorBody!
                : JsonSerializer.Serialize(answer.Response, new JsonSerializerOptions(JsonSerializerDefaults.Web));
            Assert.Equal(expected, body);
            return (status, body);
        }

        private static JsonElement TaskAt(string body, int index)
        {
            using JsonDocument json = JsonDocument.Parse(body);
            return json.RootElement.GetProperty("plan").GetProperty("tasks")[index].Clone();
        }

        private static JsonElement ReleaseAt(string body, int index)
        {
            using JsonDocument json = JsonDocument.Parse(body);
            return json.RootElement.GetProperty("plan").GetProperty("releases")[index].Clone();
        }

        [Fact]
        public async Task LinkedPlansFolder_AnswersAsRoomKitsReader()
        {
            using TempFactoryRoot root = new();
            root.AddProject("Times", Backlog);
            using TempFactoryRoot outside = new();
            AddPlan(outside.Path, WeekTwo, Plan("2026-12-01", "2026-12-07"), "real-plans");
            string link = Path.Combine(root.Path, "linked-plans");
            Directory.CreateSymbolicLink(link, Path.Combine(outside.Path, "real-plans"));
            using ServerFactory factory = Server(root, InWeekTwo);
            factory.PlansDir = link;

            (HttpStatusCode status, string body) = await GetAndCompare(factory, root.Path);

            Assert.Equal(LinkedPlansStatus, status);
            Assert.DoesNotContain(outside.Path, body, StringComparison.Ordinal);
        }

        /// <summary>#236 (RoomKit 0.9.0): a running job for the task's item gives <c>running</c> from a real
        /// <c>factory</c> folder; through a linked one it is not read, so the task keeps the status it has without any
        /// job.</summary>
        [Theory]
        [InlineData(false, false, "open")]
        [InlineData(true, false, "running")]
        [InlineData(true, true, "open")]
        public async Task LinkedFactoryFolder_ItsJobsAreNotRead(bool job, bool linked, string expected)
        {
            using TempFactoryRoot root = TwoWeeks();
            if (job)
            {
                root.AddJob("200-open", "{\"project\":\"Times\",\"stage\":\"build\","
                    + "\"stories\":[\"Times/backlog/002-open.md\"]}");
            }

            if (linked)
            {
                root.LinkFactoryFolder();
            }

            using ServerFactory factory = Server(root, InWeekTwo);

            (HttpStatusCode status, string body) = await GetAndCompare(factory, root.Path);

            Assert.Equal(HttpStatusCode.OK, status);
            JsonElement task = TaskAt(body, 0);
            Assert.Equal("Times#2", task.GetProperty("ref").GetString());
            Assert.Equal(expected, task.GetProperty("status").GetString());
        }

        [Fact]
        public async Task RealKessaFolder_ResolvesKessa1()
        {
            using TempFactoryRoot root = TwoWeeks();
            root.AddProject("Kessa", KessaBacklog);
            using ServerFactory factory = Server(root, InWeekTwo);

            (HttpStatusCode status, string body) = await GetAndCompare(factory, root.Path);

            Assert.Equal(HttpStatusCode.OK, status);
            JsonElement lost = TaskAt(body, 2);
            Assert.Equal("Kessa#1", lost.GetProperty("ref").GetString());
            Assert.Equal("open", lost.GetProperty("status").GetString());
            Assert.Equal("Kessa item", lost.GetProperty("item").GetProperty("title").GetString());
        }

        [Fact]
        public async Task LinkedKessaFolder_IsNoProject()
        {
            using TempFactoryRoot root = TwoWeeks();
            using TempFactoryRoot outside = new();
            string real = outside.AddProject("Kessa", KessaBacklog);
            Directory.CreateSymbolicLink(Path.Combine(root.Path, "Kessa"), real);
            using ServerFactory factory = Server(root, InWeekTwo);

            (HttpStatusCode status, string body) = await GetAndCompare(factory, root.Path);

            Assert.Equal(HttpStatusCode.OK, status);
            JsonElement lost = TaskAt(body, 2);
            Assert.Equal("Kessa#1", lost.GetProperty("ref").GetString());
            Assert.Equal("missing", lost.GetProperty("status").GetString());
            Assert.False(lost.TryGetProperty("item", out _));
            Assert.Equal("missing", ReleaseAt(body, 1).GetProperty("status").GetString());
            Assert.DoesNotContain("Kessa item", body, StringComparison.Ordinal);
        }

        [Fact]
        public async Task LinkedClaudeMd_IsNoProject()
        {
            using TempFactoryRoot root = TwoWeeks();
            string kessa = root.AddProject("Kessa", KessaBacklog);
            string claude = Path.Combine(kessa, "CLAUDE.md");
            string target = Path.Combine(root.Path, "kessa-claude.md");
            File.Move(claude, target);
            File.CreateSymbolicLink(claude, target);
            using ServerFactory factory = Server(root, InWeekTwo);

            (HttpStatusCode status, string body) = await GetAndCompare(factory, root.Path);

            Assert.Equal(HttpStatusCode.OK, status);
            JsonElement lost = TaskAt(body, 2);
            Assert.Equal("missing", lost.GetProperty("status").GetString());
            Assert.False(lost.TryGetProperty("item", out _));
            Assert.DoesNotContain("Kessa item", body, StringComparison.Ordinal);
        }
    }

    /// <summary>AC-7: only round 1's fields reach the page: no <c>format</c>, no <c>done</c>.</summary>
    public sealed class Shape
    {
        [Fact]
        public async Task Plan_HasOnlyTheDocumentedFields()
        {
            using TempFactoryRoot root = TwoWeeks();
            using ServerFactory factory = Server(root, InWeekTwo);

            (HttpStatusCode status, string body, HttpResponseMessage response) = await Get(factory, Route);
            response.Dispose();

            Assert.Equal(HttpStatusCode.OK, status);
            using JsonDocument json = JsonDocument.Parse(body);
            JsonElement plan = json.RootElement.GetProperty("plan");
            Assert.Equal(["week", "file", "goals", "tasks", "releases"], Names(plan));
            Assert.Equal(["from", "to"], Names(plan.GetProperty("week")));
            Assert.Equal(["title", "status", "note"], Names(plan.GetProperty("goals")[0]));
            JsonElement build = plan.GetProperty("tasks")[0];
            Assert.Equal(["text", "owner", "ref", "status", "waitsFor", "item"], Names(build));
            Assert.Equal(["title", "mark"], Names(build.GetProperty("item")));
            Assert.Equal(" ", build.GetProperty("item").GetProperty("mark").GetString());
            Assert.Equal(["text", "owner", "after", "status", "waitsFor"], Names(plan.GetProperty("tasks")[1]));
            JsonElement release = plan.GetProperty("releases")[0];
            Assert.Equal(["project", "version", "lastTag", "mergesSince", "status"], Names(release));
            JsonElement missing = plan.GetProperty("releases")[1];
            Assert.Equal(["project", "lastTag", "mergesSince", "status"], Names(missing));
            Assert.Equal(JsonValueKind.Null, missing.GetProperty("lastTag").ValueKind);
            Assert.Equal(JsonValueKind.Null, missing.GetProperty("mergesSince").ValueKind);
            Assert.DoesNotContain("format", body, StringComparison.Ordinal);
            Assert.DoesNotContain("\"done\"", body, StringComparison.Ordinal);
            Assert.DoesNotContain(root.Path, body, StringComparison.Ordinal);
        }

        private static string[] Names(JsonElement element)
        {
            return [.. element.EnumerateObject().Select(p => p.Name)];
        }
    }

    /// <summary>AC-8: the token gate, the Host check and the method come before anything is read. Each root has no
    /// plans folder, so a read would have given 502.</summary>
    public sealed class Gates
    {
        [Fact]
        public async Task WithoutTheToken_Is401()
        {
            using TempFactoryRoot root = new();
            using ServerFactory factory = Server(root, InWeekTwo);
            using HttpClient client = factory.CreateClient();

            using HttpResponseMessage response = await client.GetAsync(Route);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Fact]
        public async Task BadHost_Is421()
        {
            using TempFactoryRoot root = new();
            using ServerFactory factory = Server(root, InWeekTwo);
            using HttpClient client = factory.CreateTokenClient();
            using HttpRequestMessage request = new(HttpMethod.Get, Route);
            request.Headers.Host = "evil.example:8100";

            using HttpResponseMessage response = await client.SendAsync(request);

            Assert.Equal(HttpStatusCode.MisdirectedRequest, response.StatusCode);
            Assert.Equal("{\"error\":\"bad_host\"}", await response.Content.ReadAsStringAsync());
        }

        [Fact]
        public async Task Post_IsRefused()
        {
            using TempFactoryRoot root = new();
            using ServerFactory factory = Server(root, InWeekTwo);
            using HttpClient client = factory.CreateTokenClient();

            using HttpResponseMessage response = await client.PostAsync(Route, new StringContent("{}"));

            Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
        }
    }

    /// <summary>AC-7: This week resolves <c>Gh#n</c> from the GitHub backlog; a backlog that is loading or failed
    /// makes the whole answer <c>502 week_failed</c>, with its fixed reason when that is the only failure (#627).
    /// </summary>
    public sealed class Github
    {
        internal const string LoadingBody = "{\"error\":\"week_failed\",\"reason\":\"loading\"}";

        internal const string GithubFailedBody = "{\"error\":\"week_failed\",\"reason\":\"github_failed\"}";

        private const string Gh4Plan =
            "{\"format\":1,\"week\":{\"from\":\"2026-12-01\",\"to\":\"2026-12-07\"},\"goals\":[],"
            + "\"tasks\":[{\"text\":\"Four\",\"owner\":\"you\",\"ref\":\"Gh#4\"},"
            + "{\"text\":\"P\",\"owner\":\"factory\",\"ref\":\"Plain#1\"}],\"releases\":[]}";

        private static GithubFixture Gh4Fixture(Action<TempFactoryRoot>? more = null)
        {
            GithubFixture fixture = new(root =>
            {
                AddPlan(root.Path, WeekTwo, Gh4Plan);
                more?.Invoke(root);
            });
            fixture.Server.Time.Now = InWeekTwo;
            return fixture;
        }

        private static async Task AssertBody(ServerFactory server, HttpStatusCode expected, string expectedBody)
        {
            (HttpStatusCode status, string body, HttpResponseMessage response) = await Get(server, Route);
            response.Dispose();
            Assert.Equal(expected, status);
            Assert.Equal(expectedBody, body);
        }

        [Fact]
        public async Task Gh4_IsLoadingThenFailedThenReady()
        {
            using GithubFixture fixture = Gh4Fixture();
            fixture.JobPy.Hold();
            await AssertBody(fixture.Server, HttpStatusCode.BadGateway, LoadingBody);

            fixture.ShowFails = new JobPyResult(1, "", "boom-marker\n", false);
            fixture.JobPy.Release();
            await GithubFixture.WaitUntil(() => fixture.Reader.State(GithubFixture.Project).State == GithubReadState.Failed);
            await AssertBody(fixture.Server, HttpStatusCode.BadGateway, GithubFailedBody);

            fixture.ShowFails = null;
            fixture.Server.Time.Advance(GithubFixture.CacheAge);
            await GithubFixture.WaitUntil(() => fixture.Reader.State(GithubFixture.Project).IsReady);
            (HttpStatusCode status, string body, HttpResponseMessage response) = await Get(fixture.Server, Route);
            response.Dispose();
            Assert.True(status == HttpStatusCode.OK, body);
            using JsonDocument json = JsonDocument.Parse(body);
            JsonElement item = json.RootElement.GetProperty("plan").GetProperty("tasks")[0].GetProperty("item");
            Assert.Equal("Proposal", item.GetProperty("title").GetString());
            Assert.Equal("?", item.GetProperty("mark").GetString());
        }

        [Fact]
        public async Task ABrokenPlan_IsThePlainWeekFailedWhileTheBacklogLoads()
        {
            using GithubFixture fixture = new(root => AddPlan(root.Path, WeekTwo, "{\"format\":1,\"tasks\":"));
            fixture.Server.Time.Now = InWeekTwo;
            fixture.JobPy.Hold();

            await AssertFailed(fixture.Server, Route);
        }

        [Fact]
        public async Task AnotherUnreadableBacklog_IsThePlainWeekFailedWhileTheBacklogLoads()
        {
            using GithubFixture fixture = Gh4Fixture(root =>
            {
                string file = Path.Combine(root.Path, GithubFixture.FileProject, "backlog.md");
                File.Delete(file);
                Directory.CreateDirectory(file);
            });
            fixture.JobPy.Hold();

            await AssertFailed(fixture.Server, Route);
        }

        private static string Plan()
        {
            return "{\"format\":1,\"week\":{\"from\":\"2026-12-01\",\"to\":\"2026-12-07\"},\"goals\":[],"
                + "\"tasks\":["
                + "{\"text\":\"One\",\"owner\":\"factory\",\"ref\":\"Gh#1\"},"
                + "{\"text\":\"Two\",\"owner\":\"factory\",\"ref\":\"Gh#2\"},"
                + "{\"text\":\"Five\",\"owner\":\"factory\",\"ref\":\"Gh#5\"},"
                + "{\"text\":\"Hand\",\"owner\":\"you\",\"ref\":\"Gh#3\"},"
                + "{\"text\":\"Stale\",\"owner\":\"factory\",\"ref\":\"Gh#90\"}"
                + "],\"releases\":[]}";
        }

        private static GithubFixture Fixture()
        {
            GithubFixture fixture = new(root => AddPlan(root.Path, WeekTwo, Plan()));
            fixture.Server.Time.Now = InWeekTwo;
            return fixture;
        }

        [Fact]
        public async Task Refs_ResolveFromTheGithubBacklog()
        {
            using GithubFixture fixture = Fixture();
            using HttpClient client = await fixture.Start();

            using HttpResponseMessage response = await client.GetAsync(Route);
            string body = await response.Content.ReadAsStringAsync();

            Assert.True(response.StatusCode == HttpStatusCode.OK, body);
            using JsonDocument json = JsonDocument.Parse(body);
            JsonElement[] tasks = [.. json.RootElement.GetProperty("plan").GetProperty("tasks").EnumerateArray()];
            Assert.Equal("open", tasks[0].GetProperty("status").GetString());
            Assert.Equal("First open", tasks[0].GetProperty("item").GetProperty("title").GetString());
            Assert.Equal("blocked", tasks[1].GetProperty("status").GetString());
            Assert.Equal("Gh#1", tasks[1].GetProperty("waitsFor")[0].GetString());
            Assert.Equal("done", tasks[2].GetProperty("status").GetString());
            Assert.Equal("Done thing", tasks[2].GetProperty("item").GetProperty("title").GetString());
            Assert.Equal("waiting", tasks[3].GetProperty("status").GetString());
            Assert.Equal("missing", tasks[4].GetProperty("status").GetString());
            Assert.Equal(1, fixture.JobPy.ShowCount);
        }

        [Fact]
        public async Task ALoadingBacklog_Is502WeekFailedLoading()
        {
            using GithubFixture fixture = Fixture();
            fixture.JobPy.Hold();

            await AssertBody(fixture.Server, HttpStatusCode.BadGateway, LoadingBody);
        }

        [Fact]
        public async Task AFailedBacklog_Is502WeekFailedGithubFailed()
        {
            using GithubFixture fixture = Fixture();
            fixture.ShowFails = new JobPyResult(1, "", "boom\n", false);
            using HttpClient client = await fixture.Start();

            await AssertBody(fixture.Server, HttpStatusCode.BadGateway, GithubFailedBody);
        }

        [Fact]
        public async Task APlanWithoutGithubRefs_StillResolvesWhileTheBacklogLoads()
        {
            using GithubFixture fixture = new(root =>
            {
                AddPlan(root.Path, WeekTwo, "{\"format\":1,\"week\":{\"from\":\"2026-12-01\","
                    + "\"to\":\"2026-12-07\"},\"goals\":[],\"tasks\":[{\"text\":\"P\",\"owner\":\"factory\","
                    + "\"ref\":\"Plain#1\"}],\"releases\":[]}");
            });
            fixture.Server.Time.Now = InWeekTwo;
            fixture.JobPy.Hold();

            (HttpStatusCode status, string body, HttpResponseMessage response) =
                await Get(fixture.Server, Route);
            response.Dispose();

            Assert.True(status == HttpStatusCode.OK, body);
            Assert.Contains("Plain item", body, StringComparison.Ordinal);
        }

        /// <summary>#211: the factory's own GitHub backlog (job.py's <c>github_row("factory")</c>): item 7 is on
        /// GitHub, item 8 only in the factory's frozen <c>backlog.md</c> (develop dir and root), which also has a
        /// stale item 7.</summary>
        private const string FactoryPlan =
            "{\"format\":1,\"week\":{\"from\":\"2026-12-01\",\"to\":\"2026-12-07\"},\"goals\":[],"
            + "\"tasks\":[{\"text\":\"Seven\",\"owner\":\"factory\",\"ref\":\"factory#7\"},"
            + "{\"text\":\"Eight\",\"owner\":\"you\",\"ref\":\"factory#8\"}],\"releases\":[]}";

        private const string FactoryFileBacklog =
            "# Backlog\n\n- [ ] [#7](backlog/007-stale-seven.md) Stale seven\n"
            + "- [h] [#8](backlog/008-file-only.md) File only\n";

        private const string FactoryGithubRow = "\"factory\":{\"merge\":\"local\",\"backlog\":\"github\","
            + "\"backlogRepo\":\"o/factory-backlog\",\"backlogProject\":3}";

        private static readonly GithubItem[] FactoryItems =
        [
            new(6, " ", "Factory open"),
            new(7, "?", "Factory proposal"),
        ];

        /// <summary>The factory's <c>backlog show</c> answers: <see cref="Fails"/> when set, else
        /// <see cref="FactoryItems"/> as <c>"project":"factory"</c>.</summary>
        private sealed class FactoryShow
        {
            public JobPyResult? Fails { get; set; }
        }

        private static bool IsFactoryShow(IReadOnlyList<string> arguments)
        {
            return FakeJobPy.IsShow(arguments) && arguments.Contains("--project=factory");
        }

        /// <summary>A <see cref="GithubFixture"/> over <see cref="FactoryPlan"/> whose root has the factory's
        /// <c>backlog.md</c> in its develop dir (<c>.develop</c>, a dot folder) and in the root, and
        /// <paramref name="factoryRow"/> (or none) in <c>projects.json</c> next to the <c>Gh</c> and <c>Plain</c> rows.
        /// </summary>
        private static (GithubFixture Fixture, FactoryShow Show, string DevelopBacklog) FactoryFixture(
            string? factoryRow)
        {
            string developBacklog = "";
            GithubFixture fixture = new(root =>
            {
                AddPlan(root.Path, WeekTwo, FactoryPlan);
                File.WriteAllText(Path.Combine(root.Path, "factory", "projects.json"),
                    "{\"" + GithubFixture.Project + "\":{\"merge\":\"pr\",\"backlog\":\"github\","
                    + "\"backlogRepo\":\"o/backlog\",\"backlogProject\":2},\"" + GithubFixture.FileProject
                    + "\":{\"merge\":\"local\"}" + (factoryRow is null ? "" : "," + factoryRow) + "}\n");
                File.WriteAllText(Path.Combine(root.Path, "factory", "backlog.md"), FactoryFileBacklog);
                string developFactory = Path.Combine(root.Path, ".develop", "factory");
                Directory.CreateDirectory(developFactory);
                developBacklog = Path.Combine(developFactory, "backlog.md");
                File.WriteAllText(developBacklog, FactoryFileBacklog);
            });
            fixture.Server.FactoryDevelopDir = Path.GetDirectoryName(Path.GetDirectoryName(developBacklog));
            fixture.Server.Time.Now = InWeekTwo;
            FactoryShow show = new();
            Func<IReadOnlyList<string>, JobPyResult> others = fixture.JobPy.Respond;
            fixture.JobPy.Respond = arguments => IsFactoryShow(arguments)
                ? show.Fails ?? new JobPyResult(0, GithubFixture.ShowJsonFor("factory", FactoryItems, null), "", false)
                : others(arguments);
            return (fixture, show, developBacklog);
        }

        private static async Task<JsonElement[]> FactoryTasks(ServerFactory server)
        {
            (HttpStatusCode status, string body, HttpResponseMessage response) = await Get(server, Route);
            response.Dispose();
            Assert.True(status == HttpStatusCode.OK, body);
            using JsonDocument json = JsonDocument.Parse(body);
            return [.. json.RootElement.GetProperty("plan").GetProperty("tasks").EnumerateArray()
                .Select(task => task.Clone())];
        }

        /// <summary>#211 AC-2: with the factory's github row a <c>factory#n</c> ref takes the GitHub item's title and
        /// mark, and a number only in the factory's <c>backlog.md</c> is <c>missing</c>.</summary>
        [Fact]
        public async Task FactoryRefs_ResolveFromTheFactoryGithubBacklog()
        {
            (GithubFixture fixture, _, _) = FactoryFixture(FactoryGithubRow);
            using GithubFixture owned = fixture;
            using HttpClient client = fixture.Server.CreateTokenClient();
            await GithubFixture.WaitUntil(() => fixture.Reader.State("factory").IsReady);

            JsonElement[] tasks = await FactoryTasks(fixture.Server);

            Assert.Equal("Factory proposal", tasks[0].GetProperty("item").GetProperty("title").GetString());
            Assert.Equal("?", tasks[0].GetProperty("item").GetProperty("mark").GetString());
            Assert.Equal("missing", tasks[1].GetProperty("status").GetString());
            Assert.False(tasks[1].TryGetProperty("item", out _));
            Assert.Contains(fixture.JobPy.Calls, call => call.SequenceEqual(GithubFixture.ShowArguments("factory")));
        }

        /// <summary>#211 AC-3: the factory's <c>backlog.md</c> in the develop dir is a folder (an unreadable backlog
        /// if it were read), and the answer is still 200, so the file is not read.</summary>
        [Fact]
        public async Task FactoryGithubRow_NeverReadsTheFactoryFile()
        {
            (GithubFixture fixture, _, string developBacklog) = FactoryFixture(FactoryGithubRow);
            using GithubFixture owned = fixture;
            File.Delete(developBacklog);
            Directory.CreateDirectory(developBacklog);
            using HttpClient client = fixture.Server.CreateTokenClient();
            await GithubFixture.WaitUntil(() => fixture.Reader.State("factory").IsReady);

            JsonElement[] tasks = await FactoryTasks(fixture.Server);

            Assert.Equal("Factory proposal", tasks[0].GetProperty("item").GetProperty("title").GetString());
        }

        /// <summary>#211 AC-4: the factory's GitHub backlog loading is <c>reason: loading</c>, a failed read
        /// <c>reason: github_failed</c>, and the next good read resolves the plan.</summary>
        [Fact]
        public async Task FactoryGithubBacklog_IsLoadingThenFailedThenReady()
        {
            (GithubFixture fixture, FactoryShow show, _) = FactoryFixture(FactoryGithubRow);
            using GithubFixture owned = fixture;
            fixture.JobPy.Hold();
            await AssertBody(fixture.Server, HttpStatusCode.BadGateway, LoadingBody);

            show.Fails = new JobPyResult(1, "", "boom-marker\n", false);
            fixture.JobPy.Release();
            await GithubFixture.WaitUntil(() => fixture.Reader.State("factory").State == GithubReadState.Failed);
            await AssertBody(fixture.Server, HttpStatusCode.BadGateway, GithubFailedBody);

            show.Fails = null;
            fixture.Server.Time.Advance(GithubFixture.CacheAge);
            await GithubFixture.WaitUntil(() => fixture.Reader.State("factory").IsReady);
            JsonElement[] tasks = await FactoryTasks(fixture.Server);
            Assert.Equal("Factory proposal", tasks[0].GetProperty("item").GetProperty("title").GetString());
        }

        /// <summary>#211 AC-5: without a factory github row (no <c>factory</c> key, or a row that is not github) a
        /// <c>factory#n</c> ref resolves from the develop dir's <c>backlog.md</c> as before, and job.py never runs for
        /// the factory.</summary>
        [Theory]
        [InlineData(null)]
        [InlineData("\"factory\":{\"merge\":\"local\"}")]
        [InlineData("\"factory\":{\"merge\":\"local\",\"backlog\":\"file\"}")]
        public async Task WithoutAFactoryGithubRow_TheFactoryFileIsRead(string? factoryRow)
        {
            (GithubFixture fixture, _, _) = FactoryFixture(factoryRow);
            using GithubFixture owned = fixture;
            using HttpClient client = await fixture.Start();

            JsonElement[] tasks = await FactoryTasks(fixture.Server);

            Assert.Equal("Stale seven", tasks[0].GetProperty("item").GetProperty("title").GetString());
            Assert.Equal(" ", tasks[0].GetProperty("item").GetProperty("mark").GetString());
            Assert.Equal("File only", tasks[1].GetProperty("item").GetProperty("title").GetString());
            Assert.Equal("h", tasks[1].GetProperty("item").GetProperty("mark").GetString());
            Assert.DoesNotContain(fixture.JobPy.Calls, call => call.Contains("--project=factory"));
        }
    }
}
