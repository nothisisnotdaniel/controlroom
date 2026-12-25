using System.Text.RegularExpressions;

namespace ControlRoom.Server.Tests;

/// <summary>The Windows texts of #154, read as text: the update hint in the served <c>board.js</c>, the Windows part of
/// CLAUDE.md's Scripts rule, and the updater error and status sentences of the PowerShell scripts (byte-identical to
/// RoomKit 0.8.0, <c>RoomKitScriptTests</c>). Statements are matched with whitespace collapsed, never line
/// breaks.</summary>
public sealed partial class WindowsScriptTextTests
{
    private const string PolicyStep = "Set-ExecutionPolicy -Scope Process RemoteSigned";

    [Fact]
    public async Task UpdateHint_GivesTheExecutionPolicyStepBeforeTheCommandFromBoardTexts()
    {
        string js;
        using (TempFactoryRoot root = new())
        using (ServerFactory factory = new(root.Path))
        using (HttpClient client = factory.CreateClient())
        {
            js = await client.GetStringAsync("/board.js");
        }

        string flat = Collapse(js);
        string boardTexts = Collapse(Body(js, "const BoardTexts = {", "\n};\n"));
        Match entry = HintEntry().Match(boardTexts);
        Assert.True(entry.Success, "BoardTexts has a windowsUpdateHint entry");
        string hint = string.Concat(entry.Groups["part"].Captures.Select(capture => capture.Value));
        Assert.Contains("Open PowerShell in the extracted release folder", hint, StringComparison.Ordinal);
        int policy = hint.IndexOf(PolicyStep, StringComparison.Ordinal);
        int command = hint.IndexOf("command", StringComparison.Ordinal);
        Assert.True(policy >= 0 && command > policy, "the policy step comes before the command: " + hint);
        Assert.True(hint.IndexOf("first", StringComparison.Ordinal) > policy);

        string render = Collapse(Body(js, "function renderUpdate(", "\n}\n"));
        Assert.Contains(
            "if (command.startsWith(\".\\\\launch-agent.ps1 \")) { text.append(BoardTexts.windowsUpdateHint); }",
            render, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(flat, Regex.Escape("BoardTexts.windowsUpdateHint")));
        Assert.Contains("await navigator.clipboard.writeText(command);", render, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(flat, Regex.Escape("navigator.clipboard.writeText(")));
        Assert.DoesNotContain("Run this command in PowerShell from the extracted release folder.", js,
            StringComparison.Ordinal);
    }

    [Fact]
    public void ClaudeMd_ScriptsRuleListsTheOutboundCallsOfBothPowerShellScripts()
    {
        string text = Collapse(File.ReadAllText(Path.Combine(RepoCopy.RepoFolder(), "CLAUDE.md")));
        int start = text.IndexOf("- Scripts (`launch-agent.sh`, `updater.sh`)", StringComparison.Ordinal);
        int end = text.IndexOf("- Release signing", start + 1, StringComparison.Ordinal);
        Assert.True(start >= 0 && end > start, "CLAUDE.md has the Scripts rule");
        string rule = text[start..end];

        foreach (string part in new[]
                 {
                     "`scripts/launch-agent.ps1`", "`scripts/updater.ps1`", "never read the token",
                     "`GET https://api.github.com/repos/nothisisnotdaniel/controlroom/releases?per_page=100&page=N`",
                     "up to 10 pages", "on both channels", "1 MiB, 30 s",
                     "`https://github.com/nothisisnotdaniel/controlroom/releases/download/<tag>/`",
                     "4 KiB and 200 MiB", "at most 6 redirects", "only `https` on port 443 without userinfo",
                     "`github.com` (same path only)", "`release-assets.githubusercontent.com`",
                     "`objects.githubusercontent.com`", "`HttpWebRequest`", "system proxy", "`AllowAutoRedirect` off",
                     "no `Authorization`", "`GET http://127.0.0.1:8100/health` (4 KiB, 2 s)",
                     "dot-sources", "none of its own",
                 })
        {
            Assert.Contains(part, rule, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData("ZIP digest refused.")]
    [InlineData("Release verification failed.")]
    [InlineData("Download failed.")]
    [InlineData("Invalid response.")]
    public void UpdaterErrors_EachEndsWithANextStepAndNoSecret(string first)
    {
        string script = ReadScript("updater.ps1");
        int count = 0;
        int at = script.IndexOf(first, StringComparison.Ordinal);
        while (at >= 0)
        {
            Assert.True(at > 0 && script[at - 1] == '\'', first + " starts a single-quoted literal");
            int close = script.IndexOf('\'', at);
            Assert.True(close > at, first + " literal is closed");
            string literal = script[at..close];
            Assert.Matches("^" + Regex.Escape(first) + " [A-Z][^.]*\\.$", literal);
            Assert.DoesNotContain("$", literal, StringComparison.Ordinal);
            Assert.DoesNotContain("://", literal, StringComparison.Ordinal);
            Assert.DoesNotContain("token", literal, StringComparison.OrdinalIgnoreCase);
            count++;
            at = script.IndexOf(first, close, StringComparison.Ordinal);
        }

        Assert.True(count > 0, first + " is in updater.ps1");
    }

    [Fact]
    public void Status_GetRoomStatusReturnsOnlyPlainSentences()
    {
        string body = Collapse(Body(ReadScript("launch-agent.ps1"), "function Get-RoomStatus {", "\n}\n"));

        string[] returns = ReturnStatement().Matches(body).Select(match => match.Value).ToArray();
        Assert.Equal(
            [
                "return 'Installed and running.'",
                "return \"Installed but not running. Check the $TaskPrefix tasks in Task Scheduler.\"",
                "return 'Not installed.'",
            ],
            returns);
        Assert.DoesNotContain("Installed=", body, StringComparison.Ordinal);
        Assert.DoesNotContain("Running=", body, StringComparison.Ordinal);
    }

    private static string ReadScript(string name)
    {
        return File.ReadAllText(Path.Combine(RepoCopy.RepoFolder(), "scripts", name))
            .Replace("\r\n", "\n", StringComparison.Ordinal);
    }

    private static string Body(string text, string start, string endMarker)
    {
        string normal = text.Replace("\r\n", "\n", StringComparison.Ordinal);
        int from = normal.IndexOf(start, StringComparison.Ordinal);
        Assert.True(from >= 0, start + " not found");
        int end = normal.IndexOf(endMarker, from, StringComparison.Ordinal);
        Assert.True(end > from, start + " has no end");
        return normal[from..end];
    }

    private static string Collapse(string text)
    {
        return Whitespace().Replace(text, " ");
    }

    [GeneratedRegex("\\s+")]
    private static partial Regex Whitespace();

    [GeneratedRegex("windowsUpdateHint: \"(?<part>[^\"]*)\"(?: \\+ \"(?<part>[^\"]*)\")*,")]
    private static partial Regex HintEntry();

    [GeneratedRegex("return (?:'[^']*'|\"[^\"]*\")")]
    private static partial Regex ReturnStatement();
}
