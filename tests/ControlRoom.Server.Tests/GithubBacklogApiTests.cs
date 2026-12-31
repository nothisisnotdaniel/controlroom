using System.Net;
using System.Text;
using System.Text.Json;

namespace ControlRoom.Server.Tests;

/// <summary>A project with a <c>"backlog": "github"</c> row (#193) through the whole app, with RoomKit's job.py runner
/// faked (<see cref="FakeJobPy"/>) and the clock faked (<see cref="FakeTime"/>): what <c>/api/backlogs</c>,
/// <c>/api/changes</c>, the writes, <c>/api/week</c>, <c>/api/board</c>, <c>/api/releases</c> and <c>/api/story</c>
/// show, when job.py runs, and that file projects and the factory never run it. No test starts Python or
/// <c>gh</c>.</summary>
public static class GithubBacklogApiTests
{
    private const string ChangeRoute = "/api/backlog/change";

    /// <summary>The routes that must only read the watcher's memory.</summary>
    private static readonly string[] ReadRoutes =
        ["/api/backlogs", "/api/changes", "/api/week", "/api/board", "/api/releases"];

    private static string Joined(IReadOnlyList<string> arguments)
    {
        return string.Join(' ', arguments);
    }

    private static StringContent Json(object body)
    {
        return new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
    }

    private static async Task<(HttpStatusCode Status, JsonElement Body)> Post(HttpClient client, object body)
    {
        using HttpResponseMessage response = await client.PostAsync(ChangeRoute, Json(body));
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return (response.StatusCode, json.RootElement.Clone());
    }

    private static string[] Titles(JsonElement entry, string group)
    {
        return [.. entry.GetProperty(group).EnumerateArray().Select(item => item.GetProperty("title").GetString()!)];
    }

    /// <summary>AC-1, AC-2: the entry comes from <c>backlog show</c>, never from the stale <c>backlog.md</c>; a failed
    /// or unfinished read is a fixed reason.</summary>
    public sealed class Reads
    {
        [Fact]
        public async Task Backlogs_ListTheGithubItemsStopLineAndCategories_NotTheStaleFile()
        {
            using GithubFixture fixture = new();
            using HttpClient client = await fixture.Start();

            JsonElement entry = await GithubFixture.Entry(client, GithubFixture.Project);

            Assert.True(entry.GetProperty("readable").GetBoolean());
            Assert.Equal(1, entry.GetProperty("stopLine").GetInt32());
            string text = entry.GetRawText();
            Assert.Contains("First open", text, StringComparison.Ordinal);
            Assert.Contains("Second open", text, StringComparison.Ordinal);
            Assert.Contains("Hand task", text, StringComparison.Ordinal);
            Assert.Contains("Proposal", text, StringComparison.Ordinal);
            Assert.Contains("Done thing", text, StringComparison.Ordinal);
            Assert.DoesNotContain("Stale file item", text, StringComparison.Ordinal);
            Assert.DoesNotContain("Stale task", text, StringComparison.Ordinal);
            Assert.Contains("\"category\":\"bug\"", text, StringComparison.Ordinal);
            Assert.Contains("\"category\":\"feature\"", text, StringComparison.Ordinal);
            Assert.Equal(GithubFixture.ShowArguments(GithubFixture.Project), Assert.Single(fixture.JobPy.Calls));

            JsonElement plain = await GithubFixture.Entry(client, GithubFixture.FileProject);
            Assert.Contains("Plain item", plain.GetRawText(), StringComparison.Ordinal);
        }

        public static TheoryData<string> Failures()
        {
            return ["exit", "timeout", "json"];
        }

        [Theory]
        [MemberData(nameof(Failures))]
        public async Task AFailedRead_IsUnreadableWithTheGithubFailedReason(string failure)
        {
            using GithubFixture fixture = new();
            fixture.ShowFails = failure switch
            {
                "exit" => new JobPyResult(1, "", "gh: not logged in\n", false),
                "timeout" => JobPyResult.Timeout,
                _ => new JobPyResult(0, "{not json", "", false),
            };
            using HttpClient client = await fixture.Start();

            JsonElement entry = await GithubFixture.Entry(client, GithubFixture.Project);

            Assert.False(entry.GetProperty("readable").GetBoolean());
            Assert.Equal("github_failed", entry.GetProperty("reason").GetString());
            Assert.DoesNotContain("Stale file item", entry.GetRawText(), StringComparison.Ordinal);
            Assert.Equal(GithubReadState.Failed, fixture.Reader.State(GithubFixture.Project).State);
        }

        [Fact]
        public async Task BeforeTheFirstRead_TheReasonIsLoading()
        {
            using GithubFixture fixture = new();
            fixture.JobPy.Hold();
            using HttpClient client = fixture.Server.CreateTokenClient();

            JsonElement entry = await GithubFixture.Entry(client, GithubFixture.Project);

            Assert.False(entry.GetProperty("readable").GetBoolean());
            Assert.Equal("loading", entry.GetProperty("reason").GetString());
            Assert.DoesNotContain("Stale file item", entry.GetRawText(), StringComparison.Ordinal);
        }
    }

