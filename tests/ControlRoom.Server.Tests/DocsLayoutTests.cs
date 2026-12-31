using System.Text;
using System.Text.RegularExpressions;

namespace ControlRoom.Server.Tests;

/// <summary>The Layout section of <c>CLAUDE.md</c> is only a short map (#237), its stack, release, pull request and
/// script bullets are short pointers (#238), its safety rules are one short bullet each that names its docs file and
/// the file stays under 25 KB (#239), and every docs file that took text from it exists and is listed under <c>##
/// Docs</c>. Read as text.</summary>
public sealed partial class DocsLayoutTests
{
    private const int LayoutLimit = 2048;
    private const int StackLimit = 1536;
    private const int PointerLimit = 400;
    private const int RuleLimit = 500;
    private const int ClaudeLimit = 25600;
    private const string MigrationFile = "docs/claude-md-migration.md";

    [Fact]
    public void Layout_IsAShortMapAndTheScriptAndWorkflowBulletsAreInDocs()
    {
        string layout = Section(Read("CLAUDE.md"), "\n- **Layout:**\n", "\n- **Style:**");

        int size = Encoding.UTF8.GetByteCount(layout);
        Assert.True(size <= LayoutLimit, "the Layout section is " + size + " bytes");
        Assert.Contains("\n  - `ControlRoom.slnx`, ", layout, StringComparison.Ordinal);
        foreach ((string bullet, string file) in new[]
        {
            ("- Scripts: ", "docs/scripts.md"),
            ("- `scripts/launch-agent.sh`: ", "docs/scripts.md"),
            ("- `scripts/restore.sh`: ", "docs/scripts.md"),
            ("- `scripts/updater.sh`: ", "docs/scripts.md"),
            ("- `.github/workflows/pull-request.yml` and ", "docs/release-workflow.md"),
        })
        {
            Assert.Contains("\n" + bullet, Read(file), StringComparison.Ordinal);
            Assert.DoesNotContain(bullet, layout, StringComparison.Ordinal);
        }

        foreach (string moved in new[]
        {
            "- App badge (#476)", "- Since #386", "- `RepoCopy`", "BacklogParser", "capture.js",
        })
        {
            Assert.DoesNotContain(moved, layout, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Stack_IsShortAndReleasesPullRequestsAndScriptsPointToTheirDocsFile()
    {
        string claude = Read("CLAUDE.md");

        int stack = Encoding.UTF8.GetByteCount(Bullet(claude, "Stack"));
        Assert.True(stack <= StackLimit, "the Stack bullet is " + stack + " bytes");
        foreach ((string name, string file) in new[]
        {
            ("Releases", "docs/release-workflow.md"),
            ("Pull requests", "docs/pull-requests.md"),
            ("Scripts", "docs/scripts.md"),
        })
        {
            string bullet = Bullet(claude, name);
            int size = Encoding.UTF8.GetByteCount(bullet);
            Assert.True(size <= PointerLimit, "the " + name + " bullet is " + size + " bytes");
            Assert.Contains("`" + file + "`", bullet, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("- **Windows releases:**", claude, StringComparison.Ordinal);
    }

    /// <summary>#236 (RoomKit 0.9.0): a linked factory folder is no known limit any more, and Drop takes the user's
    /// own <c>[h]</c> items in the row and the story bar.</summary>
    [Fact]
    public void Docs_ALinkedFactoryFolderIsNotFollowedAndDropTakesHandItems()
    {
        Assert.DoesNotContain("Known limit", RepoDocs.Doc("estimates.md"), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("A linked `<root>/factory`, a linked `factory/jobs`, a linked job folder and a linked "
            + "`state.json` are never followed", RepoDocs.Doc("estimates.md"), StringComparison.Ordinal);
        Assert.DoesNotContain("limit", RepoDocs.Bullet("CLAUDE.md", "- `docs/estimates.md`"),
            StringComparison.OrdinalIgnoreCase);
        Assert.Contains("none is read through a linked `<root>/factory`", RepoDocs.Doc("week.md"),
            StringComparison.Ordinal);

        Assert.Contains("`drop` a `[ ]`, `[?]` or `[h]` item", RepoDocs.Doc("backlog.md"), StringComparison.Ordinal);
        Assert.Contains("Drop next to Done in the story bar of a `[h]` item (#236, `story-drop-user-button`",
            RepoDocs.Doc("backlog-page.md"), StringComparison.Ordinal);
        Assert.Contains("Drop on every `[ ]`, `[?]` and `[h]` row", RepoDocs.Doc("backlog-page.md"),
            StringComparison.Ordinal);
        Assert.Contains("drop (a `[ ]`, `[?]` or `[h]` line", RepoDocs.Doc("backlog-writes.md"),
            StringComparison.Ordinal);
        foreach (string file in new[] { "backlog.md", "backlog-page.md", "backlog-writes.md" })
        {
            Assert.Contains("without marking it done", RepoDocs.Doc(file), StringComparison.Ordinal);
        }
    }

    /// <summary>#239, decision record 002: every agent reads the whole file, so it stays under the factory's
    /// limit.</summary>
    [Fact]
    public void ClaudeMd_IsUnder25KB()
    {
        int size = Encoding.UTF8.GetByteCount(Read("CLAUDE.md"));

        Assert.True(size <= ClaudeLimit, "CLAUDE.md is " + size + " bytes, over the limit of " + ClaudeLimit
            + ": move detail into docs/<topic>.md and keep one short line that names the file");
    }

    [Fact]
    public void SafetyRules_AreShortBulletsThatNameTheirDocsFile()
    {
        (string Start, string File)[] expected =
        [
            ("Estimates (#1030)", "docs/estimates.md"),
            ("GitHub backlogs (#193)", "docs/backlog.md"),
            ("The server never runs a shell command", "docs/server-safety.md"),
            ("Plan usage (#26)", "docs/usage.md"),
            ("This week (#192", "docs/week.md"),
            ("Other machines' item claims (#409)", "docs/backlog-units.md"),
            ("The factory's own backlog (#147)", "docs/backlog-writes.md"),
            ("Paths come only from", "docs/server-safety.md"),
            ("Writes are limited to", "docs/backlog-writes.md"),
            ("`POST /api/job/act`", "docs/job-page.md"),
            ("Text from files", "docs/server-safety.md"),
            ("Push files live next to", "docs/push.md"),
            ("Backlog worktrees live in", "docs/backlog-writes.md"),
            ("Update files live in", "docs/updates.md"),
            ("The server's only outbound calls", "docs/server-safety.md"),
            ("The launch-agent and updater scripts", "docs/scripts.md"),
            ("Release signing", "docs/release-workflow.md"),
        ];
        string[] rules = Bullet(Read("CLAUDE.md"), "Safety rules").Split("\n  - ")[1..];

        Assert.Equal(expected.Length, rules.Length);
        foreach ((string rule, (string start, string file)) in rules.Zip(expected))
        {
            Assert.StartsWith(start, rule, StringComparison.Ordinal);
            int size = Encoding.UTF8.GetByteCount("  - " + rule);
            Assert.True(size <= RuleLimit, "the rule " + start + " is " + size + " bytes");
            Assert.Contains("`" + file + "`", rule, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void EveryFileOfTheMigrationTable_ExistsAndIsListedUnderDocs()
    {
        string docs = Section(Read("CLAUDE.md"), "\n## Docs\n", "\n## ");
        string[] files = [.. Row().Matches(Read(MigrationFile)).Select(match => match.Groups[1].Value)
            .Append(MigrationFile).Distinct(StringComparer.Ordinal)];

        Assert.Contains("CLAUDE.md", files);
        Assert.Contains("docs/server-units.md", files);
        foreach (string added in new[]
        {
            "docs/pull-requests.md", "docs/release-workflow.md", "docs/roomkit-package.md", "docs/running.md",
            "docs/scripts.md", "docs/server-safety.md", "docs/backlog-writes.md",
        })
        {
            Assert.Contains(added, files);
        }

        foreach (string file in files)
        {
            Assert.True(File.Exists(Path.Combine(RepoCopy.RepoFolder(), file)), file + " is missing");
            if (file != "CLAUDE.md")
            {
                Assert.Contains("\n- `" + file + "`: ", docs, StringComparison.Ordinal);
            }
        }
    }

    private static string Read(string file)
    {
        return File.ReadAllText(Path.Combine(RepoCopy.RepoFolder(), file))
            .Replace("\r\n", "\n", StringComparison.Ordinal);
    }

    /// <summary>The top-level bullet <c>- **name:**</c>, from its first character up to the next top-level
    /// bullet.</summary>
    private static string Bullet(string text, string name)
    {
        string start = "- **" + name + ":**";
        return start + Section(text, "\n" + start, "\n- **")[1..];
    }

    /// <summary>The text after <paramref name="start"/>'s last line up to <paramref name="end"/>, with the line break
    /// before it, so each line of it can be matched from its start.</summary>
    private static string Section(string text, string start, string end)
    {
        int from = text.IndexOf(start, StringComparison.Ordinal);
        Assert.True(from >= 0, start.Trim() + " not found");
        from += start.Length - 1;
        int to = text.IndexOf(end, from, StringComparison.Ordinal);
        Assert.True(to > from, end.Trim() + " not found after " + start.Trim());
        return text[from..to];
    }

    // | <first words of the piece> | `<file>` |
    [GeneratedRegex(@"^\| .+ \| `([^`|]+)` \|$", RegexOptions.Multiline)]
    private static partial Regex Row();
}
