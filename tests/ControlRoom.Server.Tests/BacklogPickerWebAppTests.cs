using System.Net;

namespace ControlRoom.Server.Tests;

/// <summary>Checks the Project picker on Backlogs in <c>app.js</c> and <c>app.css</c> as text (there is no JS test
/// runtime): the picker's markup, the stored choice and its fallback, the hidden state of each section, the change
/// listener, the story route hook and the live refresh rule. The app.js checks match statements with whitespace
/// collapsed to one space (<see cref="FetchAppJs"/>), never its line breaks or indentation. The layout is checked by
/// hand.</summary>
public sealed class BacklogPickerWebAppTests
{
    [Fact]
    public async Task AppJs_PickerIsALabelledSelectOfAllProjectsThenTheReadableProjects()
    {
        string app = await FetchAppJs();
        string picker = FunctionText(app, "function renderBacklogPicker() {");
        string fill = FunctionText(app, "function fillBacklogPicker(select) {");
        string names = FunctionText(app, "function readableNames(projects) {");

        Assert.Contains("project: \"Project\",", app, StringComparison.Ordinal);
        Assert.Contains("const picker = element(\"div\", \"backlog-picker\");", picker, StringComparison.Ordinal);
        Assert.Contains("const label = element(\"label\", null, Texts.project);", picker, StringComparison.Ordinal);
        Assert.Contains("label.htmlFor = \"backlog-project\";", picker, StringComparison.Ordinal);
        Assert.Contains("select.id = \"backlog-project\";", picker, StringComparison.Ordinal);
        Assert.Contains("project && project.readable === true", names, StringComparison.Ordinal);
        Assert.Contains("allProjects: \"All projects\",", app, StringComparison.Ordinal);
        Assert.Contains("const options = [\"\", ...readableProjects].map((name) => {", fill, StringComparison.Ordinal);
        Assert.Contains("option.value = name;", fill, StringComparison.Ordinal);
        Assert.Contains("option.textContent = name === \"\" ? Texts.allProjects : name;", fill, StringComparison.Ordinal);
        Assert.Contains("select.replaceChildren(...options); select.value = chosenBacklogProject();", fill,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task AppJs_PickerSitsUnderTheSearchFormOnlyWhenAProjectIsReadable()
    {
        string app = await FetchAppJs();
        string showProjects = FunctionText(app, "function showProjects(projects) {");
        string show = FunctionText(app, "function show(nodes) {");
        string update = FunctionText(app, "function updateBacklogPicker() {");
        string load = FunctionText(app, "async function load() {");

        Assert.Contains("readableProjects = readableNames(projects);", showProjects, StringComparison.Ordinal);
        Assert.Contains("show(sections); applyBacklogChoice();", showProjects, StringComparison.Ordinal);
        Assert.Contains("box.after(...nodes); updateBacklogPicker(); }", show, StringComparison.Ordinal);
        Assert.Contains("const picker = box.querySelector(\":scope > .backlog-picker\"); "
            + "if (readableProjects.length === 0 "
            + "|| document.querySelector(\"#backlogs > section.project\") === null) { "
            + "if (picker !== null) { picker.remove(); } return; }", update, StringComparison.Ordinal);
        Assert.Equal(1, CountOf(app, "form.after(renderBacklogPicker());"));
        Assert.Equal(2, CountOf(app, "renderBacklogPicker()")); // its declaration and the one call
        Assert.Contains("showProjects(projects);", load, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AppJs_AllProjectsHidesNoSection_AndASingleProjectAllOthers()
    {
        string app = await FetchAppJs();
        string render = FunctionText(app, "function renderProject(project) {");
        string hidden = FunctionText(app, "function backlogSectionHidden(name) {");

        int set = render.IndexOf("section.hidden = backlogSectionHidden(name);", StringComparison.Ordinal);
        int unreadable = render.IndexOf("Texts.unreadable", StringComparison.Ordinal);
        Assert.True(set >= 0 && unreadable > set);
        Assert.Contains("const chosen = chosenBacklogProject();", hidden, StringComparison.Ordinal);
        Assert.Contains("return chosen !== \"\" && name !== chosen;", hidden, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AppJs_ChoiceIsStoredSafelyAndFallsBackToAllProjectsWithoutStoring()
    {
        string app = await FetchAppJs();
        string read = FunctionText(app, "function storedBacklogProject() {");
        string write = FunctionText(app, "function storeBacklogProject(name) {");
        string chosen = FunctionText(app, "function chosenBacklogProject() {");

        Assert.Contains("const BacklogProjectKey = \"controlroom-backlog-project\";", app, StringComparison.Ordinal);
        Assert.Contains("try { return localStorage.getItem(BacklogProjectKey); } catch { return null;",
            read, StringComparison.Ordinal);
        Assert.Contains("try { localStorage.setItem(BacklogProjectKey, name); } catch {", write,
            StringComparison.Ordinal);
        Assert.Equal(1, Count(read, "localStorage."));
        Assert.Equal(1, Count(write, "localStorage."));
        Assert.Equal(2, Count(app, "BacklogProjectKey)") + Count(app, "BacklogProjectKey, "));
        Assert.Contains("if (stored !== null && readableProjects.includes(stored)) { return stored; } return \"\"; }", chosen,
            StringComparison.Ordinal);
        Assert.DoesNotContain("setItem", chosen, StringComparison.Ordinal);
        Assert.DoesNotContain("storeBacklogProject", chosen, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AppJs_ChangeStoresTheNameAndTogglesSectionsWithoutAFetch()
    {
        string app = await FetchAppJs();
        string listener = Between(app, "select.addEventListener(\"change\", () => {", "});");
        string apply = FunctionText(app, "function applyBacklogChoice() {");

        Assert.Contains("storeBacklogProject(select.value);", listener, StringComparison.Ordinal);
        Assert.Contains("applyBacklogChoice();", listener, StringComparison.Ordinal);
        Assert.Contains("for (const section of document.querySelectorAll(\"#backlogs > section.project\")) {", apply,
            StringComparison.Ordinal);
        Assert.Contains("section.hidden = backlogSectionHidden(section.dataset.project);", apply,
            StringComparison.Ordinal);
        Assert.DoesNotContain("fetchBacklogs(", listener + apply, StringComparison.Ordinal);
        Assert.DoesNotContain("renderProject(", listener + apply, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AppJs_StoryRouteChoosesItsProjectWhenReadable_AndKeepsAllProjects()
    {
        string app = await FetchAppJs();
        string route = FunctionText(app, "function route() {");
        string choose = FunctionText(app, "function chooseBacklogProject(name) {");

        Assert.Contains(
            "if (next === \"story\") { window.scrollTo(0, 0); const target = parseStoryHash(location.hash); "
            + "if (target !== null && !openedFromList) { chooseBacklogProject(target.project); } loadStory(target);",
            route, StringComparison.Ordinal);
        int check = choose.IndexOf(
            "if (chosenBacklogProject() === \"\" || !readableProjects.includes(name)) { return;", StringComparison.Ordinal);
        int store = choose.IndexOf("storeBacklogProject(name);", StringComparison.Ordinal);
        Assert.True(check >= 0 && store > check);
        Assert.Contains("applyBacklogChoice();", choose, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AppJs_LiveRefreshKeepsTheChoiceAndRebuildsOptionsOnlyWhenNamesChangeAndNotWhileFocused()
    {
        string app = await FetchAppJs();
        string refresh = FunctionText(app, "async function refreshBacklogs(names) {");
        string update = FunctionText(app, "function updateBacklogPicker() {");

        Assert.Contains("readableProjects = readableNames(projects);", refresh, StringComparison.Ordinal);
        Assert.Contains("updateBacklogPicker(); applyBacklogChoice();", refresh, StringComparison.Ordinal);
        Assert.Contains("} else if (previous) { previous.after(next); } else { backlogSearchBox().after(next); }", refresh,
            StringComparison.Ordinal);
        Assert.Contains("if (picker === null) { const form = box.querySelector(\":scope > .search-form\"); "
            + "if (form !== null) { form.after(renderBacklogPicker()); } return; }", update, StringComparison.Ordinal);
        Assert.Contains("const names = Array.from(select.options, (option) => option.value).slice(1);", update,
            StringComparison.Ordinal);
        int focus = update.IndexOf("if (document.activeElement === select) { return;", StringComparison.Ordinal);
        int compare = update.IndexOf("if (JSON.stringify(names) !== JSON.stringify(readableProjects)) {",
            StringComparison.Ordinal);
        int fill = update.IndexOf("fillBacklogPicker(select);", StringComparison.Ordinal);
        Assert.True(focus >= 0 && compare > focus && fill > compare);
        Assert.Contains("document.activeElement !== select", FunctionText(app, "function applyBacklogChoice() {"),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task AppJs_StoryLinksStayBuiltWithStoryHash()
    {
        string app = await FetchAppJs();

        Assert.Contains("function storyHash(project, number) { return StoryRoute + encodeURIComponent(project) + \"/\" + number;",
            app, StringComparison.Ordinal);
        Assert.Contains("link.href = storyHash(projectName, number);", app, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AppJsAndCss_PickerIsTextOnlyAnd16pxWithThemeColours()
    {
        using TempFactoryRoot root = new();
        using ServerFactory factory = new(root.Path);
        using HttpClient client = factory.CreateClient();
        using HttpResponseMessage response = await client.GetAsync("/app.js");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string app = await response.Content.ReadAsStringAsync();
        string css = await client.GetStringAsync("/app.css");
        string rule = Between(css, ".backlog-picker select {", "}");

        Assert.DoesNotContain("innerHTML", app, StringComparison.Ordinal);
        Assert.Contains("font-size: 16px;", rule, StringComparison.Ordinal);
        Assert.Contains("background: var(--bg);", rule, StringComparison.Ordinal);
        Assert.Contains("color: var(--fg);", rule, StringComparison.Ordinal);
        Assert.Contains("border: 1px solid var(--line);", rule, StringComparison.Ordinal);
        Assert.Contains(".backlog-picker {", css, StringComparison.Ordinal);
    }

    private static int Count(string text, string part)
    {
        int count = 0;
        for (int at = text.IndexOf(part, StringComparison.Ordinal); at >= 0;
             at = text.IndexOf(part, at + part.Length, StringComparison.Ordinal))
        {
            count += 1;
        }
        return count;
    }

    [Fact]
    public async Task AppJs_StoryRouteSetsTheChoiceOnlyWhenNotOpenedFromTheList()
    {
        string app = await FetchAppJs();
        string route = FunctionText(app, "function route() {");

        Assert.Contains("if (target !== null && !openedFromList) { chooseBacklogProject(target.project);", route,
            StringComparison.Ordinal);
        Assert.Equal(1, CountOf(route, "chooseBacklogProject("));
        Assert.Equal(1, CountOf(app, "chooseBacklogProject(target.project)"));
    }

    [Fact]
    public async Task AppJs_BackFromAListStoryTakesHistoryBackAndTheBrowserBackTakesTheSameRoute()
    {
        string app = await FetchAppJs();
        string back = FunctionText(app, "function goBack() {");
        string route = FunctionText(app, "function route() {");

        Assert.Contains("if (openedFromList) { history.back(); return;", back, StringComparison.Ordinal);
        Assert.DoesNotContain("chooseBacklogProject(", back, StringComparison.Ordinal);
        Assert.Contains("window.scrollTo(0, listScroll);", route, StringComparison.Ordinal);
        Assert.Contains("window.addEventListener(\"hashchange\", route);", app, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AppJs_OpenedFromListResetsOnlyWhenLeavingTheStoryView()
    {
        string app = await FetchAppJs();
        string route = FunctionText(app, "function route() {");

        Assert.Contains("if (next !== \"story\") { storyRequest += 1; openedFromList = false;", route,
            StringComparison.Ordinal);
        Assert.Equal(1, CountOf(route, "openedFromList = false;"));
    }

    [Fact]
    public async Task AppJs_ChoiceFallsBackToAllProjectsNeverToAProject()
    {
        string app = await FetchAppJs();
        string chosen = FunctionText(app, "function chosenBacklogProject() {");

        Assert.Contains("if (stored !== null && readableProjects.includes(stored)) { return stored;", chosen,
            StringComparison.Ordinal);
        Assert.EndsWith("} return \"\"; }", chosen, StringComparison.Ordinal);
        Assert.DoesNotContain("readableProjects[0]", app, StringComparison.Ordinal);
    }

    /// <summary>#222 AC-4: search (RoomKit 0.8.0's search.js) follows the picker. syncSearchProject passes the shown
    /// project ("" for All projects) to setRoomKitSearchProject, only when it changed, and it runs on load, on a
    /// picker change, on a story link's choice and after a live refresh. Statements are matched with whitespace
    /// collapsed.</summary>
    [Fact]
    public async Task AppJs_SearchFollowsThePickerOnLoadChangeStoryLinkAndRefresh()
    {
        string app = await FetchAppJs();
        string sync = FunctionText(app, "function syncSearchProject() {");
        string picker = FunctionText(app, "function renderBacklogPicker() {");
        string showProjects = FunctionText(app, "function showProjects(projects) {");
        string choose = FunctionText(app, "function chooseBacklogProject(name) {");
        string refresh = FunctionText(app, "async function refreshBacklogs(names) {");

        Assert.Contains("const project = chosenBacklogProject();", sync, StringComparison.Ordinal);
        Assert.Contains("if (project === searchProjectPassed) { return; } searchProjectPassed = project; "
            + "setRoomKitSearchProject(project);", sync, StringComparison.Ordinal);
        Assert.Contains("let searchProjectPassed = null;", app, StringComparison.Ordinal);
        Assert.Equal(1, CountOf(app, "setRoomKitSearchProject("));
        Assert.Contains("show(sections); applyBacklogChoice(); syncSearchProject(); }", showProjects,
            StringComparison.Ordinal);
        Assert.Contains("storeBacklogProject(select.value); applyBacklogChoice(); syncSearchProject(); });", picker,
            StringComparison.Ordinal);
        Assert.Contains("storeBacklogProject(name); applyBacklogChoice(); syncSearchProject(); }", choose,
            StringComparison.Ordinal);
        Assert.Contains("updateBacklogPicker(); applyBacklogChoice(); syncSearchProject(); }", refresh,
            StringComparison.Ordinal);

        using TempFactoryRoot root = new();
        using ServerFactory factory = new(root.Path);
        using HttpClient client = factory.CreateClient();
        string search = await client.GetStringAsync("/search.js");
        Assert.Contains("function setRoomKitSearchProject(name) {", search, StringComparison.Ordinal);
    }

    /// <summary>#243: the placement relies on RoomKit's search.js building the box as form, status and results, with
    /// the filters (Mark and Category) last in the form, and on RoomKit's app.css hiding only what is outside the box
    /// during a search. The form is built on the first show of Backlogs, so route() places the picker after it. Matched
    /// with whitespace collapsed.</summary>
    [Fact]
    public async Task PickerPlace_FitsRoomKitsSearchBoxAndStaysShownWhileSearching()
    {
        using TempFactoryRoot root = new();
        using ServerFactory factory = new(root.Path);
        using HttpClient client = factory.CreateClient();
        string kit = Collapse(await client.GetStringAsync("/app.css"));
        string room = Collapse(await client.GetStringAsync("/room.css"));
        string search = Collapse(await client.GetStringAsync("/search.js"));
        string route = FunctionText(await FetchAppJs(), "function route() {");

        Assert.Contains("const form = element(\"form\", \"search-form\");", search, StringComparison.Ordinal);
        Assert.Contains("filters.append(markBox, categoryBox); form.appendChild(filters); const status =", search,
            StringComparison.Ordinal);
        Assert.Contains("box.replaceChildren(form, status, results);", search, StringComparison.Ordinal);
        Assert.Contains("showSearch(); updateBacklogPicker();", route, StringComparison.Ordinal);
        Assert.Contains("#backlogs.searching > :not(#backlog-search) { display: none; }", kit,
            StringComparison.Ordinal);
        Assert.DoesNotContain("#backlogs.searching", room, StringComparison.Ordinal);
    }

    private static int CountOf(string text, string part)
    {
        return text.Split(part).Length - 1;
    }

    private static string Between(string text, string start, string end)
    {
        int from = text.IndexOf(start, StringComparison.Ordinal);
        Assert.True(from >= 0, start);
        int to = text.IndexOf(end, from + start.Length, StringComparison.Ordinal);
        Assert.True(to > from, end);
        return text[from..to];
    }

    /// <summary>The function in <paramref name="text"/> whose header is <paramref name="start"/> (ending in its opening
    /// brace), up to and including the brace that closes it. It counts every <c>{</c> and <c>}</c>, those in string,
    /// template and regex literals and in comments too, so a function read this way must hold no unbalanced brace in a
    /// literal or comment; one would fail the test or widen the text it checks.</summary>
    private static string FunctionText(string text, string start)
    {
        int from = text.IndexOf(start, StringComparison.Ordinal);
        Assert.True(from >= 0, start);
        int depth = 0;
        for (int at = from + start.Length - 1; at < text.Length; at++)
        {
            if (text[at] == '{')
            {
                depth += 1;
            }
            else if (text[at] == '}')
            {
                depth -= 1;
                if (depth == 0)
                {
                    return text[from..(at + 1)];
                }
            }
        }
        Assert.Fail("no closing brace for " + start);
        return "";
    }

    /// <summary>The served <c>app.js</c> with every run of whitespace (line breaks and indentation included) collapsed
    /// to one space, so the tests pin statements, not the file's layout.</summary>
    private static async Task<string> FetchAppJs()
    {
        using TempFactoryRoot root = new();
        using ServerFactory factory = new(root.Path);
        using HttpClient client = factory.CreateClient();
        string app = await client.GetStringAsync("/app.js");
        return Collapse(app);
    }

    private static string Collapse(string text)
    {
        return string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }
}
