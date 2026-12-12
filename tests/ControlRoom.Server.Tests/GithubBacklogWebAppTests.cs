namespace ControlRoom.Server.Tests;

/// <summary>Checks the GitHub backlog texts (#193) in the served <c>app.js</c>, <c>edit.js</c> and <c>room.js</c> as
/// text (there is no JS test runtime): the fixed loading, failed and story texts, chosen only from the known reasons
/// and never from server text, the unreadable section that keeps the project in the picker but shows nothing else,
/// RoomKit's refused-change text and the raised cache version. The rendered page is checked by hand.</summary>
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
        Assert.Contains("  storyOnGithub: \"This story is on GitHub and can't be shown here yet.\",\n", app,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task AppJs_GithubReasonTextOnlyForTheTwoReasonsAndNeverTheFactory()
    {
        string app = await Fetch("/app.js");
        string github = Between(app, "function githubReasonText(project) {", "\n}\n");

        Assert.Contains(
            "if (!project || project.readable === true || asText(project.name) === FactoryName) {\n    return null;\n  }",
            github, StringComparison.Ordinal);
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

    [Fact]
    public async Task AppJs_AGithubStoryShowsItsFixedText()
    {
        string app = await Fetch("/app.js");
        string fetch = Between(app, "async function fetchStory(target) {", "\n}\n");

        Assert.Contains("class GithubStoryError extends Error {}", app, StringComparison.Ordinal);
        Assert.Contains(
            "if (response.status === 404 && (await storyErrorReason(response)) === \"github_backlog\") {\n"
            + "      throw new GithubStoryError(\"github_backlog\");\n    }",
            fetch, StringComparison.Ordinal);
        Assert.Contains("return body && typeof body.reason === \"string\" ? body.reason : null;",
            Between(app, "async function storyErrorReason(response) {", "\n}\n"), StringComparison.Ordinal);
        Assert.Contains("return error instanceof GithubStoryError ? Texts.storyOnGithub : Texts.storyFailed;",
            Between(app, "function storyErrorText(error) {", "\n}\n"), StringComparison.Ordinal);
        Assert.Contains("showStoryContent([element(\"p\", \"error\", storyErrorText(error))]);",
            Between(app, "async function loadStory(target) {", "\n}\n"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task EditJs_ARefusedGithubChangeShowsRoomKitsFixedText()
    {
        string edit = await Fetch("/edit.js");

        Assert.Contains(
            "  github_backlog: \"This backlog is on GitHub and can't be changed here yet. Nothing was changed.\",\n",
            edit, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RoomJs_RaisesTheCacheVersion()
    {
        string room = await Fetch("/room.js");

        Assert.Contains("const CacheVersion = \"v31\";", room, StringComparison.Ordinal);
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
