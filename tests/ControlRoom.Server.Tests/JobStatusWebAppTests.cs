using System.Text.RegularExpressions;

namespace ControlRoom.Server.Tests;

/// <summary>The job page's status line (#901): <c>#job-status</c> under the Back bar mirrors the board's
/// <c>#board-status</c> after every poll, checked in the served <c>board.js</c> and <c>index.html</c> as text (there is
/// no JS test runtime). The behaviour in a browser is checked by hand with <c>Browser/job-status.html</c>.</summary>
public sealed partial class JobStatusWebAppTests
{
    // The BoardTexts keys of the develop copy before this job: the job line adds none.
    // #154 added windowsUpdateHint after copied; the job status line itself adds no entry.
    // #1036 added noProjectJobs after noJobs.
    private static readonly string[] DevelopTextKeys =
    [
        "live", "unreachable", "noJobs", "noProjectJobs", "loading", "jobFailed", "recordUnreadable", "noRecords",
        "needsYou", "stuck",
        "allProjects", "back", "records", "version", "updateAvailable", "updateThis", "updateEnd", "copy", "copied",
        "windowsUpdateHint", "releaseNotes", "autoUpdate", "autoUpdateUnreadable", "autoUpdateFailed", "updateChannel",
        "channelStable", "channelDevelop", "channelFailed", "updateInterval", "interval30", "interval60", "interval120",
        "interval360", "interval720", "intervalFailed", "lastChecked", "notChecked", "jobState", "jobRound",
        "specCheck", "ci", "approveSent", "reworkSent", "started", "ended", "endedOnly", "took", "running",
        "underMinute", "minutes", "hours", "agents", "tok",
    ];

    [Fact]
    public async Task JobLine_ReadsLiveAfterAGoodPoll()
    {
        string js = await Fetch("/board.js");
        string poll = Between(js, "async function pollBoard() {", "\n}\n");
        string status = Between(js, "function setBoardStatus(ok) {", "\n}\n");
        string copy = Between(js, "function copyBoardStatus() {", "\n}\n");

        Assert.Contains("setJobCounts(countJobs(data && data.jobs));\n    setBoardStatus(true);", poll,
            StringComparison.Ordinal);
        Assert.Contains("  if (ok) {\n    status.className = \"live-status\";\n"
            + "    status.textContent = BoardTexts.live + new Date().toLocaleTimeString();\n  } else {", status,
            StringComparison.Ordinal);
        Assert.EndsWith("\n  }\n  copyBoardStatus();", status, StringComparison.Ordinal);
        Assert.Contains("const status = document.getElementById(\"board-status\");", copy, StringComparison.Ordinal);
        Assert.Contains("line.textContent = status.textContent;", copy, StringComparison.Ordinal);
        Assert.Contains("  live: \"Live · \",", Between(js, "const BoardTexts = {", "\n};\n"),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task JobLine_ReadsUnreachableAfterAFailedPoll()
    {
        string js = await Fetch("/board.js");
        string poll = Between(js, "async function pollBoard() {", "\n}\n");
        string status = Between(js, "function setBoardStatus(ok) {", "\n}\n");

        Assert.Contains(
            "} catch {\n      setJobCounts(null);\n      setBoardStatus(false);\n      return false;\n    }",
            poll, StringComparison.Ordinal);
        Assert.Contains("  } else {\n    status.className = \"live-status error\";\n"
            + "    status.textContent = connectionLost() ? LiveTexts.lost : BoardTexts.unreachable;\n  }\n"
            + "  copyBoardStatus();", status, StringComparison.Ordinal);
        // One call after the if/else, so it runs on both branches.
        Assert.Single(CopyCall().Matches(status));
        Assert.Contains("  unreachable: \"Can't reach the server.\",", Between(js, "const BoardTexts = {", "\n};\n"),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task ShowJobContent_PutsOneStatusLineAfterTheStoryBarAndCopiesTheStatus()
    {
        string js = await Fetch("/board.js");
        string body = Between(js, "function showJobContent(nodes) {", "\n}\n");

        int bar = body.IndexOf("const bar = element(\"div\", \"story-bar\");", StringComparison.Ordinal);
        int line = body.IndexOf("const status = element(\"p\", \"live-status\");", StringComparison.Ordinal);
        int id = body.IndexOf("status.id = \"job-status\";", StringComparison.Ordinal);
        int replace = body.IndexOf("main.replaceChildren(bar, status, ...nodes, footer);", StringComparison.Ordinal);
        int copy = body.IndexOf("copyBoardStatus();", StringComparison.Ordinal);
        Assert.True(bar >= 0 && bar < line && line < id && id < replace && replace < copy, body);
        // One line is built, only here: the other "job-status" in board.js is copyBoardStatus's lookup.
        Assert.Single(Regex.Matches(js, "\\.id = \"job-status\";"));
        Assert.Single(Regex.Matches(body, "\"job-status\""));
        Assert.Single(Regex.Matches(body, "\"live-status\""));
        Assert.DoesNotContain("innerHTML", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CopyBoardStatus_CopiesClassAndTextAndSkipsAMissingLine()
    {
        string js = await Fetch("/board.js");
        string body = Between(js, "function copyBoardStatus() {", "\n}\n");

        Assert.Equal(
            "\n  const line = document.getElementById(\"job-status\");\n  if (!line) {\n    return;\n  }\n"
            + "  const status = document.getElementById(\"board-status\");\n  line.className = status.className;\n"
            + "  line.textContent = status.textContent;", body);
        Assert.DoesNotContain("innerHTML", js, StringComparison.Ordinal);
        // Only setBoardStatus and showJobContent call it, and nothing else writes the job line.
        Assert.Equal(2, CopyCall().Matches(js).Count);
        Assert.Single(Regex.Matches(js, "getElementById\\(\"job-status\"\\)"));
    }

    [Fact]
    public async Task BoardTexts_HasNoNewEntry()
    {
        string texts = Between(await Fetch("/board.js"), "const BoardTexts = {", "\n};\n");

        List<string> keys = TextKey().Matches(texts).Select(match => match.Groups[1].Value).ToList();
        Assert.Equal(DevelopTextKeys, keys);
    }

    [Fact]
    public async Task IndexHtml_KeepsTheBoardLineAndHasNoJobLineOfItsOwn()
    {
        string html = await Fetch("/index.html");

        Assert.Contains("<p class=\"live-status\" id=\"board-status\">", html, StringComparison.Ordinal);
        Assert.Contains("<main id=\"job\" hidden></main>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("job-status", html, StringComparison.Ordinal);
    }

    private static string Between(string text, string start, string end)
    {
        int from = text.IndexOf(start, StringComparison.Ordinal);
        Assert.True(from >= 0, start);
        int to = text.IndexOf(end, from + start.Length, StringComparison.Ordinal);
        Assert.True(to >= 0, end);
        return text[(from + start.Length)..to];
    }

    private static async Task<string> Fetch(string path)
    {
        using TempFactoryRoot root = new();
        using ServerFactory factory = new(root.Path);
        using HttpClient client = factory.CreateClient();
        return await client.GetStringAsync(path);
    }

    [GeneratedRegex(@"(?<!function )copyBoardStatus\(\);")]
    private static partial Regex CopyCall();

    [GeneratedRegex(@"(?m)^  ([A-Za-z0-9]+): ")]
    private static partial Regex TextKey();
}
