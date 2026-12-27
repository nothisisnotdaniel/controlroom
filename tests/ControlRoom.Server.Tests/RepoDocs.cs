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

    private static string Flat(string path)
    {
        string text = File.ReadAllText(Path.Combine(RepoCopy.RepoFolder(), path));
        return string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }
}
