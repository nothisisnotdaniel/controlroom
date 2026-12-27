namespace ControlRoom.Server.Tests;

/// <summary>Checks the Project drop-down on the Jobs page (#1036) in the served <c>index.html</c>, <c>board.js</c>,
/// <c>app.js</c> and <c>room.css</c> as text (there is no JS test runtime), with whitespace collapsed to one space. The
/// behaviour in a browser is checked by hand with <c>Browser/board-picker.html</c>.</summary>
public sealed class BoardPickerWebAppTests
{
    [Fact]
    public async Task IndexHtml_HasALabelledProjectSelectInTheBoardBarInsteadOfThePills()
    {
        string html = await Fetch("/index.html");
        string js = await Fetch("/board.js");

        Assert.Contains("<p class=\"live-status\" id=\"board-status\">Loading…</p> "
            + "<div class=\"backlog-picker\" id=\"board-filter\"> <label for=\"board-project\">Project</label> "
            + "<select id=\"board-project\"></select> </div> </div> <div id=\"board-content\"></div>", html,
            StringComparison.Ordinal);
        Assert.DoesNotContain("role=\"group\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("filter-button", js, StringComparison.Ordinal);
        Assert.DoesNotContain("aria-pressed", js, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Options_AreAllProjectsThenEveryNameOfTheBacklogsAnswer()
    {
        string js = await Fetch("/board.js");
        string sync = Function(js, "syncBoardPicker()");
        string keep = Function(js, "keepBoardProjects(data, request)");

        Assert.Contains("allProjects: \"All projects\",", js, StringComparison.Ordinal);
        Assert.Contains("const names = [\"\", ...projectNames()];", sync, StringComparison.Ordinal);
        Assert.Contains("option.value = name; "
            + "option.textContent = name === \"\" ? BoardTexts.allProjects : name;", sync,
            StringComparison.Ordinal);
        // Every entry, readable or not, in the answer's order.
        Assert.Contains("listedProjects = data.projects.map((project) => asText(project && project.name))"
            + ".filter((name) => name !== \"\");", keep, StringComparison.Ordinal);
        Assert.DoesNotContain("readable", keep, StringComparison.Ordinal);
        Assert.DoesNotContain("sort(", keep, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EveryBacklogsAnswer_FeedsTheList_AndALateOrBadOneChangesNothing()
    {
        string app = await Fetch("/app.js");
        string js = await Fetch("/board.js");
        string keep = Function(js, "keepBoardProjects(data, request)");

        Assert.Contains("if (!response.ok) { throw new Error(\"status\"); } const data = await response.json(); "
            + "keepEstimates(data, request); keepBoardProjects(data, request); return data;",
            Function(app, "fetchBacklogs()"), StringComparison.Ordinal);
        Assert.Contains("if (request < listedProjectsFrom || !Array.isArray(data?.projects)) { return; }", keep,
            StringComparison.Ordinal);
        Assert.Contains("listedProjectsFrom = request; applyBoardProjects();", keep, StringComparison.Ordinal);
        // No request of its own.
        Assert.DoesNotContain("/api/backlogs\"", js, StringComparison.Ordinal);
        Assert.DoesNotContain("fetchBacklogs(", js, StringComparison.Ordinal);
    }

    [Fact]
    public async Task BeforeTheFirstList_TheOptionsAreTheJobsProjectsAndTheStoredOne()
    {
        string js = await Fetch("/board.js");
        string names = Function(js, "projectNames()");

        Assert.Contains("let listedProjects = null;", js, StringComparison.Ordinal);
        Assert.Contains("if (listedProjects !== null) { return listedProjects; }", names, StringComparison.Ordinal);
        Assert.Contains("const sorted = [...names].sort(); return selectedProject && !names.has(selectedProject) "
            + "? [...sorted, selectedProject] : sorted;", names, StringComparison.Ordinal);
        Assert.Contains("applyBoardProjects();", Function(js, "showBoard()"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ChosenProject_FiltersStuckAndTheStages()
    {
        string js = await Fetch("/board.js");
        string render = Function(js, "renderBoard()");

        Assert.Contains("const shown = shownProject "
            + "? boardJobs.filter((job) => job.project === shownProject) : boardJobs; "
            + "const stuck = shown.filter((job) => job.stage === \"needs-human\");", render, StringComparison.Ordinal);
        Assert.Contains("renderStage(stage, shown.filter((job) => job.stage === stage.key))", render,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task ProjectWithoutJobs_GivesItsOwnText_AndNoTextComesBeforeTheFirstBoardAnswer()
    {
        string js = await Fetch("/board.js");
        string render = Function(js, "renderBoard()");

        Assert.Contains("noJobs: \"No jobs yet.\", noProjectJobs: \"No jobs for this project.\",", js,
            StringComparison.Ordinal);
        Assert.Contains("if (boardJobs.length === 0) { nodes.push(element(\"p\", \"empty\", BoardTexts.noJobs)); } "
            + "else if (shown.length === 0) { "
            + "nodes.push(element(\"p\", \"empty\", BoardTexts.noProjectJobs)); } else {",
            render, StringComparison.Ordinal);
        int guard = render.IndexOf("if (boardText === null) { return;", StringComparison.Ordinal);
        Assert.True(guard >= 0 && guard < render.IndexOf("const shown =", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Choice_IsStoredAndRenderedWithoutAFetch_AndTheFallbackIsNotStored()
    {
        string js = await Fetch("/board.js");
        string choose = Function(js, "chooseBoardProject(name)");
        string sync = Function(js, "syncBoardPicker()");

        Assert.Contains("const ProjectKey = \"controlroom.project\";", js, StringComparison.Ordinal);
        Assert.Contains("addEventListener(\"change\", () => chooseBoardProject(boardProjectSelect.value));", js,
            StringComparison.Ordinal);
        Assert.Contains("selectedProject = name; shownProject = name; saveProject(name); renderBoard();", choose,
            StringComparison.Ordinal);
        Assert.Contains("const project = names.includes(selectedProject) ? selectedProject : \"\"; "
            + "select.value = project;",
            sync, StringComparison.Ordinal);
        // saveProject: its declaration and the one call after a choice.
        Assert.Equal(2, js.Split("saveProject(").Length - 1);
        Assert.DoesNotContain("selectedProject =", sync, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FocusedSelect_IsLeftAloneUntilItsBlur_AndOnlyChangedNamesRebuildTheOptions()
    {
        string js = await Fetch("/board.js");
        string sync = Function(js, "syncBoardPicker()");

        Assert.StartsWith("function syncBoardPicker() { const select = document.getElementById(\"board-project\"); "
            + "if (document.activeElement === select) { return false; }", sync, StringComparison.Ordinal);
        Assert.Contains("if (JSON.stringify(Array.from(select.options, (option) => option.value)) "
            + "!== JSON.stringify(names)) { select.replaceChildren(", sync, StringComparison.Ordinal);
        Assert.Contains("addEventListener(\"blur\", applyBoardProjects);", js, StringComparison.Ordinal);
        Assert.Contains("if (syncBoardPicker()) { renderBoard(); }", Function(js, "applyBoardProjects()"),
            StringComparison.Ordinal);
        // Only the cards are replaced by a render.
        Assert.DoesNotContain("board-filter", js, StringComparison.Ordinal);
        // The hand fixtures without the drop-down can load the script.
        Assert.Contains("boardProjectSelect?.addEventListener(\"change\"", js, StringComparison.Ordinal);
        Assert.Contains("boardProjectSelect?.addEventListener(\"blur\"", js, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Badges_AndTheBacklogsChoice_StayIndependent()
    {
        string js = await Fetch("/board.js");

        Assert.Contains("setJobCounts(countJobs(data && data.jobs));", Function(js, "pollBoard()"),
            StringComparison.Ordinal);
        Assert.DoesNotContain("controlroom-backlog-project", js, StringComparison.Ordinal);
        Assert.DoesNotContain("BacklogProjectKey", js, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RoomCss_FitsThePickerIntoTheBoardBar()
    {
        string css = await Fetch("/room.css");

        Assert.Contains(".board-bar > .backlog-picker { flex: 1 1 280px; min-width: 0; max-width: 400px; margin: 0; }",
            css, StringComparison.Ordinal);
        // At phone widths its own line, whatever the width of the status text.
        Assert.Contains("@media (max-width: 480px) { .board-bar > .backlog-picker { flex-basis: 100%; } }", css,
            StringComparison.Ordinal);
    }

    /// <summary>The named function in collapsed script text, up to its closing brace (no literal in them holds one).
    /// </summary>
    private static string Function(string js, string signature)
    {
        int start = js.IndexOf("function " + signature + " {", StringComparison.Ordinal);
        Assert.True(start >= 0, signature);
        int depth = 0;
        for (int at = js.IndexOf(" {", start, StringComparison.Ordinal); at < js.Length; at++)
        {
            if (js[at] == '{')
            {
                depth += 1;
            }
            else if (js[at] == '}')
            {
                depth -= 1;
                if (depth == 0)
                {
                    return js[start..(at + 1)];
                }
            }
        }

        Assert.Fail("no closing brace for " + signature);
        return "";
    }

    private static async Task<string> Fetch(string path)
    {
        using TempFactoryRoot root = new();
        using ServerFactory factory = new(root.Path);
        using HttpClient client = factory.CreateClient();
        string text = await client.GetStringAsync(path);
        return string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }
}
