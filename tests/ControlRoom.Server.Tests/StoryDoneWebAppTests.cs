using System.Text.RegularExpressions;

namespace ControlRoom.Server.Tests;

/// <summary>Done in the story bar of a <c>[h]</c> item (#134), checked in <c>edit.js</c> and
/// <c>docs/backlog-page.md</c> as text (there is no JS test runtime yet, see #59). The server side of the <c>done</c>
/// change is covered by <c>BacklogChangeApiTests.Done_*</c> and <c>BacklogEditorTests.Done_*</c>. Tapping the button is
/// checked by hand.</summary>
public sealed partial class StoryDoneWebAppTests
{
    private const string HandConfirm =
        "confirmDropUser: \"Drop this task? It is removed from the backlog and not marked as done.\",";

    [Fact]
    public async Task EditJs_DoneButtonHasAFixedTextAndANameWithTheNumber()
    {
        string edit = await Fetch("/edit.js");
        string button = Between(edit, "function storyDoneButton(target, number) {", "\n}\n");

        Assert.Contains("markDone: \"Done\",", edit, StringComparison.Ordinal);
        Assert.Contains("editButton(EditTexts.markDone, \"edit-primary story-done-button\", () => {\n"
            + "    doneStory(target, number);\n  });",
            button, StringComparison.Ordinal);
        Assert.Contains("done.setAttribute(\"aria-label\", EditTexts.markDone + \" #\" + number);", button,
            StringComparison.Ordinal);
        Assert.DoesNotContain("confirm(", button, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EditJs_DoneShowsOnlyForAHandLineAndIsKeptOrRemovedOnRefresh()
    {
        string edit = await Fetch("/edit.js");
        string show = Between(edit, "async function showStoryDecision(target, data) {", "\n}\n");
        string done = Between(edit, "function showStoryDone(bar, target, number, found) {", "\n}\n");

        Assert.Contains("showStoryCategory(bar, target, data, found);\n  showStoryDone(bar, target, number, found);",
            show, StringComparison.Ordinal);
        done = Collapse(done);
        Assert.Contains("const shown = bar.querySelectorAll(\".story-done-button, .story-drop-user-button\");", done,
            StringComparison.Ordinal);
        Assert.Contains(
            "if (found === null || found.group !== \"user\") { "
            + "for (const button of shown) { button.remove(); } return; }",
            done, StringComparison.Ordinal);
        Assert.Contains(
            "if (shown.length === 0) { "
            + "bar.append(storyDoneButton(target, number), storyDropUserButton(target, number)); }",
            done, StringComparison.Ordinal);
        Assert.Contains("const found = notDone(entry);", show, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EditJs_DoneComesAfterTheCategorySelect()
    {
        string edit = await Fetch("/edit.js");
        string category = Between(edit, "function showStoryCategory(bar, target, data, found) {", "\n}\n");

        Assert.Contains("const decision = bar.querySelector(\".story-approve-button, .story-done-button\");\n"
            + "    bar.insertBefore(next, decision);",
            category, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EditJs_DoneSendsTheDoneChangeWithVersionAndLineFromTheTap()
    {
        string edit = await Fetch("/edit.js");
        string send = Between(edit, "async function doneStory(target, number) {", "\n}\n");

        Assert.Contains("found = await findStoryLine(target.project, number);", send, StringComparison.Ordinal);
        Assert.Contains(
            "const ok = await sendChange({ project: target.project, version: found.version, "
            + "line: found.line, action: \"done\" });",
            send, StringComparison.Ordinal);
        Assert.Single(SendChangeCall().Matches(send));
        Assert.Contains(
            "if (found === null || found.group !== \"user\") {\n    showEditNotice(ChangeErrors.changed, true);\n"
            + "    loadStory(target);\n    return;\n  }",
            send, StringComparison.Ordinal);
        Assert.Contains("} catch {\n    if (!tokenViewShown()) {\n"
            + "      showEditNotice(ChangeErrors.unreachable, true);\n    }\n    return;\n  }",
            send, StringComparison.Ordinal);
        Assert.Contains("if (changeBusy || storyFormOpen()) {\n    return;\n  }", send, StringComparison.Ordinal);
        Assert.DoesNotContain("authFetch", send, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EditJs_ASuccessfulDoneLeavesTheStoryAndAFailedOneStays()
    {
        string edit = await Fetch("/edit.js");
        string send = Between(edit, "async function doneStory(target, number) {", "\n}\n");

        Assert.Contains("if (!ok) {\n    return;\n  }\n  leaveDecidedStory();", send, StringComparison.Ordinal);
        Assert.Single(LeaveCall().Matches(send));
        string afterOk = send[send.IndexOf("if (!ok) {", StringComparison.Ordinal)..];
        Assert.DoesNotContain("loadStory(target);", afterOk, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EditJs_DoneIsHiddenWhileAStoryFormIsOpen()
    {
        string edit = await Fetch("/edit.js");
        string button = Between(edit, "function storyDoneButton(target, number) {", "\n}\n");
        string buttons = Between(edit, "function showStoryButtons(visible) {", "\n}\n");

        Assert.Contains("#story .story-done-button", buttons, StringComparison.Ordinal);
        Assert.Contains("done.hidden = storyFormOpen();", button, StringComparison.Ordinal);
    }

    /// <summary>#236 (RoomKit 0.9.0): Drop of a <c>[h]</c> story sits next to Done, asks with its own text and sends
    /// the drop only while the item is still the user's.</summary>
    [Fact]
    public async Task EditJs_AHandStoryHasDropWithItsOwnConfirmAndNoApprove()
    {
        string edit = Collapse(await Fetch("/edit.js"));
        string drop = Between(edit, "function storyDropUserButton(target, number) {", " return drop; }");

        Assert.Contains(HandConfirm, edit, StringComparison.Ordinal);
        Assert.Contains("editButton(EditTexts.drop, \"edit-danger story-drop-user-button\", () => { "
            + "if (confirm(EditTexts.confirmDropUser)) { decideStory(target, number, \"drop\", \"user\"); } });",
            drop, StringComparison.Ordinal);
        Assert.Contains("drop.setAttribute(\"aria-label\", EditTexts.drop + \" #\" + number);", drop,
            StringComparison.Ordinal);
        Assert.Contains("drop.hidden = storyFormOpen();", drop, StringComparison.Ordinal);
        Assert.DoesNotContain("approve", drop, StringComparison.OrdinalIgnoreCase);
        // Approve and the other Drop are added for the approval group only.
        string show = Between(edit, "async function showStoryDecision(target, data) {", " async function ");
        int approval = show.IndexOf("if (found === null || found.group !== \"approval\") {", StringComparison.Ordinal);
        int buttons = show.IndexOf("bar.append(...storyDecisionButtons(target, number));", StringComparison.Ordinal);
        Assert.True(approval >= 0 && approval < buttons);
    }

    /// <summary>#236: the edit row of a <c>[h]</c> line has Drop with its own confirm text; Approve stays on
    /// <c>[?]</c> rows only.</summary>
    [Fact]
    public async Task EditJs_AHandRowHasDropWithItsOwnConfirmAndNoApprove()
    {
        string edit = Collapse(await Fetch("/edit.js"));

        Assert.Contains("[\"h\", EditTexts.confirmDropUser],", edit, StringComparison.Ordinal);
        Assert.Contains("const question = DropQuestions.get(mark); if (question !== undefined) { "
            + "row.appendChild(named(editButton(EditTexts.drop, \"edit-danger\", () => { "
            + "if (confirm(question)) { send({ action: \"drop\" }); } }))); }",
            edit, StringComparison.Ordinal);
        Assert.Contains("if (mark === \"?\") { row.appendChild(named(editButton(EditTexts.approve, ", edit,
            StringComparison.Ordinal);
        Assert.Single(RowApprove().Matches(edit));
    }

    [Fact]
    public void BacklogPageDoc_DescribesTheDoneButton()
    {
        string text = RepoDocs.Doc("backlog-page.md");

        Assert.Contains("Done in the story bar of a `[h]` item only (#134, `story-done-button`", text,
            StringComparison.Ordinal);
    }

    private static string Collapse(string text)
    {
        return string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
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

    [GeneratedRegex(@"\bleaveDecidedStory\(\)")]
    private static partial Regex LeaveCall();

    [GeneratedRegex(@"send\(\{ action: ""approve"" \}\)")]
    private static partial Regex RowApprove();

    [GeneratedRegex(@"\bsendChange\(")]
    private static partial Regex SendChangeCall();
}
