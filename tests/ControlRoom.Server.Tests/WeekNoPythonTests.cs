using System.Text.RegularExpressions;

namespace ControlRoom.Server.Tests;

/// <summary>AC-9, AC-11: ControlRoom works the week out itself and starts no Python. The server code, the week
/// files, the This week rule in <c>CLAUDE.md</c> and <c>README.md</c> hold none of the runner's names or a job.py
/// call; every process the server starts is git. This file and <c>WeekCases/README.md</c> are not checked.</summary>
public sealed partial class WeekNoPythonTests
{
    private static readonly string[] Banned = ["FACTORY_PYTHON", "IWeekRunner", "WeekRunner", "job.py week --"];

    private static readonly string[] WeekTests =
    [
        "WeekApiTests.cs", "WeekParityTests.cs", "WeekReleaseGitTests.cs", "WeekWebAppTests.cs", "Browser/week-page.html",
    ];

    private static string Repo => RepoCopy.RepoFolder();

    [Fact]
    public void ServerCodeAndWeekFiles_HoldNoRunnerOrJobPyCall()
    {
        List<string> files = [.. SourceFiles(Path.Combine(Repo, "src", "ControlRoom.Server"))];
        Assert.Contains(files, file => file.EndsWith("WeekResolver.cs", StringComparison.Ordinal));
        Assert.Contains(files, file => file.EndsWith("week.js", StringComparison.Ordinal));
        files.AddRange(WeekTests.Select(name => Path.Combine(Repo, "tests", "ControlRoom.Server.Tests", name)));
        files.Add(Path.Combine(Repo, "README.md"));

        List<string> hits = [];
        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            hits.AddRange(Banned.Where(word => text.Contains(word, StringComparison.Ordinal))
                .Select(word => Path.GetRelativePath(Repo, file) + ": " + word));
        }

        hits.AddRange(Banned.Where(word => WeekRule().Contains(word, StringComparison.Ordinal))
            .Select(word => "CLAUDE.md This week rule: " + word));
        Assert.Empty(hits);
    }

    [Fact]
    public void EveryProcessUnderSrc_IsGit()
    {
        List<string> starts = [];
        foreach (string file in SourceFiles(Path.Combine(Repo, "src")))
        {
            string text = File.ReadAllText(file);
            if (ProcessStart().IsMatch(text))
            {
                starts.Add(file);
                Assert.Contains("\"git\"", text, StringComparison.Ordinal);
                Assert.DoesNotContain("python", text, StringComparison.OrdinalIgnoreCase);
            }
        }

        Assert.DoesNotContain(starts, file => file.Contains("Week", StringComparison.Ordinal));
    }

    [Fact]
    public void RunnerFilesAreGone()
    {
        Assert.False(File.Exists(Path.Combine(Repo, "src", "ControlRoom.Server", "WeekRunner.cs")));
        Assert.False(File.Exists(Path.Combine(Repo, "tests", "ControlRoom.Server.Tests", "FakeWeekRunner.cs")));
        Assert.False(File.Exists(Path.Combine(Repo, "tests", "ControlRoom.Server.Tests", "WeekRunnerTests.cs")));
    }

    [Fact]
    public void ClaudeMdRule_NamesTheConfigKeysAndBothGitCalls()
    {
        string rule = WeekRule();

        Assert.Contains("FACTORY_PLANS_DIR", rule, StringComparison.Ordinal);
        Assert.Contains("FACTORY_DEVELOP_DIR", rule, StringComparison.Ordinal);
        Assert.Contains("tag --list v* --sort=-version:refname", rule, StringComparison.Ordinal);
        Assert.Contains("rev-list --count --merges --first-parent", rule, StringComparison.Ordinal);
        Assert.Contains("factory/jobs", rule, StringComparison.Ordinal);
    }

    /// <summary>The <c>CLAUDE.md</c> bullet that starts <c>This week (#192</c>: its line and the deeper indented ones
    /// after it.</summary>
    private static string WeekRule()
    {
        string[] lines = File.ReadAllText(Path.Combine(Repo, "CLAUDE.md")).Split('\n');
        int start = Array.FindIndex(lines, line => line.TrimStart().StartsWith("- This week (#192", StringComparison.Ordinal));
        Assert.True(start >= 0, "CLAUDE.md has no This week rule");
        int indent = lines[start].Length - lines[start].TrimStart().Length;
        int end = start + 1;
        while (end < lines.Length && lines[end].Trim().Length > 0
            && lines[end].Length - lines[end].TrimStart().Length > indent)
        {
            end++;
        }

        return string.Join('\n', lines[start..end]);
    }

    /// <summary>Every file under the folder, without <c>bin</c> or <c>obj</c> (a stale build copy is not code).</summary>
    private static IEnumerable<string> SourceFiles(string folder)
    {
        foreach (string file in Directory.GetFiles(folder))
        {
            yield return file;
        }

        foreach (string sub in Directory.GetDirectories(folder))
        {
            if (Path.GetFileName(sub) is "bin" or "obj")
            {
                continue;
            }

            foreach (string file in SourceFiles(sub))
            {
                yield return file;
            }
        }
    }

    [GeneratedRegex(@"ProcessStartInfo|Process\.Start", RegexOptions.CultureInvariant)]
    private static partial Regex ProcessStart();
}
