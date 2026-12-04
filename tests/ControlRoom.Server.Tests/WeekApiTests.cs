using System.Net;
using System.Text.Json;

namespace ControlRoom.Server.Tests;

/// <summary><c>GET /api/week</c> (#192) against a <see cref="FakeWeekRunner"/>: which runs happen in which order, the
/// query rules, the fixed error answers and the typed plan. No test starts Python or reads a real factory root;
/// "current" comes from the canned list, so no clock is needed.</summary>
public static class WeekApiTests
{
    internal const string Route = "/api/week";

    internal const string ListTwo =
        "[{\"week\":\"202648\",\"from\":\"2026-11-24\",\"to\":\"2026-11-30\",\"file\":\"202648_2026-11-24-2026-11-30.json\",\"current\":false},"
        + "{\"week\":\"202649\",\"from\":\"2026-12-01\",\"to\":\"2026-12-07\",\"file\":\"202649_2026-12-01-2026-12-07.json\",\"current\":true}]";

    internal const string ListNoCurrent =
        "[{\"week\":\"202648\",\"from\":\"2026-11-24\",\"to\":\"2026-11-30\",\"file\":\"202648_2026-11-24-2026-11-30.json\",\"current\":false}]";

    internal const string Plan =
        "{\"format\":1,\"week\":{\"from\":\"2026-12-01\",\"to\":\"2026-12-07\"},"
        + "\"goals\":[{\"title\":\"Ship week page\",\"status\":\"open\",\"note\":\"by Friday\"}],"
        + "\"tasks\":["
        + "{\"text\":\"Build it\",\"owner\":\"factory\",\"ref\":\"ControlRoom#192\",\"status\":\"running\",\"waitsFor\":[],\"item\":{\"title\":\"This week page\",\"mark\":\" \"}},"
        + "{\"text\":\"Review it\",\"owner\":\"you\",\"after\":\"ControlRoom#192\",\"done\":false,\"status\":\"blocked\",\"waitsFor\":[\"ControlRoom#192\"]}"
        + "],"
        + "\"releases\":[{\"project\":\"ControlRoom\",\"version\":\"0.9.0\",\"lastTag\":\"v0.8.0\",\"mergesSince\":3,\"status\":\"due\"},"
        + "{\"project\":\"Kessa\",\"lastTag\":null,\"mergesSince\":null,\"status\":\"missing\"}],"
        + "\"file\":\"202649_2026-12-01-2026-12-07.json\"}";

    internal static IReadOnlyList<string> ListArgs(string root)
    {
        return ["-B", Path.Combine(root, "factory", "tools", "job.py"), "week", "--list", "--json"];
    }

    internal static IReadOnlyList<string> PlanArgs(string root, string week)
    {
        return ["-B", Path.Combine(root, "factory", "tools", "job.py"), "week", "--json", "--week", week];
    }

    internal static async Task<(HttpStatusCode Status, string Body, HttpResponseMessage Response)> Get(
        ServerFactory factory, string path)
    {
        using HttpClient client = factory.CreateTokenClient();
        HttpResponseMessage response = await client.GetAsync(path);
        return (response.StatusCode, await response.Content.ReadAsStringAsync(), response);
    }

    /// <summary>AC-1: the current week, no current week, an empty list and the order of the runs.</summary>
    public sealed class Current
    {
        [Fact]
        public async Task NoQuery_RunsTheListThenThePlanOfTheCurrentWeek()
        {
            using TempFactoryRoot root = new();
            using ServerFactory factory = new(root.Path);
            factory.Week.List = new WeekRun(0, ListTwo);
            factory.Week.Plan = new WeekRun(0, Plan);

            (HttpStatusCode status, string body, HttpResponseMessage response) = await Get(factory, Route);
            using (response)
            {
                Assert.Equal(HttpStatusCode.OK, status);
                Assert.True(response.Headers.CacheControl?.NoStore);
                Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
            }

            Assert.Equal(2, factory.Week.Calls.Count);
            Assert.Equal(ListArgs(root.Path), factory.Week.Calls[0]);
            Assert.Equal(PlanArgs(root.Path, "202649"), factory.Week.Calls[1]);
            using JsonDocument json = JsonDocument.Parse(body);
            Assert.Equal(["weeks", "week", "plan"], json.RootElement.EnumerateObject().Select(p => p.Name));
            Assert.Equal("202649", json.RootElement.GetProperty("week").GetString());
            JsonElement first = json.RootElement.GetProperty("weeks")[0];
            Assert.Equal(["week", "from", "to", "current"], first.EnumerateObject().Select(p => p.Name));
            Assert.Equal("2026-11-24", first.GetProperty("from").GetString());
            Assert.False(first.GetProperty("current").GetBoolean());
            Assert.True(json.RootElement.GetProperty("weeks")[1].GetProperty("current").GetBoolean());
            Assert.Equal(JsonValueKind.Object, json.RootElement.GetProperty("plan").ValueKind);
        }

