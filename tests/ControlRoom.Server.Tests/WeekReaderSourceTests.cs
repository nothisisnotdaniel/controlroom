using System.Text.RegularExpressions;

namespace ControlRoom.Server.Tests;

/// <summary>#202 AC-1, AC-6: ControlRoom has no week code of its own. <c>WeekResolver.cs</c> and <c>WeekPlans.cs</c>
/// are gone, no file under <c>src/ControlRoom.Server/</c> declares a <c>Week*</c> type other than
/// <c>WeekEndpoint</c> or a week body constant, and <c>WeekEndpoint.cs</c> wires RoomKit's reader.</summary>
public sealed partial class WeekReaderSourceTests
{
    private static string Server => Path.Combine(RepoCopy.RepoFolder(), "src", "ControlRoom.Server");

    [Fact]
    public void OwnWeekFilesAreGone()
    {
        Assert.False(File.Exists(Path.Combine(Server, "WeekResolver.cs")));
        Assert.False(File.Exists(Path.Combine(Server, "WeekPlans.cs")));
    }

    [Fact]
    public void NoWeekTypeOrBodyIsDeclared_ButWeekEndpoint()
    {
        List<string> hits = [];
        foreach (string file in CodeFiles(Server))
        {
            string text = File.ReadAllText(file);
            string name = Path.GetRelativePath(Server, file);
            hits.AddRange(WeekType().Matches(text).Select(match => match.Groups[1].Value)
                .Where(type => type != "WeekEndpoint").Select(type => name + ": " + type));
            hits.AddRange(WeekBody().Matches(text).Select(match => name + ": " + match.Value));
        }

        Assert.Empty(hits);
    }

    [Fact]
    public void WeekEndpoint_UsesRoomKitsReader()
    {
        string text = File.ReadAllText(Path.Combine(Server, "WeekEndpoint.cs"));

        Assert.Contains("WeekPlanReader", text, StringComparison.Ordinal);
        Assert.Contains("WeekJobFiles", text, StringComparison.Ordinal);
        Assert.Contains("Snapshot()", text, StringComparison.Ordinal);
    }

    /// <summary>Every <c>.cs</c> file under the folder, without <c>bin</c> or <c>obj</c>.</summary>
    private static IEnumerable<string> CodeFiles(string folder)
    {
        return Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories).Where(file =>
        {
            string[] parts = Path.GetRelativePath(folder, file).Split(Path.DirectorySeparatorChar);
            return !parts.Contains("bin") && !parts.Contains("obj");
        });
    }

    [GeneratedRegex(@"\b(?:class|record|struct|interface|enum)\s+(Week[A-Za-z0-9_]*)", RegexOptions.CultureInvariant)]
    private static partial Regex WeekType();

    /// <summary>A week error body in a C# string (<c>\"week_failed\"</c> or <c>\"no_plan\"</c>, quotes escaped),
    /// not the words in a comment.</summary>
    [GeneratedRegex(@"\\""(?:week_failed|no_plan)\\""", RegexOptions.CultureInvariant)]
    private static partial Regex WeekBody();
}