    /// <summary>AC-3, AC-4, AC-10: one read per GitHub project at start, then one per <c>CACHE_AGE</c> of fake time;
    /// requests never start one, and file projects never run job.py.</summary>
    public sealed class Schedule
    {
        [Fact]
        public async Task Requests_StartNoRead()
        {
            using GithubFixture fixture = new();
            using HttpClient client = await fixture.Start();

            foreach (string route in ReadRoutes)
            {
                using HttpResponseMessage response = await client.GetAsync(route);
            }

            using HttpResponseMessage story = await client.GetAsync("/api/story?project=Plain&number=1");
            Assert.Equal(1, fixture.JobPy.ShowCount);
            Assert.Single(fixture.JobPy.Calls);
        }

        [Fact]
        public async Task AfterTheCacheAge_ANewItemShowsAndChangesChange()
        {
            using GithubFixture fixture = new();
            using HttpClient client = await fixture.Start();
            string before = await client.GetStringAsync("/api/changes");
            string version = fixture.Reader.State(GithubFixture.Project).Version!;
            fixture.Items = [.. fixture.Items, new GithubItem(6, " ", "Brand new")];

            fixture.Server.Time.Advance(GithubFixture.CacheAge - TimeSpan.FromSeconds(1));
            Assert.Equal(1, fixture.JobPy.ShowCount);
            fixture.Server.Time.Advance(TimeSpan.FromSeconds(1));
            await GithubFixture.WaitUntil(() => fixture.Reader.State(GithubFixture.Project).Version != version);

            Assert.Equal(2, fixture.JobPy.ShowCount);
            Assert.NotEqual(before, await client.GetStringAsync("/api/changes"));
            JsonElement entry = await GithubFixture.Entry(client, GithubFixture.Project);
            Assert.Contains("Brand new", entry.GetRawText(), StringComparison.Ordinal);
            Assert.Equal(2, fixture.JobPy.ShowCount);
        }

        [Fact]
        public async Task FileProjectsAndTheFactory_NeverRunJobPy()
        {
            using TempFactoryRoot root = new();
            root.AddProject(GithubFixture.FileProject, GithubFixture.FileBacklog);
            using ServerFactory factory = new(root.Path);
            using HttpClient client = factory.CreateTokenClient();

            foreach (string route in ReadRoutes)
            {
                using HttpResponseMessage response = await client.GetAsync(route);
            }

            JsonElement plain = await GithubFixture.Entry(client, GithubFixture.FileProject);
            factory.Time.Advance(GithubFixture.CacheAge);
            using HttpResponseMessage again = await client.GetAsync("/api/backlogs");

            Assert.True(plain.GetProperty("readable").GetBoolean());
            Assert.Empty(factory.JobPy.Calls);
        }

        [Fact]
        public async Task WithAGithubRow_OnlyThatProjectIsEverRead()
        {
            using GithubFixture fixture = new();
            using HttpClient client = await fixture.Start();
            fixture.Server.Time.Advance(GithubFixture.CacheAge);
            await fixture.JobPy.WaitForCalls(2);

            Assert.All(fixture.JobPy.Calls, call =>
                Assert.Equal(GithubFixture.ShowArguments(GithubFixture.Project), call));
            Assert.DoesNotContain(fixture.JobPy.Calls,
                call => call.Contains("--project=factory") || call.Contains("--project=Plain"));
        }
    }

    /// <summary>AC-5, AC-6; #669 AC-2 to AC-5: order, stop line and item writes run job.py with fixed arguments (a story
    /// on stdin), then a re-read; refusals run nothing; the project's files and repo are never touched.</summary>
    public sealed class Writes
    {
        // Rows of Open(): #1 0, stop 1, #2 2, #3 3, #4 4.
        public static TheoryData<string, string> Moves()
        {
            return new TheoryData<string, string>
            {
                { "{\"action\":\"top\",\"line\":3}", "backlog move --project=Gh 3 --top" },
                { "{\"action\":\"place\",\"line\":4,\"target\":3,\"where\":\"before\"}", "backlog move --project=Gh 4 --before 3" },
                { "{\"action\":\"place\",\"line\":2,\"target\":3,\"where\":\"after\"}", "backlog move --project=Gh 2 --before 4" },
                { "{\"action\":\"place\",\"line\":2,\"target\":4,\"where\":\"after\"}", "backlog move --project=Gh 2 --bottom" },
                { "{\"action\":\"stop_move\",\"line\":1,\"target\":3,\"where\":\"after\"}", "backlog stop --project=Gh --after 3" },
                { "{\"action\":\"stop_move\",\"line\":1,\"target\":4,\"where\":\"before\"}", "backlog stop --project=Gh --before 4" },
                { "{\"action\":\"stop_remove\",\"line\":1}", "unstop --project=Gh" },
            };
        }