        [Fact]
        public async Task Head_IsAlso200NoStore()
        {
            using TempFactoryRoot root = new();
            using ServerFactory factory = new(root.Path);
            factory.Week.List = new WeekRun(0, ListTwo);
            factory.Week.Plan = new WeekRun(0, Plan);
            using HttpClient client = factory.CreateTokenClient();
            using HttpRequestMessage request = new(HttpMethod.Head, Route);

            using HttpResponseMessage response = await client.SendAsync(request);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore);
        }

        [Fact]
        public async Task NoCurrentEntry_RunsOnlyTheListAndAnswersNullWeekAndPlan()
        {
            using TempFactoryRoot root = new();
            using ServerFactory factory = new(root.Path);
            factory.Week.List = new WeekRun(0, ListNoCurrent);

            (HttpStatusCode status, string body, HttpResponseMessage response) = await Get(factory, Route);
            response.Dispose();

            Assert.Equal(HttpStatusCode.OK, status);
            Assert.Equal([ListArgs(root.Path)], factory.Week.Calls);
            Assert.Equal(
                "{\"weeks\":[{\"week\":\"202648\",\"from\":\"2026-11-24\",\"to\":\"2026-11-30\",\"current\":false}],"
                + "\"week\":null,\"plan\":null}",
                body);
        }

