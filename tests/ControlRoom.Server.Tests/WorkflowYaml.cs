using System.Text.RegularExpressions;

namespace ControlRoom.Server.Tests;

/// <summary>Reads the GitHub workflows in <c>.github/workflows/</c> as text: jobs, steps, <c>run:</c> scripts,
/// <c>env:</c> keys and permission blocks. Shared by <see cref="ReleaseWorkflowTests"/> and
/// <see cref="PullRequestWorkflowTests"/>.</summary>
internal static partial class WorkflowYaml
{
    /// <summary>The lines of job <paramref name="job"/>, from its <c>  job:</c> line up to the next job (comment and
    /// blank lines included), each ending in a newline.</summary>
    internal static string JobBlock(string yaml, string job)
    {
        string[] lines = JobsLines(yaml);
        int start = Array.IndexOf(lines, "  " + job + ":");
        Assert.True(start >= 0, "missing job " + job);
        IEnumerable<string> block = lines.Skip(start + 1).TakeWhile(line => !JobLine().IsMatch(line));
        return "\n" + string.Join("\n", [lines[start], .. block]).TrimEnd('\n') + "\n";
    }

    internal static string[] JobNames(string yaml)
    {
        return [.. JobsLines(yaml).Select(line => JobLine().Match(line))
            .Where(match => match.Success).Select(match => match.Groups["name"].Value)];
    }

    /// <summary>The lines after the top-level <c>jobs:</c> line, up to the next top-level key (blank lines kept).</summary>
    internal static string[] JobsLines(string yaml)
    {
        string[] lines = yaml.Split('\n');
        int start = Array.IndexOf(lines, "jobs:");
        Assert.True(start >= 0, "missing top-level jobs:");
        return [.. lines.Skip(start + 1).TakeWhile(line => line.Length == 0 || line.StartsWith(' '))];
    }

    /// <summary>The jobs in job <paramref name="job"/>'s <c>needs:</c> (one name or a <c>[a, b]</c> list).</summary>
    internal static string[] NeededJobs(string yaml, string job)
    {
        string[] lines = NeedsLines(JobBlock(yaml, job));
        if (lines.Length == 0)
        {
            return [];
        }

        string value = Assert.Single(lines)["needs:".Length..].Trim().TrimStart('[').TrimEnd(']');
        return [.. value.Split(',').Select(name => name.Trim())];
    }

    internal static string[] NeedsLines(string job)
    {
        return [.. job.Split('\n').Where(line => line.StartsWith("    needs:", StringComparison.Ordinal)).Select(line => line.Trim())];
    }

    internal static string[] StepNames(string text)
    {
        return [.. StepName().Matches(text).Select(match => match.Groups["name"].Value)];
    }

    internal static void AssertInOrder(string text, string[] parts)
    {
        int last = -1;
        foreach (string part in parts)
        {
            int index = text.IndexOf(part, last + 1, StringComparison.Ordinal);
            Assert.True(index > last, "missing or out of order: " + part);
            last = index;
        }
    }

    /// <summary>The lines of step <paramref name="name"/> after its <c>- name:</c> line, up to the next step.</summary>
    internal static string Step(string yaml, string name)
    {
        string header = "\n      - name: " + name + "\n";
        int start = yaml.IndexOf(header, StringComparison.Ordinal);
        Assert.True(start >= 0, "missing step " + name);
        start += header.Length;
        int end = yaml.IndexOf("\n      - ", start, StringComparison.Ordinal);
        string body = end < 0 ? yaml[start..] : yaml[start..(end + 1)];
        // Drop the comment lines that introduce the next step.
        return string.Join("\n", body.Split('\n').Where(line => !line.StartsWith("      #", StringComparison.Ordinal)));
    }

    internal static string RepoFolder()
    {
        DirectoryInfo? current = new(AppContext.BaseDirectory);
        while (current is not null && !File.Exists(Path.Combine(current.FullName, "ControlRoom.slnx")))
        {
            current = current.Parent;
        }

        Assert.NotNull(current);
        return current.FullName;
    }

    internal static string WorkflowFile(string name)
    {
        return File.ReadAllText(Path.Combine(RepoFolder(), ".github", "workflows", name))
            .Replace("\r\n", "\n", StringComparison.Ordinal);
    }

