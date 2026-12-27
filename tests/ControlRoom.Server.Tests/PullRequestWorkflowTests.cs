using System.Text.RegularExpressions;

using static ControlRoom.Server.Tests.WorkflowYaml;

namespace ControlRoom.Server.Tests;

/// <summary><c>.github/workflows/pull-request.yml</c>, README and <c>docs/pull-requests.md</c> (moved out of
/// CLAUDE.md), read as text: the trigger, the test jobs
/// compared with release.yml's, the one fixed-name <c>PR tests</c> job, the secrets, permissions and SHA pins.</summary>
public sealed class PullRequestWorkflowTests
{
    private const string CredentialLine =
        "          NuGetPackageSourceCredentials_github: Username=github;Password=${{ secrets.GITHUB_TOKEN }}";

    private static readonly string[] TestJobs = ["windows-tests", "macos-tests"];

    /// <summary>The test step of each test job, named as in release.yml.</summary>
    private static readonly Dictionary<string, string> TestSteps = new()
    {
        ["windows-tests"] = "Windows tests",
        ["macos-tests"] = "Test",
    };

    [Fact]
    public void Trigger_IsOnlyAPullRequestIntoDevelopOrMain()
    {
        string yaml = Workflow();

        Assert.Equal(
            "on:\n  pull_request:\n    types:\n      - \"opened\"\n      - \"synchronize\"\n      - \"reopened\"\n"
            + "      - \"ready_for_review\"\n    branches:\n      - \"develop\"\n      - \"main\"\n",
            TopLevelBlock(yaml, "on:"));
        Assert.Single(TopLevelKey().Matches(yaml), match => match.Value == "on:");
        // The header comment names the triggers it does not use; the YAML itself never does.
        string code = WithoutComments(yaml);
        Assert.DoesNotContain("pull_request_target", code, StringComparison.Ordinal);
        Assert.DoesNotContain("workflow_run", code, StringComparison.Ordinal);
        Assert.DoesNotContain("workflow_dispatch", code, StringComparison.Ordinal);
        Assert.DoesNotContain("push:", code, StringComparison.Ordinal);
        Assert.Equal("permissions: {}\n", TopLevelBlock(yaml, "permissions: {}"));
        Assert.Equal(
            "concurrency:\n  group: pull-request-${{ github.event.pull_request.number }}\n  cancel-in-progress: true\n",
            TopLevelBlock(yaml, "concurrency:"));
        Assert.Equal("name: Pull request", Assert.Single(yaml.Split('\n'), line => line.StartsWith("name:", StringComparison.Ordinal)));
    }

    [Fact]
    public void Jobs_AreChangesTheTwoTestJobsAndTheResult()
    {
        Assert.Equal(["changes", "windows-tests", "macos-tests", "result"], JobNames(Workflow()));
    }

    [Fact]
    public void ChangesJob_IsTheSameAsReleaseYmls()
    {
        string yaml = Workflow();
        string release = WorkflowFile("release.yml");

        // The same lines apart from the comments.
        Assert.Equal(WithoutComments(JobBlock(release, "changes")), WithoutComments(JobBlock(yaml, "changes")));
        Assert.Equal(["contents: read"], JobGrants(yaml, "changes"));
        Assert.Empty(NeededJobs(yaml, "changes"));
    }

