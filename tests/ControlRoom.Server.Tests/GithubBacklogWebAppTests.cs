namespace ControlRoom.Server.Tests;

/// <summary>Checks the GitHub backlog texts (#193, #627) in the served <c>app.js</c>, <c>week.js</c>, <c>edit.js</c>
/// and <c>room.js</c> as text (there is no JS test runtime): the fixed loading, failed and story texts, chosen only from
/// the known reasons and never from server text, a GitHub story rendered by the file story's renderer, the unreadable
/// section that keeps the project in the picker but shows nothing else, the This week reasons, RoomKit 0.7.0's Add
/// form Category select (#669), the backlog doc and the raised cache version. The rendered page is checked by hand.
/// </summary>
public sealed class GithubBacklogWebAppTests
{
    [Fact]
    public async Task AppJs_TheTextsAreFixedStrings()
    {
        string app = await Fetch("/app.js");

        Assert.Contains("  githubLoading: \"Loading the backlog…\",\n", app, StringComparison.Ordinal);
        Assert.Contains(
            "  githubFailed: \"Couldn't read this backlog from GitHub. It will try again shortly.\",\n",
            app, StringComparison.Ordinal);
        Assert.Contains("  storyNoGithubText: \"This item has no story on GitHub.\",\n", app, StringComparison.Ordinal);
        Assert.DoesNotContain("storyOnGithub", app, StringComparison.Ordinal);
    }

