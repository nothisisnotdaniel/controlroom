using System.Text.RegularExpressions;

namespace ControlRoom.Server.Tests;

/// <summary>The factory estimate on a backlog row and on the story page (docs/estimates.md), checked in the served
/// <c>app.js</c> and <c>room.css</c> as text with whitespace collapsed (there is no JS test runtime). The rendered
/// texts are checked by hand with <c>Browser/estimate.html</c>, which runs the real functions against canned
/// answers.</summary>
public sealed partial class EstimateWebAppTests : IClassFixture<EmptyRootServer>
{
    private readonly EmptyRootServer server;

    public EstimateWebAppTests(EmptyRootServer server)
    {
        this.server = server;
    }

    [Fact]
    public async Task Row_ShowsTheMedianLineUnderTheTitle()
    {
        string js = await Fetch("/app.js");
        string row = Function(js, "renderNumberedLine(projectName, version, entry, number, position)");
        string line = Function(js, "estimateLine(estimate)");

        Assert.Contains("item.appendChild(head); const estimate = readEstimate(entry.estimate); if (estimate !== null) { "
            + "item.appendChild(estimateLine(estimate)); }", row, StringComparison.Ordinal);
        Assert.Contains("const parts = [\"~\" + minutesText(estimate.runtime.median) + Texts.minutes];", line,
            StringComparison.Ordinal);
        Assert.Contains("if (estimate.tokens !== null) { parts.push(\"~\" + tokensText(estimate.tokens.median) + Texts.tokens); }",
            line, StringComparison.Ordinal);
        Assert.Contains("parts.push(estimate.jobs + (estimate.jobs === 1 ? Texts.job : Texts.jobs));", line,
            StringComparison.Ordinal);
        Assert.Contains("const line = element(\"span\", \"estimate\"); "
            + "line.appendChild(element(\"span\", \"visually-hidden\", Texts.estimate)); "
            + "line.append(parts.join(\" · \")); return line;", line, StringComparison.Ordinal);
        Assert.Contains("minutes: \" min\", tokens: \" tokens\", job: \" job\", jobs: \" jobs\",", Collapse(js),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Story_ShowsTheRangesAndTheGroup()
    {
        string js = await Fetch("/app.js");
        string line = Function(js, "storyEstimate(estimate)");
        string range = Function(js, "rangeText(range, format)");
        string flat = Collapse(js);

        Assert.Contains("const parts = [rangeText(estimate.runtime, minutesText) + Texts.minutes];", line,
            StringComparison.Ordinal);
        Assert.Contains("if (estimate.tokens !== null) { parts.push(rangeText(estimate.tokens, tokensText) + Texts.tokens); }",
            line, StringComparison.Ordinal);
        Assert.Contains("(estimate.jobs === 1 ? group.one : group.many)", line, StringComparison.Ordinal);
        Assert.Contains("element(\"p\", \"story-estimate\", Texts.estimate + parts.join(\" · \"))", line,
            StringComparison.Ordinal);
        Assert.Contains("const low = format(range.p25); const high = format(range.p75); "
            + "return low === high ? low : low + Texts.estimateTo + high;", range, StringComparison.Ordinal);
        Assert.Contains("estimate: \"Estimate: \", estimateFrom: \"from \", estimateTo: \" to \",", flat,
            StringComparison.Ordinal);
        Assert.Contains("\"project+category\": { one: \"similar job in this project\", many: \"similar jobs in this project\" }, "
            + "category: { one: \"similar job\", many: \"similar jobs\" }, all: { one: \"job\", many: \"jobs\" },",
            flat, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Reader_GivesNullForAMissingOrMalformedEstimate()
    {
        string js = await Fetch("/app.js");
        string read = Function(js, "readEstimate(value)");
        string range = Function(js, "readEstimateRange(value)");

        Assert.Contains("if (!isObject(value) || typeof value.group !== \"string\" "
            + "|| !Object.hasOwn(EstimateGroups, value.group) || !Number.isInteger(value.jobs) || value.jobs < 1) { return null; }",
            read, StringComparison.Ordinal);
        Assert.Contains("const tokens = value.tokens === null ? null : readEstimateRange(value.tokens); "
            + "if (runtime === null || (tokens === null && value.tokens !== null)) { return null; }", read,
            StringComparison.Ordinal);
        Assert.Contains("if (!isObject(value)) { return null; }", range, StringComparison.Ordinal);
        Assert.Contains("if (![p25, median, p75].every(Number.isInteger) || p25 < 0 || p25 > median || median > p75) { return null; }",
            range, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Numbers_AreRoundedToMinutesAndThousandsOrMillions()
    {
        string js = await Fetch("/app.js");

        Assert.Contains("return String(Math.max(1, Math.round(seconds / 60)));", Function(js, "minutesText(seconds)"),
            StringComparison.Ordinal);
        Assert.Contains("return tokens >= 999500 ? String(Math.round(tokens / 100000) / 10) + \"M\" "
            + ": String(Math.max(1, Math.round(tokens / 1000))) + \"k\";", Function(js, "tokensText(tokens)"),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task EveryBacklogsAnswer_UpdatesTheKeptEstimates()
    {
        string js = await Fetch("/app.js");
        string keep = Function(js, "keepEstimates(data, request)");

        Assert.Contains("const data = await response.json(); keepEstimates(data, request); "
            + "keepBoardProjects(data, request); return data;",
            Function(js, "fetchBacklogs()"), StringComparison.Ordinal);
        Assert.Contains("if (request < estimatesFrom) { return; }", keep, StringComparison.Ordinal);
        Assert.Contains("keptEstimates = kept; estimatesFrom = request;", keep, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Story_DrawsTheKeptLineAndReadsTheBacklogsOnEachLoadAndRefresh()
    {
        string js = await Fetch("/app.js");
        string update = Function(js, "updateStoryEstimate(target)");

        Assert.Contains("const article = renderStoryArticle(data); placeStoryEstimate(article, target);",
            Function(js, "showLoadedStory(target, data, focusTitle)"), StringComparison.Ordinal);
        Assert.Contains("placeStoryEstimate(article, target); old.replaceWith(article);", Function(js, "refreshStory()"),
            StringComparison.Ordinal);
        Assert.Contains("showLoadedStory(target, data, true); await updateStoryEstimate(target);",
            Function(js, "loadStory(target)"), StringComparison.Ordinal);
        Assert.Contains("showLoadedStory(target, data, focusTitle); return updateStoryEstimate(target);",
            Function(js, "retryStory(target)"), StringComparison.Ordinal);
        Assert.Contains("window.scrollTo(0, scroll); return updateStoryEstimate(target);", Function(js, "refreshStory()"),
            StringComparison.Ordinal);
        Assert.Contains("try { await fetchBacklogs(); } catch { return false; } "
            + "if (request !== storyRequest || currentView !== \"story\") { return true; }", update,
            StringComparison.Ordinal);
        Assert.Contains("if (old !== null) { old.remove(); }", Function(js, "placeStoryEstimate(article, target)"),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Story_PlacesTheLineAfterTheLastHeaderChip()
    {
        // Last header part first, with #188's severity pill between the category and the status.
        Assert.Contains("for (const part of [\".story-position\", \".status-chip\", \".severity-pill\", \".category-chip\", "
            + "\".story-title\"]) {", Function(await Fetch("/app.js"), "placeStoryEstimate(article, target)"),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Signature_HasTheEstimates()
    {
        string signature = Function(await Fetch("/app.js"), "planSignature(project)");

        Assert.Contains("const estimates = [...asList(project.open), ...asList(project.approval)] "
            + ".map((entry) => [asNumber(entry && entry.number), readEstimate(entry && entry.estimate)]);", signature,
            StringComparison.Ordinal);
        Assert.Contains("stop, claims, estimates]);", signature, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RoomCss_StylesBothLinesMuted()
    {
        string css = Collapse(await Fetch("/room.css"));

        Assert.Contains(".estimate { display: block; margin-top: 2px; color: var(--muted);", css, StringComparison.Ordinal);
        Assert.Contains(".story .story-estimate { margin: -4px 0 12px; color: var(--muted);", css, StringComparison.Ordinal);
        Assert.DoesNotMatch("estimate \\{[^}]*nowrap", css);
    }

    [Fact]
    public void Docs_ShowTheAllJobsTextsAndTheHiddenLabel()
    {
        string docs = Collapse(File.ReadAllText(Path.Combine(RepoCopy.RepoFolder(), "docs", "estimates.md")));

        Assert.Contains("| `all` | `jobs` |", docs, StringComparison.Ordinal);
        Assert.Contains("`from 1 job`", docs, StringComparison.Ordinal);
        Assert.Contains("`from 5 jobs`", docs, StringComparison.Ordinal);
        Assert.Contains("hidden `Estimate: `", docs, StringComparison.Ordinal);
    }

    private static string Function(string js, string signature)
    {
        string start = "function " + signature + " {";
        int from = js.IndexOf(start, StringComparison.Ordinal);
        Assert.True(from >= 0, "app.js has no " + start);
        int to = js.IndexOf("\n}\n", from, StringComparison.Ordinal);
        Assert.True(to > from);
        return Collapse(js[from..to]);
    }

    private static string Collapse(string text)
    {
        return Whitespace().Replace(text, " ");
    }

    private async Task<string> Fetch(string path)
    {
        using HttpClient client = server.Factory.CreateClient();
        return (await client.GetStringAsync(path)).ReplaceLineEndings("\n");
    }

    [GeneratedRegex("\\s+")]
    private static partial Regex Whitespace();
}