        [Theory]
        [MemberData(nameof(Moves))]
        public async Task AMove_RunsJobPyAndAnswersTheReReadVersion(string fields, string expected)
        {
            await AssertWrite(Open(new GithubFixture(Git)), fields, expected);
        }

        [Fact]
        public async Task StopAdd_RunsBacklogStopAfterTheItem()
        {
            GithubFixture fixture = Open(new GithubFixture(Git));
            fixture.Stop = null;
            // Rows without a stop line: #1 0, #2 1, #3 2, #4 3.
            await AssertWrite(fixture, "{\"action\":\"stop_add\",\"line\":1}", "backlog stop --project=Gh --after 2");
        }

        [Fact]
        public async Task AStaleVersion_Is409ChangedAndRunsNothing()
        {
            using GithubFixture fixture = new(Git);
            using HttpClient client = await fixture.Start();
            string files = State(fixture.ProjectPath);

            (HttpStatusCode status, JsonElement body) = await Post(client,
                new { project = GithubFixture.Project, version = new string('0', 64), action = "top", line = 3 });

            Assert.Equal(HttpStatusCode.Conflict, status);
            Assert.Equal("changed", body.GetProperty("error").GetString());
            Assert.Single(fixture.JobPy.Calls);
            Assert.Equal(files, State(fixture.ProjectPath));
        }

        // Rows of Items(): #1 [ ] 0, #2 [?] 1, #3 [h] 2, #4 [ ] 3 (no stop line), each with the story "Story N".
        public static TheoryData<string, string[], string?> ItemWrites()
        {
            return new TheoryData<string, string[], string?>
            {
                { "{\"action\":\"approve\",\"line\":1}", ["backlog", "approve", "--project=Gh", "2"], null },
                { "{\"action\":\"done\",\"line\":2}", ["backlog", "done", "--project=Gh", "3"], null },
                { "{\"action\":\"drop\",\"line\":3}", ["backlog", "drop", "--project=Gh", "4"], null },
                { "{\"action\":\"drop\",\"line\":1}", ["backlog", "drop", "--project=Gh", "2"], null },
                { "{\"action\":\"drop\",\"line\":2}", ["backlog", "drop", "--project=Gh", "3"], null },
                {
                    "{\"action\":\"title\",\"line\":0,\"title\":\"Renamed item\"}",
                    ["backlog", "title", "--project=Gh", "1", "--", "Renamed item"], null
                },
                {
                    "{\"action\":\"note\",\"line\":0,\"storyVersion\":\"" + StoryVersion(1) + "\",\"note\":\"A short note\"}",
                    ["backlog", "note", "--project=Gh", "1", "--", "A short note"], null
                },
                {
                    "{\"action\":\"category\",\"line\":0,\"storyVersion\":\"" + StoryVersion(1) + "\",\"category\":\"bug\"}",
                    ["category", "--project=Gh", "1", "bug"], null
                },
                {
                    "{\"action\":\"capture\",\"text\":\"An idea for later\"}",
                    ["backlog", "capture", "--project=Gh", "--title=An idea for later", "--text=An idea for later",
                        "--note=Draft from ControlRoom"], null
                },
                {
                    "{\"action\":\"story\",\"line\":0,\"storyVersion\":\"" + StoryVersion(1) + "\",\"markdown\":\"# New story\\n\\nText\\n\"}",
                    ["backlog", "story", "--project=Gh", "--expect-story=" + StoryVersion(1), "1"], "# New story\n\nText\n"
                },
            };
        }

        /// <summary>AC-2, AC-3: each item write runs exactly one job.py write with fixed arguments (request text only
        /// after <c>--</c> or as <c>--opt=value</c>, a story on stdin), then a re-read, and leaves the project alone.
        /// </summary>
        [Theory]
        [MemberData(nameof(ItemWrites))]
        public async Task AnItemWrite_RunsJobPyAndAnswersTheReReadVersion(string fields, string[] expected, string? input)
        {
            await AssertWrite(Items(new GithubFixture(Git)), fields, expected, input);
        }

        [Theory]
        [InlineData("top", "--top")]
        [InlineData("bottom", null)]
        public async Task AddWithACategory_RunsJobPyAddWithTheItemAsJson(string where, string? top)
        {
            GithubFixture fixture = Items(new GithubFixture(Git));
            string fields = "{\"action\":\"add\",\"where\":\"" + where
                + "\",\"title\":\"New thing\",\"what\":\"Do it\",\"why\":\"Because\",\"category\":\"ux\"}";
            string[] expected = top is null ? ["add", "--project=Gh", "--"] : ["add", "--project=Gh", top, "--"];

            IReadOnlyList<string> write = await AssertWrite(fixture, fields, null, null);

            Assert.Equal(expected, write.Take(expected.Length));
            using JsonDocument item = JsonDocument.Parse(Assert.Single(write.Skip(expected.Length)));
            Assert.Equal("New thing", item.RootElement.GetProperty("title").GetString());
            Assert.Equal("ux", item.RootElement.GetProperty("category").GetString());
            Assert.Equal("Do it", item.RootElement.GetProperty("what").GetString());
            Assert.Equal("Because", item.RootElement.GetProperty("why").GetString());
        }