        [Fact]
        public async Task EmptyList_RunsOnlyTheListAndAnswersNullWeekAndPlan()
        {
            using TempFactoryRoot root = new();
            using ServerFactory factory = new(root.Path);
            factory.Week.List = new WeekRun(0, "[]\n");

            (HttpStatusCode status, string body, HttpResponseMessage response) = await Get(factory, Route);
            response.Dispose();

            Assert.Equal(HttpStatusCode.OK, status);
            Assert.Single(factory.Week.Calls);
            Assert.Equal("{\"weeks\":[],\"week\":null,\"plan\":null}", body);
        }
    }

    /// <summary>AC-2: the <c>week</c> query rules, checked before any run.</summary>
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
        public async Task BadQuery_Is400InvalidBeforeAnyRun(string query)
        {
            using TempFactoryRoot root = new();
            using ServerFactory factory = new(root.Path);
            factory.Week.List = new WeekRun(0, ListTwo);

            (HttpStatusCode status, string body, HttpResponseMessage response) = await Get(factory, Route + query);
            response.Dispose();

            Assert.Equal(HttpStatusCode.BadRequest, status);
            Assert.Equal("{\"error\":\"invalid\"}", body);
            Assert.Empty(factory.Week.Calls);
        }

        [Fact]
        public async Task ListedWeek_GetsExactlyThatValue()
        {
            using TempFactoryRoot root = new();
            using ServerFactory factory = new(root.Path);
            factory.Week.List = new WeekRun(0, ListTwo);
            factory.Week.Plan = new WeekRun(0, Plan);

            (HttpStatusCode status, string body, HttpResponseMessage response) =
                await Get(factory, Route + "?week=202648");
            response.Dispose();

            Assert.Equal(HttpStatusCode.OK, status);
            Assert.Equal([ListArgs(root.Path), PlanArgs(root.Path, "202648")], factory.Week.Calls);
            using JsonDocument json = JsonDocument.Parse(body);
            Assert.Equal("202648", json.RootElement.GetProperty("week").GetString());
        }

        [Fact]
        public async Task WellFormedWeekNotListed_Is404NoPlanWithoutThePlanRun()
        {
            using TempFactoryRoot root = new();
            using ServerFactory factory = new(root.Path);
            factory.Week.List = new WeekRun(0, ListTwo);
            factory.Week.Plan = new WeekRun(0, Plan);

            (HttpStatusCode status, string body, HttpResponseMessage response) =
                await Get(factory, Route + "?week=202601");
            response.Dispose();

            Assert.Equal(HttpStatusCode.NotFound, status);
            Assert.Equal("{\"error\":\"no_plan\"}", body);
            Assert.Equal([ListArgs(root.Path)], factory.Week.Calls);
        }
    }

    /// <summary>AC-3: every failed run or unexpected output is the one fixed <c>week_failed</c> answer.</summary>
    public sealed class Failures
    {
        private const string Failed = "{\"error\":\"week_failed\"}";

        [Fact]
        public async Task RunnerThrows_Is502WithTheFixedText()
        {
            using TempFactoryRoot root = new();
            using ServerFactory factory = new(root.Path);
            factory.Week.Throw = true;

            await AssertFailed(factory);
            Assert.Single(factory.Week.Calls);
            Assert.DoesNotContain(factory.Logs.Lines, line => line.Contains("secret", StringComparison.Ordinal));
        }

        [Fact]
        public async Task RunnerCouldNotRun_Is502()
        {
            using TempFactoryRoot root = new();
            using ServerFactory factory = new(root.Path);
            factory.Week.List = null;

            await AssertFailed(factory);
        }

        [Theory]
        [InlineData(1, "[]")]
        [InlineData(0, "not json")]
        [InlineData(0, "")]
        [InlineData(0, "{}")]
        [InlineData(0, "[{\"week\":\"2026-1\",\"from\":\"2026-12-01\",\"to\":\"2026-12-07\",\"current\":true}]")]
        [InlineData(0, "[{\"week\":\"202649\",\"from\":\"2026-12-01\",\"to\":\"2026-12-07\",\"current\":\"yes\"}]")]
        [InlineData(0, "[{\"week\":\"202649\",\"from\":\"Dec 1\",\"to\":\"2026-12-07\",\"current\":true}]")]
        public async Task BadListRun_Is502(int exitCode, string output)
        {
            using TempFactoryRoot root = new();
            using ServerFactory factory = new(root.Path);
            factory.Week.List = new WeekRun(exitCode, output);
            factory.Week.Plan = new WeekRun(0, Plan);

            await AssertFailed(factory);
            Assert.Single(factory.Week.Calls);
        }

        [Theory]
        [InlineData(1, Plan)]
        [InlineData(0, "not json")]
        [InlineData(0, "[]")]
        [InlineData(0, "{\"week\":{\"from\":\"2026-12-01\",\"to\":\"2026-12-07\"},\"file\":\"f\",\"goals\":[],\"tasks\":[]}")]
        [InlineData(0, "{\"week\":{\"from\":\"2026-12-01\",\"to\":\"2026-12-07\"},\"file\":\"f\",\"goals\":[{\"title\":\"t\",\"note\":\"n\"}],\"tasks\":[],\"releases\":[]}")]
        public async Task BadPlanRun_Is502(int exitCode, string output)
        {
            using TempFactoryRoot root = new();
            using ServerFactory factory = new(root.Path);
            factory.Week.List = new WeekRun(0, ListTwo);
            factory.Week.Plan = new WeekRun(exitCode, output);

            await AssertFailed(factory);
            Assert.Equal(2, factory.Week.Calls.Count);
        }

        private static async Task AssertFailed(ServerFactory factory)
        {
            (HttpStatusCode status, string body, HttpResponseMessage response) = await Get(factory, Route);
            response.Dispose();
            Assert.Equal(HttpStatusCode.BadGateway, status);
            Assert.Equal(Failed, body);
        }
    }

    /// <summary>AC-4: only the documented fields, and an owner, status or ref outside job.py's sets fails it all.</summary>
    public sealed class Shape
    {
        [Fact]
        public async Task Plan_HasOnlyTheDocumentedFields()
        {
            using TempFactoryRoot root = new();
            using ServerFactory factory = new(root.Path);
            factory.Week.List = new WeekRun(0, ListTwo);
            factory.Week.Plan = new WeekRun(0, Plan.Replace(
                "\"format\":1,", "\"format\":1,\"extra\":{\"x\":1},", StringComparison.Ordinal).Replace(
                "\"status\":\"running\",", "\"status\":\"running\",\"secret\":\"s\",", StringComparison.Ordinal));

            (HttpStatusCode status, string body, HttpResponseMessage response) = await Get(factory, Route);
            response.Dispose();

            Assert.Equal(HttpStatusCode.OK, status);
            using JsonDocument json = JsonDocument.Parse(body);
            JsonElement plan = json.RootElement.GetProperty("plan");
            Assert.Equal(["week", "file", "goals", "tasks", "releases"], Names(plan));
            Assert.Equal(["from", "to"], Names(plan.GetProperty("week")));
            Assert.Equal("202649_2026-12-01-2026-12-07.json", plan.GetProperty("file").GetString());
            Assert.Equal(["title", "status", "note"], Names(plan.GetProperty("goals")[0]));
            JsonElement build = plan.GetProperty("tasks")[0];
            Assert.Equal(["text", "owner", "ref", "status", "waitsFor", "item"], Names(build));
            Assert.Equal(["title", "mark"], Names(build.GetProperty("item")));
            Assert.Equal(" ", build.GetProperty("item").GetProperty("mark").GetString());
            JsonElement review = plan.GetProperty("tasks")[1];
            Assert.Equal(["text", "owner", "after", "status", "waitsFor"], Names(review));
            Assert.Equal("ControlRoom#192", review.GetProperty("waitsFor")[0].GetString());
            JsonElement release = plan.GetProperty("releases")[0];
            Assert.Equal(["project", "version", "lastTag", "mergesSince", "status"], Names(release));
            Assert.Equal(3, release.GetProperty("mergesSince").GetInt32());
            JsonElement missing = plan.GetProperty("releases")[1];
            Assert.Equal(["project", "lastTag", "mergesSince", "status"], Names(missing));
            Assert.Equal(JsonValueKind.Null, missing.GetProperty("lastTag").ValueKind);
            Assert.Equal(JsonValueKind.Null, missing.GetProperty("mergesSince").ValueKind);
            Assert.DoesNotContain("secret", body, StringComparison.Ordinal);
            Assert.DoesNotContain("format", body, StringComparison.Ordinal);
            Assert.DoesNotContain("\"done\"", body, StringComparison.Ordinal);
        }

        [Theory]
        [InlineData("\"owner\":\"factory\"", "\"owner\":\"robot\"")]
        [InlineData("\"status\":\"running\"", "\"status\":\"stuck\"")]
        [InlineData("\"status\":\"open\",\"note\"", "\"status\":\"maybe\",\"note\"")]
        [InlineData("\"status\":\"due\"", "\"status\":\"soon\"")]
        [InlineData("\"ref\":\"ControlRoom#192\"", "\"ref\":\"../etc#1\"")]
        [InlineData("\"ref\":\"ControlRoom#192\"", "\"ref\":\"#192\"")]
        [InlineData("\"after\":\"ControlRoom#192\"", "\"after\":\"ControlRoom#1234567\"")]
        [InlineData("\"waitsFor\":[\"ControlRoom#192\"]", "\"waitsFor\":[\"ControlRoom 192\"]")]
        [InlineData("\"mergesSince\":3", "\"mergesSince\":-1")]
        [InlineData("\"version\":\"0.9.0\"", "\"version\":\"v0.9\"")]
        public async Task OutsideTheDocumentedSets_Is502(string from, string to)
        {
            using TempFactoryRoot root = new();
            using ServerFactory factory = new(root.Path);
            factory.Week.List = new WeekRun(0, ListTwo);
            Assert.Contains(from, Plan, StringComparison.Ordinal);
            factory.Week.Plan = new WeekRun(0, Plan.Replace(from, to, StringComparison.Ordinal));

            (HttpStatusCode status, string body, HttpResponseMessage response) = await Get(factory, Route);
            response.Dispose();

            Assert.Equal(HttpStatusCode.BadGateway, status);
            Assert.Equal("{\"error\":\"week_failed\"}", body);
        }

        private static string[] Names(JsonElement element)
        {
            return [.. element.EnumerateObject().Select(p => p.Name)];
        }
    }

    /// <summary>AC-5: the token gate and the Host check come before any run.</summary>
    public sealed class Gates
    {
        [Fact]
        public async Task WithoutTheToken_Is401AndNothingRuns()
        {
            using TempFactoryRoot root = new();
            using ServerFactory factory = new(root.Path);
            using HttpClient client = factory.CreateClient();

            using HttpResponseMessage response = await client.GetAsync(Route);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Empty(factory.Week.Calls);
        }

        [Fact]
        public async Task BadHost_Is421AndNothingRuns()
        {
            using TempFactoryRoot root = new();
            using ServerFactory factory = new(root.Path);
            using HttpClient client = factory.CreateTokenClient();
            using HttpRequestMessage request = new(HttpMethod.Get, Route);
            request.Headers.Host = "evil.example:8100";

            using HttpResponseMessage response = await client.SendAsync(request);

            Assert.Equal(HttpStatusCode.MisdirectedRequest, response.StatusCode);
            Assert.Equal("{\"error\":\"bad_host\"}", await response.Content.ReadAsStringAsync());
            Assert.Empty(factory.Week.Calls);
        }

        [Fact]
        public async Task Post_IsRefusedAndNothingRuns()
        {
            using TempFactoryRoot root = new();
            using ServerFactory factory = new(root.Path);
            using HttpClient client = factory.CreateTokenClient();

            using HttpResponseMessage response = await client.PostAsync(Route, new StringContent("{}"));

            Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
            Assert.Empty(factory.Week.Calls);
        }
    }
}