    /// <summary>The trimmed grant lines of job <paramref name="job"/>'s one job-level <c>permissions:</c> block.</summary>
    internal static string[] JobGrants(string yaml, string job)
    {
        string[] lines = [.. yaml.Split('\n').Where(line => !string.IsNullOrWhiteSpace(line) && !line.TrimStart().StartsWith('#'))
            .SkipWhile(line => line != "  " + job + ":").Skip(1)
            .TakeWhile(line => line.StartsWith("    ", StringComparison.Ordinal))];
        Assert.Single(lines, line => line == "    permissions:");
        return [.. lines.SkipWhile(line => line != "    permissions:").Skip(1)
            .TakeWhile(line => line.StartsWith("      ", StringComparison.Ordinal)).Select(line => line.Trim())];
    }

    /// <summary>The top-level line <paramref name="start"/> and every indented line after it, up to the next
    /// top-level key.</summary>
    internal static string TopLevelBlock(string yaml, string start)
    {
        int index = yaml.IndexOf("\n" + start + "\n", StringComparison.Ordinal);
        Assert.True(index >= 0, "missing top-level " + start);
        string rest = yaml[(index + 1)..];
        List<string> lines = [rest.Split('\n')[0]];
        lines.AddRange(rest.Split('\n').Skip(1).TakeWhile(line => line.StartsWith(' ')));
        return string.Join("\n", lines) + "\n";
    }

    /// <summary>The text of every <c>run:</c> script: the inline value, or the indented lines of a block.</summary>
    internal static List<string> RunBlocks(string yaml)
    {
        string[] lines = yaml.Split('\n');
        List<string> blocks = [];
        for (int index = 0; index < lines.Length; index++)
        {
            Match match = RunLine().Match(lines[index]);
            if (!match.Success)
            {
                continue;
            }

            string value = match.Groups["value"].Value;
            if (value != "|")
            {
                blocks.Add(value);
                continue;
            }

            int indent = match.Groups["indent"].Value.Length;
            List<string> body = [];
            while (index + 1 < lines.Length
                   && (lines[index + 1].Trim().Length == 0 || lines[index + 1].Length - lines[index + 1].TrimStart().Length > indent))
            {
                index++;
                body.Add(lines[index]);
            }

            blocks.Add(string.Join("\n", body));
        }

        return blocks;
    }

    /// <summary>Every key of every <c>env:</c> block (job or step): the more indented lines after <c>env:</c>,
    /// comments left out.</summary>
    internal static List<string> EnvBlockKeys(string yaml)
    {
        string[] lines = yaml.Split('\n');
        List<string> keys = [];
        for (int index = 0; index < lines.Length; index++)
        {
            if (lines[index].Trim() != "env:")
            {
                continue;
            }

            int indent = lines[index].Length - lines[index].TrimStart().Length;
            while (index + 1 < lines.Length
                   && lines[index + 1].Trim().Length > 0
                   && lines[index + 1].Length - lines[index + 1].TrimStart().Length > indent)
            {
                index++;
                Match key = EnvKey().Match(lines[index]);
                if (key.Success)
                {
                    keys.Add(key.Groups["name"].Value);
                }
            }
        }

        return keys;
    }

    [GeneratedRegex(@"^  (?<name>[a-z][a-z0-9_-]*):$")]
    internal static partial Regex JobLine();

    [GeneratedRegex(@"^      - name: (?<name>.+)$", RegexOptions.Multiline)]
    internal static partial Regex StepName();

    [GeneratedRegex(@"^\s*(?<name>[A-Za-z_][A-Za-z0-9_]*):")]
    internal static partial Regex EnvKey();

    [GeneratedRegex(@"^[a-z]+:", RegexOptions.Multiline)]
    internal static partial Regex TopLevelKey();

    [GeneratedRegex(@"^\s*(- )?uses: [a-z0-9-]+/[a-z0-9-]+@[0-9a-f]{40} # v[0-9]+(\.[0-9]+)*$")]
    internal static partial Regex PinnedUse();

    [GeneratedRegex(@"^(?<indent>\s*)(- )?run: (?<value>.*)$")]
    internal static partial Regex RunLine();
}
