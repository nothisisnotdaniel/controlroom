using System.Text.RegularExpressions;

namespace ControlRoom.Server.Tests;

/// <summary>Checks the plan usage card (#26): <c>usage.js</c> and its place in <c>index.html</c>, <c>app.js</c>,
/// <c>board.js</c>, <c>room.css</c> and <c>room.js</c> as the served text (there is no JS test runtime, as in
/// <see cref="WeekWebAppTests"/>). The card itself is checked by hand with <c>Browser/usage-card.html</c> and in a
/// browser in light and dark mode.</summary>
public sealed partial class UsageWebAppTests
{
    private static readonly string[] Scripts =
    [
        "/room.js", "/token.js", "/board.js", "/act.js", "/push.js", "/edit.js", "/counts.js", "/search.js",
        "/capture.js", "/history.js", "/doctor.js", "/status.js", "/releases.js", "/week.js", "/usage.js", "/live.js",
        "/app.js",
    ];

    [Fact]
    public async Task IndexHtml_PutsTheCardInTheBoardAfterTheUpdateBannerAndBeforeTheBoardBar()
    {
        string html = await Fetch("/index.html");

        Assert.Contains(
            "  <main id=\"board\" hidden>\n"
            + "    <section class=\"update\" id=\"update\" role=\"status\" hidden></section>\n"
            + "    <section class=\"usage-card\" id=\"usage-card\" aria-labelledby=\"usage-title\" hidden>\n"
            + "      <h2 class=\"usage-title\" id=\"usage-title\">Plan usage</h2>\n"
            + "      <div class=\"usage-body\" id=\"usage-body\"></div>\n"
            + "    </section>\n"
            + "    <div class=\"board-bar\">\n",
            html, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(html, "id=\"usage-card\""));
    }

    [Fact]
    public async Task IndexHtml_LoadsUsageJsAfterWeekJsAndBeforeLiveJs()
    {
        string html = await Fetch("/index.html");

        Assert.Equal(Scripts, ScriptSource().Matches(html).Select(match => match.Groups[1].Value));
        Assert.Equal(17, ScriptTag().Matches(html).Count);
    }

