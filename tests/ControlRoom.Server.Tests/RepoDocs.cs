namespace ControlRoom.Server.Tests;

/// <summary>Reads the repo's committed Markdown for the text tests, with every run of whitespace as one space, so a
/// match never depends on where a line breaks.</summary>
internal static class RepoDocs
{
    /// <summary><c>CLAUDE.md</c>, whitespace collapsed.</summary>
    public static string Claude()
    {
        return Flat("CLAUDE.md");
    }

    /// <summary><c>docs/<paramref name="file"/></c>, whitespace collapsed.</summary>
    public static string Doc(string file)
    {
        return Flat(Path.Combine("docs", file));
    }

    /// <summary>The one bullet of <paramref name="path"/> (from the repo root) that starts with
    /// <paramref name="start"/>: its line and the deeper indented ones after it, whitespace collapsed.</summary>
    public static string Bullet(string path, string start)
    {
        string[] lines = File.ReadAllLines(Path.Combine(RepoCopy.RepoFolder(), path));
        int from = Array.FindIndex(lines, line => line.TrimStart().StartsWith(start, StringComparison.Ordinal));
        Assert.True(from >= 0, path + " has no bullet " + start);
        int indent = Indent(lines[from]);
        int to = from + 1;
        while (to < lines.Length && lines[to].Trim().Length > 0 && Indent(lines[to]) > indent)
        {
            to++;
        }

        return Collapse(string.Join('\n', lines[from..to]));
    }

    private static int Indent(string line)
    {
        return line.Length - line.TrimStart().Length;
    }

    private static string Flat(string path)
    {
        return Collapse(File.ReadAllText(Path.Combine(RepoCopy.RepoFolder(), path)));
    }

    private static string Collapse(string text)
    {
        return string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }
}