    /// <summary>#211 AC-6: the GitHub text for the two reasons for every project, the factory's too (RoomKit 0.7.1
    /// reads a factory with a github row from GitHub), so its loading or failed entry stays in the picker.</summary>
    [Fact]
    public async Task AppJs_GithubReasonTextOnlyForTheTwoReasonsAndTheFactoryToo()
    {
        string app = await Fetch("/app.js");
        string github = Between(app, "function githubReasonText(project) {", "\n}\n");

        Assert.StartsWith(
            "function githubReasonText(project) {\n  if (!project || project.readable === true) {\n    return null;\n  }\n",
            github, StringComparison.Ordinal);
        Assert.DoesNotContain("FactoryName", github, StringComparison.Ordinal);
        Assert.Contains("if (project.reason === \"loading\") {\n    return Texts.githubLoading;\n  }", github,
            StringComparison.Ordinal);
        Assert.Contains("if (project.reason === \"github_failed\") {\n    return Texts.githubFailed;\n  }", github,
            StringComparison.Ordinal);
        Assert.EndsWith("  return null;", github, StringComparison.Ordinal);
        Assert.DoesNotContain("project.error", app, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AppJs_ReasonTextAsksTheGithubTextFirst()
    {
        string app = await Fetch("/app.js");
        string reason = Between(app, "function reasonText(project) {", "\n}\n");

        Assert.StartsWith(
            "function reasonText(project) {\n  const github = githubReasonText(project);\n  if (github !== null) {\n"
            + "    return github;\n  }\n",
            reason, StringComparison.Ordinal);
        // #211 AC-6: the factory's own worktree texts stay after the GitHub ones.
        Assert.Contains(
            "if (!project || asText(project.name) !== FactoryName) {\n    return null;\n  }\n"
            + "  if (project.reason === \"no_worktree\") {\n    return Texts.noWorktree;\n  }\n"
            + "  if (project.reason === \"not_develop\") {\n    return Texts.notDevelop;\n  }\n  return null;",
            reason, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AppJs_AnUnreadableGithubSectionShowsOnlyItsTextAndStaysInThePicker()
    {
        string app = await Fetch("/app.js");
        string render = Between(app, "function renderProject(project) {", "\nfunction show(");

        int reason = render.IndexOf(
            "const reason = reasonText(project);\n    if (reason !== null) {\n      section.appendChild(element(\"p\", \"error\", reason));\n      return section;\n    }",
            StringComparison.Ordinal);
        int plan = render.IndexOf("section.appendChild(renderPlan(name, project));", StringComparison.Ordinal);
        int groups = render.IndexOf("for (const group of Groups) {", StringComparison.Ordinal);
        Assert.True(reason >= 0 && plan > reason && groups > reason);
        Assert.Contains(
            ".filter((project) => (project && project.readable === true) || reasonText(project) !== null)",
            Between(app, "function readableNames(projects) {", "\n}\n"), StringComparison.Ordinal);
    }

    /// <summary>#627 AC-4, AC-5: a GitHub reason only for 404 <c>github_backlog</c> and 503 <c>loading</c> or
    /// <c>github_failed</c>; every other error is the plain failure.</summary>
    [Fact]
    public async Task AppJs_FetchStoryThrowsAGithubReasonOnlyForTheKnownStatusesAndReasons()
    {
        string app = await Fetch("/app.js");
        string fetch = Between(app, "async function fetchStory(target) {", "\n}\n");

        Assert.Contains(
            "class GithubStoryError extends Error {\n  constructor(reason) {\n    super(reason);\n"
            + "    this.reason = reason;\n  }\n}", app, StringComparison.Ordinal);
        Assert.Contains(
            "const GithubStoryReasons = { 404: [\"github_backlog\"], 503: [\"loading\", \"github_failed\"] };", app,
            StringComparison.Ordinal);
        Assert.Contains(
            "  if (!response.ok) {\n"
            + "    const reasons = Object.hasOwn(GithubStoryReasons, response.status) ? GithubStoryReasons[response.status] : [];\n"
            + "    const reason = reasons.length > 0 ? await storyErrorReason(response) : null;\n"
            + "    if (reason !== null && reasons.includes(reason)) {\n"
            + "      throw new GithubStoryError(reason);\n    }\n    const failure = new Error(\"status\");\n"
            + "    failure.status = response.status;\n    throw failure;\n  }\n  return response.json();",
            fetch, StringComparison.Ordinal);
        Assert.Contains("return body && typeof body.reason === \"string\" ? body.reason : null;",
            Between(app, "async function storyErrorReason(response) {", "\n}\n"), StringComparison.Ordinal);
    }

    /// <summary>#627 AC-4, AC-5: each reason gives its fixed text; the server's <c>message</c> is never read.</summary>
    [Fact]
    public async Task AppJs_StoryErrorTextIsAFixedTextPerReason()
    {
        string app = await Fetch("/app.js");
        string text = Between(app, "function storyErrorText(error) {", "\n}\n");

        Assert.StartsWith(
            "function storyErrorText(error) {\n  if (!(error instanceof GithubStoryError)) {\n    return Texts.storyFailed;\n  }\n",
            text, StringComparison.Ordinal);
        Assert.Contains("if (error.reason === \"github_backlog\") {\n    return Texts.storyNoGithubText;\n  }", text,
            StringComparison.Ordinal);
        Assert.Contains("if (error.reason === \"loading\") {\n    return Texts.githubLoading;\n  }", text,
            StringComparison.Ordinal);
        Assert.Contains("if (error.reason === \"github_failed\") {\n    return Texts.githubFailed;\n  }", text,
            StringComparison.Ordinal);
        Assert.EndsWith("  return Texts.storyFailed;", text, StringComparison.Ordinal);
        Assert.DoesNotContain(".message", Between(app, "class GithubStoryError extends Error {", "\nasync function loadStory("),
            StringComparison.Ordinal);
        // Since #922 the text element is kept, so a waiting page can be marked (StoryRetryWebAppTests).
        Assert.Contains("const text = element(\"p\", \"error\", storyErrorText(error));",
            Between(app, "async function loadStory(target) {", "\n}\n"), StringComparison.Ordinal);
        Assert.Contains("showStoryContent([text]);",
            Between(app, "async function loadStory(target) {", "\n}\n"), StringComparison.Ordinal);
    }

    /// <summary>#627 AC-3, AC-6: a GitHub story (a 200) goes through the file story's path: renderStoryArticle with
    /// renderBlock, text only (element() sets textContent; no HTML sink in app.js), and the live refresh in place.
    /// </summary>
    [Fact]
    public async Task AppJs_AGithubStoryRendersLikeAFileStory_TextOnly()
    {
        string app = await Fetch("/app.js");

        // Since #922 loadStory renders a 200 through showLoadedStory.
        Assert.Contains("showLoadedStory(target, data, true);",
            Between(app, "async function loadStory(target) {", "\n}\n"), StringComparison.Ordinal);
        Assert.Contains("  const article = renderStoryArticle(data);",
            Between(app, "function showLoadedStory(target, data, focusTitle) {", "\n}\n"), StringComparison.Ordinal);
        string article = Between(app, "function renderStoryArticle(data) {", "\n}\n");
        Assert.Contains("for (const block of asList(data && data.blocks)) {\n    article.appendChild(renderBlock(block));",
            article, StringComparison.Ordinal);
        Assert.Contains("    node.textContent = text;", Between(app, "function element(tag, className, text) {", "\n}\n"),
            StringComparison.Ordinal);
        Assert.DoesNotContain("innerHTML", app, StringComparison.Ordinal);
        Assert.DoesNotContain("insertAdjacentHTML", app, StringComparison.Ordinal);
        Assert.DoesNotContain("outerHTML", app, StringComparison.Ordinal);
        string refresh = Between(app, "async function refreshStory() {", "\n}\n");
        Assert.Contains("data = await fetchStory(target);", refresh, StringComparison.Ordinal);
        Assert.Contains("old.replaceWith(article);", refresh, StringComparison.Ordinal);
        Assert.DoesNotContain("Texts.loading", refresh, StringComparison.Ordinal);
    }

    /// <summary>#627 AC-9: every numbered row, <c>Next:</c> link and <c>Waits for</c> link points at
    /// <c>#story/&lt;project&gt;/&lt;n&gt;</c>, for a GitHub project as for a file project.</summary>
    [Fact]
    public async Task AppJs_RowsNextAndWaitsForLinkToTheStory()
    {
        string app = await Fetch("/app.js");

        Assert.Contains("return StoryRoute + encodeURIComponent(project) + \"/\" + number;",
            Between(app, "function storyHash(project, number) {", "\n}\n"), StringComparison.Ordinal);
        Assert.Contains("head.href = storyHash(projectName, number);",
            Between(app, "function renderNumberedLine(", "\n}\n"), StringComparison.Ordinal);
        Assert.Contains("link.href = storyHash(projectName, number);",
            Between(app, "function planItemLink(projectName, number, title) {", "\n}\n"), StringComparison.Ordinal);
        Assert.Contains("link.href = storyHash(target, number);",
            Between(app, "function renderWaitsFor(projectName, after) {", "\n}\n"), StringComparison.Ordinal);
    }

    /// <summary>#627 AC-8: the This week view's fixed GitHub texts, chosen only from the two reasons of a
    /// <c>week_failed</c> body, and the plain unavailable text otherwise.</summary>
    [Fact]
    public async Task WeekJs_ShowsTheFixedGithubTextPerReason()
    {
        string week = await Fetch("/week.js");

        Assert.Contains("  failed: \"This week is unavailable.\",\n", week, StringComparison.Ordinal);
        Assert.Contains("  githubLoading: \"Loading the backlog…\",\n", week, StringComparison.Ordinal);
        Assert.Contains(
            "  githubFailed: \"Couldn't read this backlog from GitHub. It will try again shortly.\",\n", week,
            StringComparison.Ordinal);
        Assert.Contains(
            "return body && body.error === \"week_failed\" && typeof body.reason === \"string\" ? body.reason : null;",
            Between(week, "async function weekErrorReason(response) {", "\n}\n"), StringComparison.Ordinal);
        string text = Between(week, "function weekFailedText(status, reason) {", "\n}\n");
        Assert.Contains("if (status === 404) {\n    return WeekTexts.noPlan;\n  }", text, StringComparison.Ordinal);
        Assert.Contains("if (reason === \"loading\") {\n    return WeekTexts.githubLoading;\n  }", text,
            StringComparison.Ordinal);
        Assert.Contains("if (reason === \"github_failed\") {\n    return WeekTexts.githubFailed;\n  }", text,
            StringComparison.Ordinal);
        Assert.EndsWith("  return WeekTexts.failed;", text, StringComparison.Ordinal);
        string load = Between(week, "async function loadWeek(week) {", "\n}\n");
        Assert.Contains("} else if (status === 502) {\n      reason = await weekErrorReason(response);\n    }", load,
            StringComparison.Ordinal);
        Assert.Contains("showWeekStatus(weekFailedText(status, reason), weekFailedClass(status, reason));", load,
            StringComparison.Ordinal);
        string style = Between(week, "function weekFailedClass(status, reason) {", "\n}\n");
        Assert.Contains("if (status === 404) {\n    return \"empty\";\n  }", style, StringComparison.Ordinal);
        Assert.Contains("return reason === \"loading\" ? \"status\" : \"error\";", style, StringComparison.Ordinal);
        Assert.DoesNotContain(".message", week, StringComparison.Ordinal);
    }

    /// <summary>#627 AC-5: the states those branches read: 503 loading before the first read, 503 github_failed
    /// after a failed one (whose message carries job.py's text, which the page never reads).</summary>
    [Fact]
    public async Task StoryApi_GivesTheReasonsTheStoryViewReads()
    {
        using GithubFixture fixture = new();
        fixture.JobPy.Hold();
        using HttpClient client = fixture.Server.CreateTokenClient();

        using (HttpResponseMessage loading = await client.GetAsync("/api/story?project=Gh&number=1"))
        {
            Assert.Equal(System.Net.HttpStatusCode.ServiceUnavailable, loading.StatusCode);
            Assert.Contains("\"reason\":\"loading\"", await loading.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }

        fixture.ShowFails = new JobPyResult(1, "", "marker-627-text\n", false);
        fixture.JobPy.Release();
        await GithubFixture.WaitUntil(() => fixture.Reader.State(GithubFixture.Project).State == GithubReadState.Failed);
        using HttpResponseMessage failed = await client.GetAsync("/api/story?project=Gh&number=1");
        Assert.Equal(System.Net.HttpStatusCode.ServiceUnavailable, failed.StatusCode);
        Assert.Contains("\"reason\":\"github_failed\"", await failed.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.DoesNotContain("marker-627-text", await Fetch("/app.js"), StringComparison.Ordinal);
    }

    /// <summary>#627 AC-9: a ready GitHub project's entry has numbered items (the rows the links are built for); a
    /// loading one has only its reason and no items.</summary>
    [Fact]
    public async Task BacklogsApi_ReadyHasItems_LoadingHasNone()
    {
        using (GithubFixture loading = new())
        {
            loading.JobPy.Hold();
            using HttpClient client = loading.Server.CreateTokenClient();
            System.Text.Json.JsonElement entry = await GithubFixture.Entry(client, GithubFixture.Project);
            Assert.Equal("loading", entry.GetProperty("reason").GetString());
            Assert.DoesNotContain("\"number\"", entry.GetRawText(), StringComparison.Ordinal);
        }

        using GithubFixture ready = new();
        using HttpClient readyClient = await ready.Start();
        System.Text.Json.JsonElement readyEntry = await GithubFixture.Entry(readyClient, GithubFixture.Project);
        Assert.True(readyEntry.GetProperty("readable").GetBoolean());
        Assert.Contains("\"number\":2", readyEntry.GetRawText(), StringComparison.Ordinal);
    }

    /// <summary>#669 AC-6: RoomKit 0.7.0 no longer refuses GitHub changes, and its Add form has a Category select with
    /// "No category" first and every category but security.</summary>
    [Fact]
    public async Task EditJs_HasNoGithubRefusalAndAnAddCategorySelect()
    {
        string edit = await Fetch("/edit.js");
        string app = await Fetch("/app.js");

        Assert.DoesNotContain("github_backlog:", edit, StringComparison.Ordinal);
        Assert.DoesNotContain("can't be changed here yet", edit, StringComparison.Ordinal);
        Assert.Contains("  noCategory: \"No category\",\n", edit, StringComparison.Ordinal);
        Assert.Contains(
            "  const category = element(\"select\", \"edit-input\");\n"
            + "  const none = element(\"option\", null, EditTexts.noCategory);\n  none.value = \"\";\n  none.selected = true;\n"
            + "  category.appendChild(none);\n"
            + "  for (const name of Categories.filter((name) => name !== \"security\")) {\n",
            edit, StringComparison.Ordinal);
        Assert.Contains("    labelled(EditTexts.category, category),\n", edit, StringComparison.Ordinal);
        Assert.Contains("    if (category.value !== \"\") {\n      change.category = category.value;\n    }\n", edit,
            StringComparison.Ordinal);
        Assert.Contains("const Categories = [\"feature\", \"bug\", \"security\",", app, StringComparison.Ordinal);
    }

    /// <summary>#669 AC-9: the GitHub backlog doc names RoomKit 0.7.0 and every item write, and no longer says a
    /// GitHub backlog can't be changed; #211 AC-7: the factory row counts with RoomKit 0.7.1 or later, and a root
    /// without it keeps the factory's file backlog.</summary>
    [Fact]
    public void BacklogDoc_NamesTheNewPinAndEveryWrite()
    {
        string doc = File.ReadAllText(Path.Combine(RepoCopy.RepoFolder(), "docs", "backlog.md"));

        Assert.Contains("RoomKit (0.7.0 or later)", doc, StringComparison.Ordinal);
        Assert.Contains("The `factory` row counts too, with RoomKit 0.7.1 or later", doc, StringComparison.Ordinal);
        Assert.Contains("Without that row the factory keeps its file backlog", doc, StringComparison.Ordinal);
        Assert.DoesNotContain("never the\n`factory` row", doc, StringComparison.Ordinal);
        Assert.DoesNotContain("can't be changed here yet", doc, StringComparison.Ordinal);
        Assert.DoesNotContain("github_backlog\"}", doc, StringComparison.Ordinal);
        foreach (string row in new[]
        {
            "| `approve` | `backlog approve --project=P N` |",
            "| `done` | `backlog done --project=P N` |",
            "| `drop` | `backlog drop --project=P N` |",
            "| `title` | `backlog title --project=P N -- <title>` |",
            "| `note` | `backlog note --project=P N -- <note>` |",
            "| `category` | `category --project=P N <name>` |",
            "| `capture` | `backlog capture --project=P --title=<title> --text=<text> --note=<CaptureNote>` |",
            "| `add` | `add --project=P [--top] -- <json>` |",
            "| `story` | `backlog story --project=P --expect-story=<storyVersion> N`, the markdown on stdin |",
        })
        {
            Assert.Contains(row, doc, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task RoomJs_RaisesTheCacheVersion()
    {
        string room = await Fetch("/room.js");

        Assert.Contains("const CacheVersion = \"v49\";", room, StringComparison.Ordinal);
        string shell = RepoDocs.Doc("web-app.md");
        Assert.Contains("`CacheVersion` (`v49`)", shell, StringComparison.Ordinal);
        // The old version, built from its number so no test file holds its text (only older ledger lines do).
        Assert.DoesNotContain("`v" + (38 - 1) + "`", shell, StringComparison.Ordinal);
        Assert.DoesNotContain("`v" + (38 - 1) + "`", RepoDocs.Claude(), StringComparison.Ordinal);
    }

    private static string Between(string text, string start, string end)
    {
        int from = text.IndexOf(start, StringComparison.Ordinal);
        Assert.True(from >= 0, start);
        int to = text.IndexOf(end, from + start.Length, StringComparison.Ordinal);
        Assert.True(to > from, end);
        return text[from..to];
    }

    private static async Task<string> Fetch(string path)
    {
        using TempFactoryRoot root = new();
        using ServerFactory factory = new(root.Path);
        using HttpClient client = factory.CreateClient();
        return await client.GetStringAsync(path);
    }
}