    [Fact]
    public async Task IndexHtml_KeepsThreeTabLinksPlusMoreAndThreeMenuLinks()
    {
        string html = await Fetch("/index.html");

        string nav = Between(html, "<nav class=\"nav tab-bar\"", "</nav>");
        Assert.Equal(3, Regex.Matches(nav, "<a ").Count);
        Assert.Single(Regex.Matches(nav, "id=\"tab-more\""));
        string menu = Between(html, "<div class=\"tab-more-menu\" id=\"tab-more-menu\" hidden>", "</div>");
        Assert.Equal(3, Regex.Matches(menu, "<a ").Count);
        Assert.DoesNotContain("#usage", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AppJs_AddsNoViewOrRouteAndShowsTheCardOnEveryBoardShow()
    {
        string app = await Fetch("/app.js");

        Assert.Contains(
            "const Views = [\"backlogs\", \"board\", \"capture\", \"history\", \"doctor\", \"week\", \"job\", \"story\"];",
            app, StringComparison.Ordinal);
        Assert.Contains("  if (next === \"board\") {\n    showBoard();\n    showUsage();\n    return;\n  }", app,
            StringComparison.Ordinal);
        Assert.DoesNotContain("\"usage\"", app, StringComparison.Ordinal);
        Assert.DoesNotContain("#usage", app, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UsageJs_HasTheFixedTexts()
    {
        string js = await Fetch("/usage.js");

        Assert.Contains(
            "const UsageTexts = {\n"
            + "  title: \"Plan usage\",\n"
            + "  fiveHour: \"5-hour: \",\n"
            + "  weekly: \"Weekly: \",\n"
            + "  used: \"% used\",\n"
            + "  resets: \" · resets \",\n"
            + "  noData: \"no data\",\n"
            + "  asOf: \"As of \",\n"
            + "  ago: \" ago\",\n"
            + "  none: \"No usage data yet\",\n"
            + "  failed: \"Usage unavailable.\",\n"
            + "};",
            js, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UsageJs_BuildsTheLinesWithTextContentFromUsageTexts()
    {
        string js = await Fetch("/usage.js");

        Assert.Contains("    line.textContent = label + UsageTexts.noData;", js, StringComparison.Ordinal);
        Assert.Contains("  let text = label + window.percent + UsageTexts.used;", js, StringComparison.Ordinal);
        Assert.Contains("    text += UsageTexts.resets + formatTime(window.resets, false);", js, StringComparison.Ordinal);
        Assert.Contains("      usageLine(UsageTexts.fiveHour, state.fiveHour),\n"
            + "      usageLine(UsageTexts.weekly, state.sevenDay),\n", js, StringComparison.Ordinal);
        Assert.Contains(
            "usageText(\"usage-age\", UsageTexts.asOf + formatDuration(state.ageSeconds) + UsageTexts.ago)",
            js, StringComparison.Ordinal);
        Assert.Contains("document.getElementById(\"usage-title\").textContent = UsageTexts.title;", js,
            StringComparison.Ordinal);
        Assert.DoesNotContain("innerHTML", js, StringComparison.Ordinal);
        Assert.DoesNotContain("insertAdjacentHTML", js, StringComparison.Ordinal);
        Assert.DoesNotContain("outerHTML", js, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UsageJs_ShowsTheNoDataTextForUsageNullAndTheFailedTextOtherwise()
    {
        string js = await Fetch("/usage.js");

        Assert.Contains("  if (usage === null) {\n    return \"none\";\n  }", js, StringComparison.Ordinal);
        Assert.Contains("  if (state === \"none\") {\n    body.replaceChildren(usageText(\"usage-none\", UsageTexts.none));",
            js, StringComparison.Ordinal);
        Assert.Contains("body.replaceChildren(usageText(\"usage-failed\", UsageTexts.failed));", js,
            StringComparison.Ordinal);
        Assert.Contains("  let state = \"failed\";", js, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UsageJs_FetchesOnShowAndOnTheLiveHookAtMostOncePerMinuteNeverWithTheTokenView()
    {
        string js = await Fetch("/usage.js");

        Assert.Contains("const UsageApi = \"/api/usage\";", js, StringComparison.Ordinal);
        Assert.Contains("const UsageRefreshMs = 60000;", js, StringComparison.Ordinal);
        Assert.Single(AuthFetchCall().Matches(js));
        Assert.Contains("authFetch(UsageApi, { cache: \"no-store\" })", js, StringComparison.Ordinal);
        Assert.Contains("async function loadUsage() {\n  if (tokenViewShown()) {\n    return;\n  }\n"
            + "  usageRequest += 1;\n  const request = usageRequest;\n", js, StringComparison.Ordinal);
        Assert.Contains("  if (request !== usageRequest) {\n    return;\n  }\n  renderUsage(state);", js,
            StringComparison.Ordinal);
        Assert.Contains("function showUsage() {\n  loadUsage();\n}", js, StringComparison.Ordinal);
        Assert.Contains("  return !tokenViewShown() && !document.getElementById(\"board\").hidden;", js,
            StringComparison.Ordinal);
        Assert.Contains(
            "roomKitHooks.on(\"liveChecked\", () => {\n"
            + "  if (usageBoardShown() && (usageFetchedAt === null || Date.now() - usageFetchedAt >= UsageRefreshMs)) {\n"
            + "    loadUsage();\n  }\n",
            js, StringComparison.Ordinal);
        Assert.DoesNotContain("setInterval", js, StringComparison.Ordinal);
        Assert.DoesNotContain("setTimeout", js, StringComparison.Ordinal);
    }

    [Fact]
    public async Task BoardJs_NeverNamesTheCardAndRendersOnlyIntoBoardContent()
    {
        string board = await Fetch("/board.js");

        Assert.DoesNotContain("usage", board, StringComparison.OrdinalIgnoreCase);
        // No write to main#board itself: every board render goes into #board-content.
        Assert.DoesNotMatch(BoardItselfWritten(), board);
        Assert.Contains("getElementById(\"board-content\")", board, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RoomCss_StylesTheCardWithThemeColours()
    {
        string css = await Fetch("/room.css");

        string card = Between(css, "\n.usage-card {", "}");
        Assert.Contains("  border: 1px solid var(--line);", card, StringComparison.Ordinal);
        Assert.Contains("  background: var(--card);", card, StringComparison.Ordinal);
        Assert.Contains("\n.usage-card[hidden] {\n  display: none;\n}", css, StringComparison.Ordinal);
        Assert.Contains("  color: var(--muted);", Between(css, "\n.usage-age {", "}"), StringComparison.Ordinal);
        Assert.Contains("  color: var(--error);", Between(css, "\n.usage-failed {", "}"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task RoomJs_HasCacheVersionV38AndUsageJsInTheShellAfterWeekJs()
    {
        string room = await Fetch("/room.js");

        Assert.Contains("const CacheVersion = \"v39\";", room, StringComparison.Ordinal);
        Assert.Contains("  \"/week.js\",\n  \"/usage.js\",\n  \"/live.js\",\n", room, StringComparison.Ordinal);
    }

    private static string Between(string text, string start, string end)
    {
        int from = text.IndexOf(start, StringComparison.Ordinal);
        Assert.True(from >= 0, "missing: " + start);
        int to = text.IndexOf(end, from + start.Length, StringComparison.Ordinal);
        Assert.True(to >= 0, "no end after: " + start);
        return text[from..(to + end.Length)];
    }

    private static async Task<string> Fetch(string path)
    {
        using TempFactoryRoot root = new();
        using ServerFactory factory = new(root.Path);
        using HttpClient client = factory.CreateClient();
        return await client.GetStringAsync(path);
    }

    [GeneratedRegex("<script ")]
    private static partial Regex ScriptTag();

    [GeneratedRegex("<script src=\"([^\"]+)\" defer></script>")]
    private static partial Regex ScriptSource();

    [GeneratedRegex(@"authFetch\(")]
    private static partial Regex AuthFetchCall();

    [GeneratedRegex(@"getElementById\(""board""\)\s*\.\s*(replaceChildren|innerHTML|append|appendChild|prepend|replaceWith|insertBefore|textContent)")]
    private static partial Regex BoardItselfWritten();
}
