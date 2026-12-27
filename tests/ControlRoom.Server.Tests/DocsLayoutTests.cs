using System.Text;
using System.Text.RegularExpressions;

namespace ControlRoom.Server.Tests;

/// <summary>The Layout section of <c>CLAUDE.md</c> is only a short map plus the script and workflow bullets (#237), and
/// every docs file that took text from it exists and is listed under <c>## Docs</c>. Read as text.</summary>
public sealed partial class DocsLayoutTests
{
    private const int LayoutLimit = 11264;
    private const string MigrationFile = "docs/claude-md-migration.md";

    [Fact]
    public void Layout_IsAShortMapWithTheScriptAndWorkflowBullets()
    {
        string layout = Section(Read("CLAUDE.md"), "\n- **Layout:**\n", "\n- **Style:**");

        int size = Encoding.UTF8.GetByteCount(layout);
        Assert.True(size <= LayoutLimit, "the Layout section is " + size + " bytes");
        foreach (string kept in new[]
        {
            "\n  - `ControlRoom.slnx`, ",
            "\n  - Scripts: ",
            "\n  - `scripts/launch-agent.sh`: ",
            "\n  - `scripts/restore.sh`: ",
            "\n  - `scripts/updater.sh`: ",
            "\n  - `.github/workflows/pull-request.yml` and ",
        })
        {
            Assert.Contains(kept, layout, StringComparison.Ordinal);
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
    public void EveryFileOfTheMigrationTable_ExistsAndIsListedUnderDocs()
    {
        string docs = Section(Read("CLAUDE.md"), "\n## Docs\n", "\n## ");
        string[] files = [.. Row().Matches(Read(MigrationFile)).Select(match => match.Groups[1].Value)
            .Append(MigrationFile).Distinct(StringComparer.Ordinal)];

        Assert.Contains("CLAUDE.md", files);
        Assert.Contains("docs/server-units.md", files);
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