        /// <summary>AC-4: an add without a category on a GitHub backlog is refused before job.py runs.</summary>
        [Fact]
        public async Task AddWithoutACategory_Is409RefusedAndRunsNothing()
        {
            (HttpStatusCode status, JsonElement body, GithubFixture fixture, string files) = await Refuse(
                Items(new GithubFixture(Git)),
                "{\"action\":\"add\",\"where\":\"top\",\"title\":\"T\",\"what\":\"W\",\"why\":\"Y\"}");
            using (fixture)
            {
                Assert.Equal(HttpStatusCode.Conflict, status);
                Assert.Equal("refused", body.GetProperty("error").GetString());
                Assert.Single(fixture.JobPy.Calls);
                Assert.Equal(files, State(fixture.ProjectPath));
            }
        }

        /// <summary>#236: a <c>[h]</c> item can be dropped (<see cref="ItemWrites"/>) but still not approved.</summary>
        [Fact]
        public async Task ApproveOfAHandItem_Is400InvalidAndRunsNothing()
        {
            (HttpStatusCode status, JsonElement body, GithubFixture fixture, string files) =
                await Refuse(Items(new GithubFixture(Git)), "{\"action\":\"approve\",\"line\":2}");
            using (fixture)
            {
                Assert.Equal(HttpStatusCode.BadRequest, status);
                Assert.Equal("invalid", body.GetProperty("error").GetString());
                Assert.All(fixture.JobPy.Calls, call => Assert.True(FakeJobPy.IsShow(call)));
                Assert.Equal(files, State(fixture.ProjectPath));
            }
        }

        /// <summary>AC-4: dropping an item another open item waits on is <c>waited_on</c>, naming the waiting item.
        /// </summary>
        [Fact]
        public async Task DropOfAWaitedOnItem_Is409WaitedOnAndRunsNothing()
        {
            GithubFixture setup = Items(new GithubFixture(Git));
            setup.Items[3] = setup.Items[3] with { After = "#1" };
            (HttpStatusCode status, JsonElement body, GithubFixture fixture, string files) =
                await Refuse(setup, "{\"action\":\"drop\",\"line\":0}");
            using (fixture)
            {
                Assert.Equal(HttpStatusCode.Conflict, status);
                Assert.Equal("waited_on", body.GetProperty("error").GetString());
                Assert.Equal([4], body.GetProperty("waiting").EnumerateArray().Select(value => value.GetInt32()));
                Assert.Single(fixture.JobPy.Calls);
                Assert.Equal(files, State(fixture.ProjectPath));
            }
        }

        public static TheoryData<string> StaleStoryWrites()
        {
            string stale = new('0', 64);
            return
            [
                "{\"action\":\"story\",\"line\":0,\"storyVersion\":\"" + stale + "\",\"markdown\":\"# X\\n\"}",
                "{\"action\":\"note\",\"line\":0,\"storyVersion\":\"" + stale + "\",\"note\":\"N\"}",
                "{\"action\":\"category\",\"line\":0,\"storyVersion\":\"" + stale + "\",\"category\":\"bug\"}",
            ];
        }

        /// <summary>AC-4: a story, note or category change against a stale story version runs nothing.</summary>
        [Theory]
        [MemberData(nameof(StaleStoryWrites))]
        public async Task AStaleStoryVersion_Is409ChangedAndRunsNothing(string fields)
        {
            (HttpStatusCode status, JsonElement body, GithubFixture fixture, string files) =
                await Refuse(Items(new GithubFixture(Git)), fields);
            using (fixture)
            {
                Assert.Equal(HttpStatusCode.Conflict, status);
                Assert.Equal("changed", body.GetProperty("error").GetString());
                Assert.Single(fixture.JobPy.Calls);
                Assert.Equal(files, State(fixture.ProjectPath));
            }
        }

        /// <summary>AC-5: job.py's exit 1 is <c>refused</c> with its cleaned last stderr line; exit 6 is
        /// <c>changed</c>. The write ran once and the project is untouched.</summary>
        [Theory]
        [InlineData(1, "refused")]
        [InlineData(6, "changed")]
        public async Task AFailedWrite_MapsJobPysExitCode(int exit, string error)
        {
            GithubFixture setup = Items(new GithubFixture(Git));
            setup.WriteAnswer = new JobPyResult(exit, "", "first line\nitem #2 is not\u0007 a proposal\n", false);
            (HttpStatusCode status, JsonElement body, GithubFixture fixture, string files) =
                await Refuse(setup, "{\"action\":\"approve\",\"line\":1}");
            using (fixture)
            {
                Assert.Equal(HttpStatusCode.Conflict, status);
                Assert.Equal(error, body.GetProperty("error").GetString());
                if (exit == 1)
                {
                    Assert.Equal("item #2 is not a proposal", body.GetProperty("message").GetString());
                }

                Assert.Equal(["backlog", "approve", "--project=Gh", "2"],
                    Assert.Single(fixture.JobPy.Calls, call => !FakeJobPy.IsShow(call)));
                Assert.Equal(files, State(fixture.ProjectPath));
            }
        }

