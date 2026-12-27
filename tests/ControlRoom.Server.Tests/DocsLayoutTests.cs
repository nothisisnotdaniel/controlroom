using System.Text;
using System.Text.RegularExpressions;

namespace ControlRoom.Server.Tests;

/// <summary>The Layout section of <c>CLAUDE.md</c> is only a short map (#237), its stack, release, pull request and
/// script bullets are short pointers (#238), and every docs file that took text from it exists and is listed under
/// <c>## Docs</c>. Read as text.</summary>
public sealed partial class DocsLayoutTests
{
    private const int LayoutLimit = 2048;
    private const int StackLimit = 1536;
    private const int PointerLimit = 400;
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
            "docs/scripts.md",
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

    /// <summary>The top-level bullet <c>- **name:**</c>, from its first character up to the next top-level bullet.</summary>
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
