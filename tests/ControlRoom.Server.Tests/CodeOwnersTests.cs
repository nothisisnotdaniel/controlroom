using static ControlRoom.Server.Tests.WorkflowYaml;

namespace ControlRoom.Server.Tests;

/// <summary><c>.github/CODEOWNERS</c> and its mention in <c>docs/pull-requests.md</c> (moved out of CLAUDE.md), read as
/// text: the file holds exactly the one rule
/// <c>/.github/ @nothisisnotdaniel</c>, so every workflow and script change (and a change to the file itself) needs the
/// owner's review once branch protection requires code-owner review (#196).</summary>
public sealed class CodeOwnersTests
{
    private const string Rule = "/.github/";

    private const string Owner = "@nothisisnotdaniel";

    [Fact]
    public void CommittedFile_HasOnlyTheGithubRuleForTheOwner()
    {
        string text = File.ReadAllText(Path.Combine(RepoFolder(), ".github", "CODEOWNERS"));

        Assert.True(HasOnlyTheGithubRule(text), "CODEOWNERS must hold exactly the rule " + Rule + " " + Owner);
        Assert.DoesNotContain('\r', text);
        Assert.EndsWith("\n", text, StringComparison.Ordinal);
    }

    [Fact]
    public void NoOtherCodeOwnersFile_OverridesIt()
    {
        // GitHub reads .github/, the repo root and docs/ in that order; a second copy would be confusing.
        Assert.False(File.Exists(Path.Combine(RepoFolder(), "CODEOWNERS")));
        Assert.False(File.Exists(Path.Combine(RepoFolder(), "docs", "CODEOWNERS")));
    }

    [Theory]
    [InlineData("/.github/ @nothisisnotdaniel\n")]
    [InlineData("/.github/ @nothisisnotdaniel")]
    [InlineData("# owners\n\n/.github/ @nothisisnotdaniel\n\n# end\n")]
    [InlineData("  /.github/\t @nothisisnotdaniel  \n")]
    public void Helper_AcceptsTheOneRule(string text)
    {
        Assert.True(HasOnlyTheGithubRule(text));
    }

    [Theory]
    [InlineData("")]
    [InlineData("\n\n")]
    [InlineData("# only a comment\n# another\n")]
    [InlineData("/.github/\n")]
    [InlineData("/.github/ @someone\n")]
    [InlineData("/.github/ @nothisisnotdaniel @someone\n")]
    [InlineData("/github/ @nothisisnotdaniel\n")]
    [InlineData(".github/ @nothisisnotdaniel\n")]
    [InlineData("# /.github/ @nothisisnotdaniel\n")]
    [InlineData("/.github/ @nothisisnotdaniel\n* @someone\n")]
    [InlineData("/.github/ @nothisisnotdaniel\n/.github/ @nothisisnotdaniel\n")]
    public void Helper_RejectsAnythingElse(string text)
    {
        Assert.False(HasOnlyTheGithubRule(text));
    }

    [Fact]
    public void PullRequestsDoc_NamesTheFileAndTheOwnersStep()
    {
        string doc = File.ReadAllText(Path.Combine(RepoFolder(), "docs", "pull-requests.md"))
            .Replace("\r\n", "\n", StringComparison.Ordinal);
        int start = doc.IndexOf("- **Pull requests:**", StringComparison.Ordinal);
        Assert.True(start >= 0, "missing the Pull requests bullet");
        int end = doc.IndexOf("\n- **", start + 1, StringComparison.Ordinal);
        string bullet = end < 0 ? doc[start..] : doc[start..end];

        Assert.Contains(".github/CODEOWNERS", bullet, StringComparison.Ordinal);
        Assert.Contains("Require review from Code Owners", bullet, StringComparison.Ordinal);
        Assert.Contains("develop", bullet, StringComparison.Ordinal);
        Assert.Contains("CodeOwnersTests", doc, StringComparison.Ordinal);
    }

    /// <summary>True when <paramref name="text"/> has exactly one rule (a non-blank line that does not start with
    /// <c>#</c>) and that rule is the path <c>/.github/</c> with the single owner <c>@nothisisnotdaniel</c>.</summary>
    internal static bool HasOnlyTheGithubRule(string text)
    {
        string[] rules = [.. text.Split('\n')
            .Select(line => line.Trim())
            .Where(line => line.Length > 0 && !line.StartsWith('#'))];
        if (rules.Length != 1)
        {
            return false;
        }

        string[] parts = rules[0].Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 2 && parts[0] == Rule && parts[1] == Owner;
    }
}