        /// <summary>Starts the fixture, posts one change and returns the answer with the project's state before it.
        /// The caller disposes the fixture.</summary>
        private static async Task<(HttpStatusCode Status, JsonElement Body, GithubFixture Fixture, string Files)> Refuse(
            GithubFixture fixture, string fields)
        {
            HttpClient client = await fixture.Start();
            string files = State(fixture.ProjectPath);
            using HttpResponseMessage response = await client.PostAsync(
                ChangeRoute, new StringContent(Body(fixture, fields), Encoding.UTF8, "application/json"));
            using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            client.Dispose();
            return (response.StatusCode, json.RootElement.Clone(), fixture, files);
        }

        /// <summary>The SHA-256 of an item's story text "Story N", as RoomKit's <c>storyVersion</c>.</summary>
        private static string StoryVersion(int number)
        {
            return Convert.ToHexStringLower(
                System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes("Story " + number)));
        }

        /// <summary>One item of each writable mark, each with a story, and no stop line.</summary>
        private static GithubFixture Items(GithubFixture fixture)
        {
            fixture.Stop = null;
            fixture.Items =
            [
                new(1, " ", "One", Story: "Story 1"),
                new(2, "?", "Two", Story: "Story 2"),
                new(3, "h", "Three", Story: "Story 3"),
                new(4, " ", "Four", Story: "Story 4"),
            ];
            return fixture;
        }

        private static async Task AssertWrite(GithubFixture fixture, string fields, string expected)
        {
            IReadOnlyList<string> write = await AssertWrite(fixture, fields, null, null);
            Assert.Equal(expected, Joined(write));
        }

        /// <summary>Posts one write and checks the answer: <c>200</c> with the re-read's version, the runs show, write,
        /// show, the write's input and the project's files and git state unchanged. Returns the write's arguments
        /// (checked against <paramref name="expected"/> when given).</summary>
        private static async Task<IReadOnlyList<string>> AssertWrite(GithubFixture fixture, string fields,
            string[]? expected, string? input)
        {
            using (fixture)
            {
                using HttpClient client = await fixture.Start();
                string files = State(fixture.ProjectPath);
                string version = fixture.Reader.State(GithubFixture.Project).Version!;
                fixture.JobPy.Respond = arguments =>
                {
                    if (!FakeJobPy.IsShow(arguments))
                    {
                        fixture.Items = [.. fixture.Items, new GithubItem(7, " ", "Written")];
                        return fixture.WriteAnswer;
                    }

                    return new JobPyResult(0, fixture.ShowJson(arguments.Contains("--stories")), "", false);
                };

                using HttpResponseMessage response = await client.PostAsync(
                    ChangeRoute, new StringContent(Body(fixture, fields), Encoding.UTF8, "application/json"));
                string text = await response.Content.ReadAsStringAsync();

                Assert.True(response.StatusCode == HttpStatusCode.OK, text);
                using JsonDocument json = JsonDocument.Parse(text);
                string answered = json.RootElement.GetProperty("version").GetString()!;
                Assert.NotEqual(version, answered);
                Assert.Equal(fixture.Reader.State(GithubFixture.Project).Version, answered);
                IReadOnlyList<IReadOnlyList<string>> calls = fixture.JobPy.Calls;
                IReadOnlyList<string> write = Assert.Single(calls, call => !FakeJobPy.IsShow(call));
                int at = calls.ToList().FindIndex(call => !FakeJobPy.IsShow(call));
                if (expected is not null)
                {
                    Assert.Equal(expected, write);
                }

                Assert.Equal([true, false, true], calls.Select(FakeJobPy.IsShow));
                Assert.Equal(input, fixture.JobPy.Inputs[at]);
                Assert.DoesNotContain("github_backlog", text, StringComparison.Ordinal);

                Assert.Equal(files, State(fixture.ProjectPath));
                return write;
            }
        }

        /// <summary>Four open items (a move or stop target must be an open item), the stop line after #1.</summary>
        private static GithubFixture Open(GithubFixture fixture)
        {
            fixture.Items =
            [
                new(1, " ", "One"),
                new(2, " ", "Two"),
                new(3, " ", "Three"),
                new(4, " ", "Four"),
            ];
            return fixture;
        }

        private static string Body(GithubFixture fixture, string fields)
        {
            string version = fixture.Reader.State(GithubFixture.Project).Version!;
            return "{\"project\":\"" + GithubFixture.Project + "\",\"version\":\"" + version + "\"," + fields[1..];
        }