    [Fact]
    public void TestJobs_MatchReleaseYmlsAndRunOnlyWhenTestsAreDue()
    {
        string yaml = Workflow();
        string release = WorkflowFile("release.yml");

        foreach (string job in TestJobs)
        {
            string ours = JobBlock(yaml, job);
            string theirs = JobBlock(release, job);
            Assert.Equal(JobKey(theirs, "runs-on"), JobKey(ours, "runs-on"));
            Assert.Equal(JobKey(theirs, "strategy"), JobKey(ours, "strategy"));
            Assert.Equal("    strategy:\n      fail-fast: false\n      matrix:\n        part: [1, 2]\n", JobKey(ours, "strategy"));
            Assert.Equal(JobKey(theirs, "env"), JobKey(ours, "env"));
            Assert.Equal("    env:\n      TEST_PART: ${{ matrix.part }}\n", JobKey(ours, "env"));
            Assert.Equal(JobGrants(release, job), JobGrants(yaml, job));
            Assert.Equal(["contents: read", "packages: read"], JobGrants(yaml, job));
            Assert.Equal(Step(theirs, TestSteps[job]), Step(ours, TestSteps[job]));
            Assert.Contains("dotnet test -c Release --filter \"$TEST_FILTER\"", Step(ours, TestSteps[job]), StringComparison.Ordinal);
            Assert.Equal(["changes"], NeededJobs(yaml, job));
            Assert.Equal("    if: needs.changes.outputs.tests == 'true'\n", JobKey(ours, "if"));
            // The PR's default merge ref: no ref: override on the checkout.
            Assert.DoesNotContain("ref:", ours, StringComparison.Ordinal);
        }

        Assert.Equal("    runs-on: windows-latest\n", JobKey(JobBlock(yaml, "windows-tests"), "runs-on"));
        Assert.Equal("    runs-on: macos-15\n", JobKey(JobBlock(yaml, "macos-tests"), "runs-on"));
        // TEST_PART only through the two job-level env: blocks.
        Assert.Equal(2, yaml.Split('\n').Count(line => line.Contains("TEST_PART: ", StringComparison.Ordinal)));
    }

    [Fact]
    public void Secrets_OnlyTheTokenInTheTwoTestStepsAndNoWriteGrant()
    {
        string yaml = Workflow();

        Assert.Equal(["secrets.GITHUB_TOKEN", "secrets.GITHUB_TOKEN"],
            Regex.Matches(WithoutComments(yaml), @"secrets\.[A-Za-z0-9_]*").Select(match => match.Value));
        foreach (string job in TestJobs)
        {
            Assert.Single(Step(JobBlock(yaml, job), TestSteps[job]).Split('\n'), line => line == CredentialLine);
        }

        Assert.Equal(2, yaml.Split('\n').Count(line => line == CredentialLine));
        Assert.DoesNotContain("write", WithoutComments(yaml), StringComparison.Ordinal);
        Assert.Equal(["result"], JobNames(Workflow()).Where(job => JobBlock(yaml, job).Contains("    permissions: {}\n", StringComparison.Ordinal)));
    }

    [Fact]
    public void Checkouts_KeepNoCredentialsAndPullRequestFieldsNeverReachARunBlock()
    {
        string yaml = Workflow();

        string[] lines = yaml.Split('\n');
        int checkouts = lines.Count(line => line.Contains("uses: actions/checkout@", StringComparison.Ordinal));
        Assert.Equal(4, checkouts);
        foreach (string job in JobNames(yaml))
        {
            string block = JobBlock(yaml, job);
            foreach (string name in StepNames(block))
            {
                string step = Step(block, name);
                if (step.Contains("uses: actions/checkout@", StringComparison.Ordinal))
                {
                    Assert.Contains("          persist-credentials: false\n", step, StringComparison.Ordinal);
                }
            }
        }

        Assert.Equal(checkouts, lines.Count(line => line == "          persist-credentials: false"));
        List<string> runs = RunBlocks(yaml);
        Assert.Equal(4, runs.Count);
        Assert.All(runs, run => Assert.DoesNotContain("${{", run, StringComparison.Ordinal));
        Assert.All(runs, run => Assert.DoesNotContain("github.event", run, StringComparison.Ordinal));
        Assert.All(runs, run => Assert.DoesNotContain("pull_request", run, StringComparison.Ordinal));
    }

