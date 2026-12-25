using System.Text.RegularExpressions;

namespace ControlRoom.Server.Tests;

/// <summary>Checks <c>week.js</c> (#192) and its hooks in <c>index.html</c>, <c>app.js</c>, <c>room.css</c> and
/// <c>room.js</c> as the served text (there is no JS test runtime, as in <see cref="DoctorWebAppTests"/>). The page
/// itself is checked by hand with <c>Browser/week-page.html</c> and at 375 px in light and dark mode.</summary>
public sealed partial class WeekWebAppTests
{
    private static readonly string[] Scripts =
    [
        "/room.js", "/token.js", "/board.js", "/act.js", "/push.js", "/edit.js", "/counts.js", "/search.js",
        "/capture.js", "/history.js", "/doctor.js", "/status.js", "/releases.js", "/week.js", "/usage.js", "/live.js", "/app.js",
    ];

    [Fact]
    public async Task IndexHtml_HasThisWeekFirstInTheMoreMenuAndTheWeekView()
    {
        string html = await Fetch("/index.html");

        const string Menu = "<div class=\"tab-more-menu\" id=\"tab-more-menu\" hidden>\n"
            + "    <a href=\"#week\" data-view=\"week\">This week</a>\n"
            + "    <a href=\"#history\" data-view=\"history\">History</a>\n";
        Assert.Contains(Menu, html, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(html, "href=\"#week\""));
        Assert.Contains("<main id=\"week\" hidden></main>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task IndexHtml_LoadsWeekJsAfterReleasesJsAndBeforeLiveJs()
    {
        string html = await Fetch("/index.html");

        Assert.Equal(
            Scripts,
            ScriptSource().Matches(html).Select(match => match.Groups[1].Value));
        Assert.Equal(17, ScriptTag().Matches(html).Count);
    }

    [Fact]
    public async Task AppJs_RoutesWeekHashesToTheWeekViewInTheMoreMenu()
    {
        string app = await Fetch("/app.js");

        Assert.Contains(
            "const Views = [\"backlogs\", \"board\", \"capture\", \"history\", \"doctor\", \"week\", \"job\", \"story\"];",
            app, StringComparison.Ordinal);
        Assert.Contains("  week: \"This week\",\n};", app, StringComparison.Ordinal);
        Assert.Contains("const MoreViews = new Set([\"week\", \"history\", \"doctor\"]);", app, StringComparison.Ordinal);
        Assert.Contains("  if (parseWeekHash(hash) !== null) {\n    return \"week\";\n  }", app, StringComparison.Ordinal);
        Assert.Contains("  if (next === \"week\") {\n    showWeek();\n    return;\n  }", app, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WeekJs_ParsesWeekAndWeekSlashYyyyww()
    {
        string js = await Fetch("/week.js");

        Assert.Contains("const WeekRoute = \"#week\";", js, StringComparison.Ordinal);
        Assert.Contains("const WeekPattern = /^[0-9]{4}(0[1-9]|[1-4][0-9]|5[0-3])$/;", js, StringComparison.Ordinal);
        string parse = Between(js, "function parseWeekHash(hash) {", "\n}\n");
        Assert.Contains("  if (hash === WeekRoute) {\n    return { week: null };\n  }", parse, StringComparison.Ordinal);
        Assert.Contains("  return WeekPattern.test(week) ? { week: week } : null;", parse, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WeekJs_ChoosingAWeekPushesItsHashAndLoadsIt()
    {
        string js = await Fetch("/week.js");

        string choose = Between(js, "function chooseWeek(week) {", "\n}\n");
        Assert.Contains("history.pushState(null, \"\", weekHash(week));", choose, StringComparison.Ordinal);
        Assert.Contains("loadWeek(week);", choose, StringComparison.Ordinal);
        Assert.Contains("  return WeekRoute + \"/\" + week;", js, StringComparison.Ordinal);
        Assert.Contains("select.addEventListener(\"change\", () => chooseWeek(select.value));", js,
            StringComparison.Ordinal);
        string show = Between(js, "function showWeek() {", "\n}\n");
        Assert.Contains("parseWeekHash(location.hash)", show, StringComparison.Ordinal);
        Assert.Contains("loadWeek(", show, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WeekJs_PickerIsPrevSelectNextWithLabelsAndDisabledEnds()
    {
        string js = await Fetch("/week.js");

        string picker = Between(js, "function renderWeekPicker(list) {", "\n}\n");
        Assert.Contains("element(\"button\", \"week-arrow week-prev\"", picker, StringComparison.Ordinal);
        Assert.Contains("element(\"select\", \"week-pick\")", picker, StringComparison.Ordinal);
        Assert.Contains("select.id = \"week-pick\";", picker, StringComparison.Ordinal);
        Assert.Contains("element(\"button\", \"week-arrow week-next\"", picker, StringComparison.Ordinal);
        Assert.Contains("  return [previous, select, next];", picker, StringComparison.Ordinal);
        Assert.Contains("previous.setAttribute(\"aria-label\", WeekTexts.previous);", picker, StringComparison.Ordinal);
        Assert.Contains("next.setAttribute(\"aria-label\", WeekTexts.next);", picker, StringComparison.Ordinal);
        Assert.Contains("  previous: \"Previous week\",\n  next: \"Next week\",", js, StringComparison.Ordinal);
        Assert.Contains(
            "  return entry.from + WeekTexts.dash + entry.to + (entry.current ? WeekTexts.current : \"\");", js,
            StringComparison.Ordinal);
        Assert.Contains("  current: \" (current)\",\n  dash: \" – \",", js, StringComparison.Ordinal);
        string neighbours = Between(js, "function weekNeighbours(list, shown) {", "\n}\n");
        Assert.Contains("previous: index > 0 ? list[index - 1].week : null,", neighbours, StringComparison.Ordinal);
        Assert.Contains("next: index < list.length - 1 ? list[index + 1].week : null,", neighbours,
            StringComparison.Ordinal);
        string apply = Between(js, "function applyWeekPicker(list, shown) {", "\n}\n");
        Assert.Contains("bar.querySelector(\"button.week-prev\").disabled = neighbours.previous === null;", apply,
            StringComparison.Ordinal);
        Assert.Contains("bar.querySelector(\"button.week-next\").disabled = neighbours.next === null;", apply,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task WeekJs_SectionsAndGroupsInOrderWithDoneTasksLast()
    {
        string js = await Fetch("/week.js");

        string plan = Between(js, "function renderWeekPlan(plan) {", "\n}\n");
        int goals = plan.IndexOf("WeekTexts.goals", StringComparison.Ordinal);
        int tasks = plan.IndexOf("WeekTexts.tasks", StringComparison.Ordinal);
        int releases = plan.IndexOf("WeekTexts.releases", StringComparison.Ordinal);
        Assert.True(goals > 0 && tasks > goals && releases > tasks);
        Assert.Contains(
            "const WeekOwners = [\n  { key: \"you\", label: \"You\" },\n  { key: \"collaborator\", label: \"Collaborator\" },\n"
            + "  { key: \"factory\", label: \"Factory\" },\n];", js, StringComparison.Ordinal);
        string groups = Between(js, "function renderWeekGroups(tasks) {", "\n}\n");
        Assert.Contains("for (const owner of WeekOwners) {", groups, StringComparison.Ordinal);
        Assert.Contains("    if (own.length === 0) {\n      continue;\n    }", groups, StringComparison.Ordinal);
        Assert.Contains(
            "  return own.filter((task) => task.status !== \"done\").concat(own.filter((task) => task.status === \"done\"));",
            js, StringComparison.Ordinal);
        Assert.Contains("task.status === \"done\" ? \"week-task week-done\" : \"week-task\"", js,
            StringComparison.Ordinal);
        Assert.Contains("  goal: { open: \"Open\", reached: \"Reached\", dropped: \"Dropped\" },", js,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task WeekJs_HasTheFixedStatusAndPageTexts()
    {
        string js = await Fetch("/week.js");

        string texts = Between(js, "const WeekTexts = {", "\n};\n");
        foreach (string text in new[]
        {
            "  noCurrent: \"No plan covers today.\",", "  noPlans: \"No weekly plans yet.\",",
            "  noPlan: \"No plan for that week.\",", "  failed: \"This week is unavailable.\",",
            "    done: \"Done\",", "    running: \"Running\",", "    waiting: \"Waiting on a person\",",
            "    blocked: \"Blocked\",", "    open: \"Open\",", "    missing: \"Missing item\",",
            "    released: \"Released\",", "    \"up-to-date\": \"Up to date\",", "    due: \"Due\",",
            "    missing: \"Unavailable\",", "  waitsFor: \"waits for \",", "  mergeOne: \"1 merge\",",
            "  merges: \" merges\",", "  since: \" since \",", "  noRelease: \", no release yet\",",
        })
        {
            Assert.Contains(text, texts, StringComparison.Ordinal);
        }

        string load = Between(js, "async function loadWeek(week) {", "\n}\n");
        Assert.Contains("showWeekStatus(weekFailedText(status, reason), weekFailedClass(status, reason));", load,
            StringComparison.Ordinal);
        string failed = Between(js, "function weekFailedText(status, reason) {", "\n}\n");
        Assert.Contains("if (status === 404) {\n    return WeekTexts.noPlan;\n  }", failed, StringComparison.Ordinal);
        Assert.Contains("  return WeekTexts.failed;\n}", failed, StringComparison.Ordinal);
        Assert.Contains("list.length === 0 ? WeekTexts.noPlans : WeekTexts.noCurrent", load, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WeekJs_StatusSpansAndStoryLinks()
    {
        string js = await Fetch("/week.js");

        Assert.Contains("const WeekStatusClass = { goal: \"week-goal-\", task: \"week-\", release: \"week-release-\" };",
            js, StringComparison.Ordinal);
        string task = Between(js, "function renderWeekTask(task) {", "\n}\n");
        Assert.Contains("element(\"span\", \"week-chip week-status \" + WeekStatusClass.task + task.status,", task,
            StringComparison.Ordinal);
        Assert.Contains("WeekTexts.task[task.status]", task, StringComparison.Ordinal);
        Assert.Contains("const link = element(\"a\", \"week-task-text\", task.text);", task, StringComparison.Ordinal);
        Assert.Contains("link.href = weekStoryHash(ref);", task, StringComparison.Ordinal);
        Assert.Contains("element(\"span\", \"week-waits\", WeekTexts.waitsFor)", task, StringComparison.Ordinal);
        Assert.Contains("const WeekRefPattern = /^([A-Za-z0-9_][A-Za-z0-9_.-]*)#([0-9]{1,6})$/;", js,
            StringComparison.Ordinal);
        Assert.Contains("  return \"#story/\" + encodeURIComponent(match[1]) + \"/\" + Number(match[2]);", js,
            StringComparison.Ordinal);
        // Only a known status becomes a class name or a text: an unknown one makes the plan unreadable.
        Assert.Contains("!Object.hasOwn(WeekTexts.task, task.status)", js, StringComparison.Ordinal);
        Assert.Contains("!Object.hasOwn(WeekTexts.release, release.status)", js, StringComparison.Ordinal);
        Assert.Contains("!Object.hasOwn(WeekTexts.goal, goal.status)", js, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WeekJs_ReleaseLinesShowVersionStatusAndMerges()
    {
        string js = await Fetch("/week.js");

        string release = Between(js, "function renderWeekRelease(release) {", "\n}\n");
        Assert.Contains("WeekTexts.version + release.version", release, StringComparison.Ordinal);
        Assert.Contains("WeekTexts.release[release.status]", release, StringComparison.Ordinal);
        string merges = Between(js, "function weekMergesText(release) {", "\n}\n");
        Assert.Contains("  if (release.mergesSince === null) {\n    return \"\";\n  }", merges, StringComparison.Ordinal);
        Assert.Contains(
            "release.mergesSince === 1 ? WeekTexts.mergeOne : String(release.mergesSince) + WeekTexts.merges", merges,
            StringComparison.Ordinal);
        Assert.Contains(
            "release.lastTag === null ? count + WeekTexts.noRelease : count + WeekTexts.since + release.lastTag", merges,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task WeekJs_SetsTextOnlyAndFetchesOnlyOnShowAndWeekChange()
    {
        string js = await Fetch("/week.js");
        string app = await Fetch("/app.js");

        Assert.DoesNotContain("innerHTML", js, StringComparison.Ordinal);
        Assert.DoesNotContain("insertAdjacentHTML", js, StringComparison.Ordinal);
        Assert.DoesNotContain("setInterval", js, StringComparison.Ordinal);
        Assert.DoesNotContain("setTimeout", js, StringComparison.Ordinal);
        Assert.DoesNotContain("roomKitHooks", js, StringComparison.Ordinal);
        Assert.DoesNotContain("Week", Between(app, "roomKitHooks.on(\"jobCounts\"", "onTokenSaved("),
            StringComparison.Ordinal);
        Assert.Single(AuthFetchCall().Matches(js));
        Assert.Contains(
            "await authFetch(week === null ? WeekApi : WeekApi + \"?week=\" + week, { cache: \"no-store\" });", js,
            StringComparison.Ordinal);
        // loadWeek is called only by showWeek (each show of #week) and chooseWeek (each week change).
        Assert.Equal(3, Regex.Matches(js, @"loadWeek\(").Count);
        string load = Between(js, "async function loadWeek(week) {", "\n}\n");
        Assert.Contains("  weekRequest += 1;\n  const request = weekRequest;", load, StringComparison.Ordinal);
        Assert.Contains("  if (request !== weekRequest) {\n    return true;\n  }", load, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WeekJs_RefreshKeepsTheWeekAndNeverReplacesAFocusedPicker()
    {
        string js = await Fetch("/week.js");

        string apply = Between(js, "function applyWeekPicker(list, shown) {", "\n}\n");
        Assert.Contains(
            "if (!weekPickerMatches(select, list) && !bar.contains(document.activeElement)) {", apply,
            StringComparison.Ordinal);
        Assert.Contains("bar.replaceChildren(...renderWeekPicker(list));", apply, StringComparison.Ordinal);
        string show = Between(js, "function showWeek() {", "\n}\n");
        Assert.Contains("loadWeek(target === null ? null : target.week);", show, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RoomCss_HasTheWeekStyles()
    {
        string css = await Fetch("/room.css");

        foreach (string selector in new[]
        {
            ".week-bar {", ".week-arrow {", ".week-arrow:disabled {", ".week-pick {", ".week-section {",
            ".week-list {", ".week-chip {", ".week-waiting {", ".week-blocked,", ".week-missing,",
        })
        {
            Assert.Contains("\n" + selector, css, StringComparison.Ordinal);
        }

        // Done tasks are dimmed with the muted colour (no opacity, which would break 4.5:1 contrast).
        Assert.Contains(".week-done,\n.week-done a.week-task-text {\n  color: var(--muted);\n}", css,
            StringComparison.Ordinal);
        Assert.DoesNotContain("opacity", css[css.IndexOf(".week-bar {", StringComparison.Ordinal)..],
            StringComparison.Ordinal);
        Assert.Contains("  font-size: 16px;", Between(css, ".week-pick {", "}"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task RoomJs_HasCacheVersionV30AndWeekJsInTheShell()
    {
        string room = await Fetch("/room.js");

        Assert.Contains("const CacheVersion = \"v40\";", room, StringComparison.Ordinal);
        Assert.Contains("  \"/releases.js\",\n  \"/week.js\",\n  \"/usage.js\",\n  \"/live.js\",\n", room, StringComparison.Ordinal);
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
}