        private static void Git(TempFactoryRoot root)
        {
            TempFactoryRoot.InitGit(Path.Combine(root.Path, GithubFixture.Project), "develop");
        }

        /// <summary>The project's files with their bytes, HEAD, the refs and the status.</summary>
        private static string State(string folder)
        {
            StringBuilder state = new();
            foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories)
                .Where(file => !file.Contains(Path.DirectorySeparatorChar + ".git" + Path.DirectorySeparatorChar,
                    StringComparison.Ordinal))
                .Order(StringComparer.Ordinal))
            {
                state.Append(Path.GetRelativePath(folder, file)).Append(' ')
                    .Append(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(file))))
                    .Append('\n');
            }

            return state.Append(TempFactoryRoot.Git(folder, "rev-parse", "HEAD")).Append('|')
                .Append(TempFactoryRoot.Git(folder, "for-each-ref", "--format=%(refname) %(objectname)")).Append('|')
                .Append(TempFactoryRoot.Git(folder, "status", "--porcelain", "--untracked-files=all")).ToString();
        }
    }

    /// <summary>AC-8, AC-9: the board's <c>[h]</c> tasks and the release category come from the GitHub backlog; a
    /// GitHub story is the fixed 404.</summary>
    public sealed class BoardReleasesStory
    {
        [Fact]
        public async Task Board_ListsTheGithubHandTasks_NotTheStaleFile()
        {
            using GithubFixture fixture = new();
            using HttpClient client = await fixture.Start();

            using JsonDocument json = JsonDocument.Parse(await client.GetStringAsync("/api/board"));
            JsonElement[] tasks = [.. json.RootElement.GetProperty("tasks").EnumerateArray()];

            JsonElement hand = Assert.Single(tasks, task => task.GetProperty("project").GetString() == GithubFixture.Project);
            Assert.Equal(3, hand.GetProperty("number").GetInt32());
            Assert.Equal("Hand task", hand.GetProperty("title").GetString());
            Assert.Contains(tasks, task => task.GetProperty("title").GetString() == "Plain task");
            Assert.DoesNotContain(tasks, task => task.GetProperty("title").GetString() == "Stale task");
        }

        [Fact]
        public async Task Board_ALoadingBacklogAddsNoTasks()
        {
            using GithubFixture fixture = new();
            fixture.JobPy.Hold();
            using HttpClient client = fixture.Server.CreateTokenClient();

            using JsonDocument json = JsonDocument.Parse(await client.GetStringAsync("/api/board"));

            Assert.DoesNotContain(json.RootElement.GetProperty("tasks").EnumerateArray(),
                task => task.GetProperty("project").GetString() == GithubFixture.Project);
        }

        [Theory]
        [InlineData(2, "patch")]
        [InlineData(1, "minor")]
        public async Task Releases_TakeTheCategoryFromTheGithubItem(int number, string bump)
        {
            using GithubFixture fixture = new(root => Released(root, number));
            using HttpClient client = await fixture.Start();

            Assert.Equal(bump, await Bump(client));
        }

        /// <summary>AC-8: every fix-like category job.py knows (its <c>CATEGORIES</c> minus <c>feature</c>; job.py has
        /// no category named <c>fix</c>) gives a patch bump.</summary>
        [Theory]
        [InlineData("bug")]
        [InlineData("security")]
        [InlineData("ux")]
        [InlineData("ui")]
        [InlineData("tidy-up")]
        [InlineData("test")]
        [InlineData("ci")]
        [InlineData("docs")]
        public async Task Releases_AFixItemGivesPatch(string category)
        {
            using GithubFixture fixture = new(root => Released(root, 2));
            fixture.Items = [new(1, " ", "First open"), new(2, " ", "A fix", Category: category)];
            using HttpClient client = await fixture.Start();

            Assert.Equal("patch", await Bump(client));
        }

        [Fact]
        public async Task Releases_ALoadingBacklogCountsAsUnknown()
        {
            using GithubFixture fixture = new(root => Released(root, 2));
            fixture.JobPy.Hold();
            using HttpClient client = fixture.Server.CreateTokenClient();

            Assert.Equal("minor", await Bump(client));
        }

        [Fact]
        public async Task Story_OfAGithubItemWithoutAStoryIsTheFixed404()
        {
            using GithubFixture fixture = new();
            using HttpClient client = await fixture.Start();

            using HttpResponseMessage response = await client.GetAsync("/api/story?project=Gh&number=1");
            using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("github_backlog", json.RootElement.GetProperty("reason").GetString());
            Assert.Single(fixture.JobPy.Calls);
        }

        /// <summary>Tag <c>v1.2.3</c> on the project's develop, then job <c>9-work</c> titled <c>#N Item</c> merged.
        /// </summary>
        private static void Released(TempFactoryRoot root, int number)
        {
            string folder = Path.Combine(root.Path, GithubFixture.Project);
            TempFactoryRoot.InitGit(folder, "develop");
            TempFactoryRoot.Git(folder, "tag", "v1.2.3");
            root.AddJob("9-work", "{\"project\":\"Gh\",\"title\":\"#" + number + " Item\",\"stage\":\"done\"}");
            TempFactoryRoot.Git(folder, "checkout", "-q", "-b", "work/9-work");
            TempFactoryRoot.Git(folder, "commit", "-q", "--allow-empty", "-m", "9-work step");
            TempFactoryRoot.Git(folder, "checkout", "-q", "develop");
            TempFactoryRoot.Git(folder, "merge", "-q", "--no-ff", "-m", "factory: merge 9-work", "work/9-work");
        }

        private static async Task<string?> Bump(HttpClient client)
        {
            using JsonDocument json = JsonDocument.Parse(await client.GetStringAsync("/api/releases"));
            JsonElement project = json.RootElement.GetProperty("projects").EnumerateArray()
                .Single(entry => entry.GetProperty("name").GetString() == GithubFixture.Project);
            return project.GetProperty("bump").GetString();
        }
    }
    /// <summary>#627 AC-2, AC-4–AC-6: <c>/api/story</c> serves a GitHub item's story from RoomKit's watcher memory
    /// (<c>backlog show --stories</c>), never from the project's files; the fixed reasons while it is not read; a
    /// story change alone changes the project's <c>stories</c> fingerprint.</summary>
    public sealed class Stories
    {
        private const string Story = "# Heading\n\nSome *text*";

        private const string Marker = "secret-marker-627";

        private static GithubFixture Fixture()
        {
            GithubFixture fixture = new(root =>
            {
                string folder = Path.Combine(root.Path, GithubFixture.Project);
                TempFactoryRoot.AddStory(folder, "004-proposal.md", "# Planted file story\n\nFile text\n");
                File.AppendAllText(Path.Combine(folder, "backlog.md"),
                    "- [?] [#4](backlog/004-proposal.md) Planted file item\n");
            });
            fixture.Items =
            [
                new(1, " ", "First open"),
                new(4, "?", "Proposal", Story: Story),
                new(6, " ", "No story", Story: null),
            ];
            return fixture;
        }

        /// <summary>Starts the host and waits until <c>/api/backlogs</c> shows the project as readable.</summary>
        private static async Task<HttpClient> Ready(GithubFixture fixture)
        {
            HttpClient client = fixture.Server.CreateTokenClient();
            fixture.Server.Time.Advance(TimeSpan.Zero);
            await GithubFixture.WaitUntilAsync(async () =>
                (await GithubFixture.Entry(client, GithubFixture.Project)).GetProperty("readable").GetBoolean());
            return client;
        }

        private static async Task<(HttpStatusCode Status, JsonElement Body, string Text)> Story4(HttpClient client,
            int number = 4)
        {
            using HttpResponseMessage response =
                await client.GetAsync("/api/story?project=" + GithubFixture.Project + "&number=" + number);
            string text = await response.Content.ReadAsStringAsync();
            using JsonDocument json = JsonDocument.Parse(text);
            return (response.StatusCode, json.RootElement.Clone(), text);
        }

        /// <summary>The text of a block's inlines, joined.</summary>
        private static string Inlines(JsonElement block)
        {
            return string.Concat(block.GetProperty("inlines").EnumerateArray()
                .Select(inline => inline.GetProperty("text").GetString()));
        }

        private static string StoriesPrint(string changes)
        {
            using JsonDocument json = JsonDocument.Parse(changes);
            return json.RootElement.GetProperty("projects").GetProperty(GithubFixture.Project)
                .GetProperty("stories").GetString()!;
        }

        [Fact]
        public async Task AGithubStory_IsServedFromTheWatcher_NotTheFiles()
        {
            using GithubFixture fixture = Fixture();
            using HttpClient client = await Ready(fixture);

            (HttpStatusCode status, JsonElement body, string text) = await Story4(client);

            Assert.True(status == HttpStatusCode.OK, text);
            Assert.Equal("Proposal", body.GetProperty("title").GetString());
            Assert.Equal(Story, body.GetProperty("markdown").GetString());
            Assert.Matches("^[0-9a-f]{64}$", body.GetProperty("storyVersion").GetString()!);
            JsonElement[] blocks = [.. body.GetProperty("blocks").EnumerateArray()];
            Assert.Equal(["heading", "paragraph"], blocks.Select(block => block.GetProperty("kind").GetString()));
            Assert.Equal("Heading", Inlines(blocks[0]));
            Assert.Equal("Some text", Inlines(blocks[1]));
            Assert.DoesNotContain("Planted", text, StringComparison.Ordinal);
            Assert.DoesNotContain("File text", text, StringComparison.Ordinal);
            Assert.Equal(GithubFixture.ShowArguments(GithubFixture.Project), Assert.Single(fixture.JobPy.Calls));
        }

        [Fact]
        public async Task RawHtmlInAGithubStory_StaysText()
        {
            using GithubFixture fixture = Fixture();
            fixture.Items = [new(4, "?", "Proposal", Story: "Hi <img src=x onerror=alert(1)> there")];
            using HttpClient client = await Ready(fixture);

            (HttpStatusCode status, JsonElement body, string text) = await Story4(client);

            Assert.True(status == HttpStatusCode.OK, text);
            JsonElement block = Assert.Single(body.GetProperty("blocks").EnumerateArray());
            Assert.Equal("paragraph", block.GetProperty("kind").GetString());
            Assert.Equal("Hi <img src=x onerror=alert(1)> there", Inlines(block));
        }

        [Fact]
        public async Task AGithubItemWithoutAStory_IsTheFixed404()
        {
            using GithubFixture fixture = Fixture();
            using HttpClient client = await Ready(fixture);

            (HttpStatusCode status, JsonElement body, _) = await Story4(client, 6);

            Assert.Equal(HttpStatusCode.NotFound, status);
            Assert.Equal("github_backlog", body.GetProperty("reason").GetString());
        }

        [Fact]
        public async Task BeforeTheFirstRead_TheStoryIs503Loading()
        {
            using GithubFixture fixture = Fixture();
            fixture.JobPy.Hold();
            using HttpClient client = fixture.Server.CreateTokenClient();

            (HttpStatusCode status, JsonElement body, string text) = await Story4(client);

            Assert.Equal(HttpStatusCode.ServiceUnavailable, status);
            Assert.Equal("loading", body.GetProperty("reason").GetString());
            Assert.DoesNotContain("Planted", text, StringComparison.Ordinal);
        }

        [Fact]
        public async Task AfterAFailedRead_TheStoryIs503GithubFailed()
        {
            using GithubFixture fixture = Fixture();
            fixture.ShowFails = new JobPyResult(1, "", Marker + "\n", false);
            using HttpClient client = await fixture.Start();

            (HttpStatusCode status, JsonElement body, string text) = await Story4(client);

            Assert.Equal(HttpStatusCode.ServiceUnavailable, status);
            Assert.Equal("github_failed", body.GetProperty("reason").GetString());
            Assert.DoesNotContain("Planted", text, StringComparison.Ordinal);
        }

        /// <summary>#669 AC-8: search matches a word found only in a GitHub item's story and links it; an item without
        /// a story is found by its title and not linked.</summary>
        [Fact]
        public async Task Search_MatchesAndLinksAGithubStory()
        {
            using GithubFixture fixture = Fixture();
            using HttpClient client = await Ready(fixture);

            JsonElement found = await SearchOne(client, "Heading");
            Assert.Equal(4, found.GetProperty("number").GetInt32());
            Assert.Equal("story", found.GetProperty("match").GetString());
            Assert.True(found.GetProperty("story").GetBoolean());

            JsonElement plain = await SearchOne(client, "No story");
            Assert.Equal(6, plain.GetProperty("number").GetInt32());
            Assert.Equal("title", plain.GetProperty("match").GetString());
            Assert.False(plain.GetProperty("story").GetBoolean());
            Assert.Equal(GithubFixture.ShowArguments(GithubFixture.Project), Assert.Single(fixture.JobPy.Calls));
        }

        /// <summary>The one <c>/api/search</c> result of the GitHub project for <paramref name="query"/>.</summary>
        private static async Task<JsonElement> SearchOne(HttpClient client, string query)
        {
            string text = await client.GetStringAsync("/api/search?project=" + GithubFixture.Project + "&q="
                + Uri.EscapeDataString(query));
            using JsonDocument json = JsonDocument.Parse(text);
            return Assert.Single(json.RootElement.GetProperty("items").EnumerateArray()).Clone();
        }

        [Fact]
        public async Task AStoryChange_ChangesTheStoriesPrintAndTheServedStory()
        {
            using GithubFixture fixture = Fixture();
            using HttpClient client = await Ready(fixture);
            string before = StoriesPrint(await client.GetStringAsync("/api/changes"));
            string version = fixture.Reader.State(GithubFixture.Project).Version!;
            fixture.Items = [fixture.Items[0], fixture.Items[1] with { Story = "# Heading\n\nNew text" }, fixture.Items[2]];

            fixture.Server.Time.Advance(GithubFixture.CacheAge);
            await fixture.JobPy.WaitForCalls(2);
            await GithubFixture.WaitUntilAsync(async () =>
                StoriesPrint(await client.GetStringAsync("/api/changes")) != before);

            (HttpStatusCode status, JsonElement body, _) = await Story4(client);
            Assert.Equal(HttpStatusCode.OK, status);
            Assert.Equal("# Heading\n\nNew text", body.GetProperty("markdown").GetString());
            Assert.Equal(version, fixture.Reader.State(GithubFixture.Project).Version);
        }
    }
}
