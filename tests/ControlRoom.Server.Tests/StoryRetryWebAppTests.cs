using System.Text.RegularExpressions;

namespace ControlRoom.Server.Tests;

/// <summary>A story page that shows the GitHub loading or failed text loads the story again on the next live check
/// (#922): checked in the served <c>app.js</c> as text (there is no JS test runtime). The behaviour in a browser is
/// checked by hand with <c>Browser/story-retry.html</c>, which runs the real story functions against canned
/// <c>/api/story</c> answers.</summary>
public sealed class StoryRetryWebAppTests : IClassFixture<EmptyRootServer>
{
    private readonly EmptyRootServer server;

    public StoryRetryWebAppTests(EmptyRootServer server)
    {
        this.server = server;
    }

    [Fact]
    public async Task LoadStory_MarksOnlyTheLoadingAndFailedTextsAsWaiting()
    {
        string js = await Fetch("/app.js");
        string load = Between(js, "async function loadStory(target) {", "\n}\n");
        string waits = Between(js, "function storyWaitsForBacklog(error) {", "\n}\n");

        Assert.Contains("const StoryRetryAttribute = \"data-story-retry\";", js, StringComparison.Ordinal);
        Assert.Contains("return error instanceof GithubStoryError\n"
            + "    && (error.reason === \"loading\" || error.reason === \"github_failed\");", waits,
            StringComparison.Ordinal);
        Assert.Contains("const text = element(\"p\", \"error\", storyErrorText(error));\n"
            + "      if (storyWaitsForBacklog(error)) {\n"
            + "        text.setAttribute(StoryRetryAttribute, \"\");\n      }\n"
            + "      showStoryContent([text]);", load, StringComparison.Ordinal);
        // The marker is set only there, and never with a new text.
        Assert.Single(Regex.Matches(js, "setAttribute\\(StoryRetryAttribute"));
    }

    [Fact]
    public async Task RefreshStory_WithoutAStory_RetriesOnlyAWaitingPage()
    {
        string js = await Fetch("/app.js");
        string refresh = Between(js, "async function refreshStory() {", "\n}\n");
        string retry = Between(js, "async function retryStory(target) {", "\n}\n");

        Assert.Contains("const old = document.querySelector(\"#story .story\");\n  if (old === null) {\n"
            + "    return retryStory(target);\n  }", refresh, StringComparison.Ordinal);
        Assert.Contains("const waiting = document.querySelector(\"#story p.error[\" + StoryRetryAttribute + \"]\");\n"
            + "  if (waiting === null) {\n    return true;\n  }", retry, StringComparison.Ordinal);
        int check = retry.IndexOf("if (waiting === null) {", StringComparison.Ordinal);
        int fetch = retry.IndexOf("fetchStory(target)", StringComparison.Ordinal);
        Assert.True(check >= 0 && check < fetch, retry);
        Assert.Single(Regex.Matches(retry, "fetchStory\\("));
    }