    [Fact]
    public void ResultJob_IsTheOneFixedNameCheckAndRunsTheScriptOnTheNeedsResults()
    {
        string yaml = Workflow();
        string result = JobBlock(yaml, "result");

        Assert.Equal("    name: PR tests\n", JobKey(result, "name"));
        Assert.Equal("    if: always()\n", JobKey(result, "if"));
        Assert.Equal("    runs-on: ubuntu-latest\n", JobKey(result, "runs-on"));
        Assert.Equal("    permissions: {}\n", JobKey(result, "permissions"));
        Assert.Equal(["changes", "windows-tests", "macos-tests"], NeededJobs(yaml, "result"));
        Assert.DoesNotContain("matrix", result, StringComparison.Ordinal);
        Assert.DoesNotContain("strategy:", result, StringComparison.Ordinal);
        Assert.Equal(
            "    env:\n"
            + "      CHANGES_RESULT: ${{ needs.changes.result }}\n"
            + "      TESTS_OUTPUT: ${{ needs.changes.outputs.tests }}\n"
            + "      WINDOWS_RESULT: ${{ needs.windows-tests.result }}\n"
            + "      MACOS_RESULT: ${{ needs.macos-tests.result }}\n",
            JobKey(result, "env"));
        Assert.Equal(["Check out the result script", "Decide the result"], StepNames(result));
        Assert.Contains("          sparse-checkout: .github/scripts/pr-tests-result.sh\n", Step(result, "Check out the result script"), StringComparison.Ordinal);
        Assert.Equal(
            ["sh .github/scripts/pr-tests-result.sh \"$CHANGES_RESULT\" \"$TESTS_OUTPUT\" \"$WINDOWS_RESULT\" \"$MACOS_RESULT\""],
            RunBlocks(result));

        // Every job-level name: line: only the result job has one without an expression, so no other check can
        // take the name "PR tests" (changes and the test jobs have no name: key; a matrix job's check name carries
        // its part).
        string[] jobNames = [.. JobsLines(yaml).Where(line => line.StartsWith("    name:", StringComparison.Ordinal))];
        Assert.Equal(["    name: PR tests"], jobNames.Where(line => !line.Contains("${{", StringComparison.Ordinal)));
        Assert.Single(WithoutComments(yaml).Split('\n'), line => line.Contains("PR tests", StringComparison.Ordinal));
        foreach (string job in JobNames(yaml).Where(job => job != "result"))
        {
            Assert.All(JobBlock(yaml, job).Split('\n').Where(line => line.StartsWith("    name:", StringComparison.Ordinal)),
                line => Assert.Contains("${{", line, StringComparison.Ordinal));
        }
    }

    [Fact]
    public void EveryAction_IsPinnedToTheShaReleaseYmlUses()
    {
        string yaml = Workflow();
        string[] releaseUses = [.. WorkflowFile("release.yml").Split('\n')
            .Where(line => line.Contains("uses:", StringComparison.Ordinal))
            .Select(line => line.Trim().TrimStart('-').Trim())];

        string[] uses = [.. yaml.Split('\n').Where(line => line.Contains("uses:", StringComparison.Ordinal))];
        Assert.Equal(6, uses.Length);
        Assert.All(uses, line => Assert.Matches(PinnedUse(), line));
        Assert.All(uses, line => Assert.Contains(line.Trim().TrimStart('-').Trim(), releaseUses));
    }

    [Fact]
    public void Docs_NameTheWorkflowAndTheRequiredCheck()
    {
        string pullRequests = RepoDocs.Doc("pull-requests.md");
        string readme = File.ReadAllText(Path.Combine(RepoFolder(), "README.md"));

        foreach (string doc in new[] { pullRequests, readme })
        {
            Assert.Contains("pull-request.yml", doc, StringComparison.Ordinal);
            Assert.Contains("`PR tests`", doc, StringComparison.Ordinal);
        }

        Assert.Contains("pr-tests-result.sh", pullRequests, StringComparison.Ordinal);
        string tests = RepoDocs.Doc("tests.md");
        Assert.Contains("PullRequestWorkflowTests", tests, StringComparison.Ordinal);
        Assert.Contains("PrTestsResultScriptTests", tests, StringComparison.Ordinal);
    }

    private static string Workflow()
    {
        return WorkflowFile("pull-request.yml");
    }

    private static string WithoutComments(string yaml)
    {
        return string.Join("\n", yaml.Split('\n').Where(line => !line.TrimStart().StartsWith('#')));
    }

    /// <summary>Job-level key <paramref name="key"/> of a job block: its line and the more indented lines after it,
    /// each ending in a newline.</summary>
    private static string JobKey(string job, string key)
    {
        string[] lines = job.Split('\n');
        int start = Array.FindIndex(lines, line => line == "    " + key + ":" || line.StartsWith("    " + key + ": ", StringComparison.Ordinal));
        Assert.True(start >= 0, "missing job key " + key);
        IEnumerable<string> rest = lines.Skip(start + 1).TakeWhile(line => line.StartsWith("      ", StringComparison.Ordinal));
        return string.Join("", new[] { lines[start] }.Concat(rest).Select(line => line + "\n"));
    }
}