    [Fact]
    public async Task Retry_On200_RendersThroughTheSameHelperAsLoadStory()
    {
        string js = await Fetch("/app.js");
        string load = Between(js, "async function loadStory(target) {", "\n}\n");
        string retry = Between(js, "async function retryStory(target) {", "\n}\n");
        string helper = Between(js, "function showLoadedStory(target, data, focusTitle) {", "\n}\n");

        Assert.Contains("showLoadedStory(target, data, true);", load, StringComparison.Ordinal);
        Assert.Contains("showLoadedStory(target, data, focusTitle);", retry, StringComparison.Ordinal);
        Assert.Contains("const active = document.activeElement;\n"
            + "  const focusTitle = active === null || active === document.body\n"
            + "    || document.getElementById(\"story\").contains(active);", retry, StringComparison.Ordinal);
        Assert.Contains("const article = renderStoryArticle(data);", helper, StringComparison.Ordinal);
        Assert.Contains("storyEditButton(target, data, () => loadStory(target)),", helper, StringComparison.Ordinal);
        Assert.Contains("storyNoteButton(target, data, () => loadStory(target)),", helper, StringComparison.Ordinal);
        Assert.Contains("if (focusTitle) {\n    title.focus({ preventScroll: true });\n  }\n"
            + "  showStoryDecision(target, data);", helper, StringComparison.Ordinal);
        Assert.DoesNotContain("renderStoryArticle", load, StringComparison.Ordinal);
        Assert.DoesNotContain("renderStoryArticle", retry, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Retry_On404_ShowsTheFixedTextAndDropsTheMarker()
    {
        string js = await Fetch("/app.js");
        string retry = Between(js, "async function retryStory(target) {", "\n}\n");
        string notFound = Between(js, "function storyNotFound(error) {", "\n}\n");
        string fetchStory = Between(js, "async function fetchStory(target) {", "\n}\n");

        Assert.Contains("if (storyNotFound(error)) {\n      waiting.removeAttribute(StoryRetryAttribute);\n"
            + "      waiting.textContent = storyErrorText(error);\n      return true;\n    }", retry,
            StringComparison.Ordinal);
        Assert.Contains("return error instanceof GithubStoryError ? error.reason === \"github_backlog\" : "
            + "error.status === 404;", notFound, StringComparison.Ordinal);
        Assert.Contains("const failure = new Error(\"status\");\n    failure.status = response.status;\n"
            + "    throw failure;", fetchStory, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Retry_OnAnyOtherFailure_KeepsTheTextAndReturnsFalse()
    {
        string js = await Fetch("/app.js");
        string retry = Between(js, "async function retryStory(target) {", "\n}\n");

        Assert.Contains("      return true;\n    }\n    return false;\n  }", retry, StringComparison.Ordinal);
        // The only text written is the 404 text; the page is never rebuilt with Loading… or another text.
        Assert.Single(Regex.Matches(retry, "textContent ="));
        Assert.DoesNotContain("Texts.loading", retry, StringComparison.Ordinal);
        Assert.DoesNotContain("showStoryContent", retry, StringComparison.Ordinal);
        Assert.DoesNotContain("element(", retry, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Retry_IgnoresAnAnswerAfterTheUserLeft()
    {
        string js = await Fetch("/app.js");
        string retry = Between(js, "async function retryStory(target) {", "\n}\n");

        Assert.Contains("const request = storyRequest;", retry, StringComparison.Ordinal);
        Assert.Equal(2, Regex.Matches(retry,
            "if \\(request !== storyRequest \\|\\| currentView !== \"story\" \\|\\| !waiting\\.isConnected\\) \\{\n"
            + " *return true;\n *\\}").Count);
    }

    [Fact]
    public async Task RefreshStory_ShownStoryPathIsUnchanged()
    {
        string js = await Fetch("/app.js");
        string refresh = Between(js, "async function refreshStory() {", "\n}\n");

        Assert.Contains("  const request = storyRequest;\n  let data;\n  try {\n    data = await fetchStory(target);\n"
            + "  } catch {\n    return false;\n  }\n  if (request !== storyRequest || !old.isConnected) {\n"
            + "    return true;\n  }", refresh, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(refresh, "fetchStory\\("));
        Assert.Contains("old.replaceWith(article);", refresh, StringComparison.Ordinal);
        Assert.Contains("showStoryDecision(target, data);\n  window.scrollTo(0, scroll);\n  return updateStoryEstimate(target);", refresh,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task RetryCode_AddsNoTimer()
    {
        string js = await Fetch("/app.js");
        foreach (string body in new[]
        {
            Between(js, "async function refreshStory() {", "\n}\n"),
            Between(js, "async function retryStory(target) {", "\n}\n"),
            Between(js, "function showLoadedStory(target, data, focusTitle) {", "\n}\n"),
            Between(js, "function storyWaitsForBacklog(error) {", "\n}\n"),
            Between(js, "function storyNotFound(error) {", "\n}\n"),
        })
        {
            Assert.DoesNotContain("setTimeout", body, StringComparison.Ordinal);
            Assert.DoesNotContain("setInterval", body, StringComparison.Ordinal);
            Assert.DoesNotContain("requestAnimationFrame", body, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("setTimeout", js, StringComparison.Ordinal);
        Assert.DoesNotContain("setInterval", js, StringComparison.Ordinal);
    }

    [Fact]
    public void BrowserFixture_ExistsAndIsNamedInTheBacklogDoc()
    {
        string repo = RepoCopy.RepoFolder();
        string fixture = Path.Combine(repo, "tests", "ControlRoom.Server.Tests", "Browser", "story-retry.html");
        string html = File.ReadAllText(fixture);
        string doc = File.ReadAllText(Path.Combine(repo, "docs", "backlog.md"));

        Assert.Contains("<script src=\"../../../src/ControlRoom.Server/wwwroot/app.js\"></script>", html,
            StringComparison.Ordinal);
        Assert.Contains("<output id=\"result\">Running</output>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("setTimeout", html, StringComparison.Ordinal);
        Assert.DoesNotContain("setInterval", html, StringComparison.Ordinal);
        Assert.Contains("Browser/story-retry.html", doc, StringComparison.Ordinal);
    }

    private static string Between(string text, string start, string end)
    {
        int from = text.IndexOf(start, StringComparison.Ordinal);
        Assert.True(from >= 0, "missing: " + start);
        int to = text.IndexOf(end, from, StringComparison.Ordinal);
        Assert.True(to > from, "no end after: " + start);
        return text[from..(to + end.Length)];
    }

    private async Task<string> Fetch(string path)
    {
        using HttpClient client = server.Factory.CreateClient();
        return await client.GetStringAsync(path);
    }
}
