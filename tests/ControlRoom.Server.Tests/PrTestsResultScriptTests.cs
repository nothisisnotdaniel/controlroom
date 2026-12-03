using System.Runtime.Versioning;

namespace ControlRoom.Server.Tests;

/// <summary><c>.github/scripts/pr-tests-result.sh</c>, run with <c>/bin/sh</c> and the four needs values of the
/// <c>PR tests</c> job: the two passing combinations, and every other one with its fixed stderr line.</summary>
[UnsupportedOSPlatform("windows")]
public sealed class PrTestsResultScriptTests
{
    private const string Script = "pr-tests-result.sh";
    private const string Usage = "Usage: pr-tests-result.sh <changes-result> <tests-output> <windows-result> <macos-result>";
    private const string ChangesFailed = "The changes job did not succeed";
    private const string WindowsFailed = "The Windows tests did not pass";
    private const string MacosFailed = "The macOS tests did not pass";
    private const string WindowsRan = "The Windows tests ran although no tests were due";
    private const string MacosRan = "The macOS tests ran although no tests were due";
    private const string NoOutput = "The changes job gave no tests output of true or false";

    [Theory]
    [InlineData("true", "success", "success", "The tests passed on Windows and macOS")]
    [InlineData("false", "skipped", "skipped", "No tests were due: the pull request changes only the backlog or lessons")]
    public void DueTestsPassedOrNoTestsWereDue_ExitsZero(string tests, string windows, string macos, string message)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        Assert.Equal((0, message + "\n", ""), CiScript.RunWithError(Script, ["success", tests, windows, macos], ""));
    }

    [Theory]
    // The changes job itself did not succeed: no tests output to trust, whatever the rest says.
    [InlineData("failure", "true", "success", "success", ChangesFailed)]
    [InlineData("cancelled", "true", "success", "success", ChangesFailed)]
    [InlineData("skipped", "false", "skipped", "skipped", ChangesFailed)]
    [InlineData("failure", "", "skipped", "skipped", ChangesFailed)]
    [InlineData("cancelled", "", "skipped", "skipped", ChangesFailed)]
    // Tests were due: each failing result in each test position.
    [InlineData("success", "true", "failure", "success", WindowsFailed)]
    [InlineData("success", "true", "cancelled", "success", WindowsFailed)]
    [InlineData("success", "true", "skipped", "success", WindowsFailed)]
    [InlineData("success", "true", "success", "failure", MacosFailed)]
    [InlineData("success", "true", "success", "cancelled", MacosFailed)]
    [InlineData("success", "true", "success", "skipped", MacosFailed)]
    [InlineData("success", "true", "skipped", "skipped", WindowsFailed)]
    [InlineData("success", "true", "failure", "failure", WindowsFailed)]
    // No tests were due, but a test job did not skip.
    [InlineData("success", "false", "success", "skipped", WindowsRan)]
    [InlineData("success", "false", "failure", "skipped", WindowsRan)]
    [InlineData("success", "false", "cancelled", "skipped", WindowsRan)]
    [InlineData("success", "false", "skipped", "success", MacosRan)]
    [InlineData("success", "false", "skipped", "failure", MacosRan)]
    [InlineData("success", "false", "skipped", "cancelled", MacosRan)]
    [InlineData("success", "false", "success", "success", WindowsRan)]
    // Unknown values.
    [InlineData("success", "", "success", "success", NoOutput)]
    [InlineData("success", "yes", "success", "success", NoOutput)]
    [InlineData("success", "TRUE", "success", "success", NoOutput)]
    [InlineData("success", "true ", "success", "success", NoOutput)]
    [InlineData("success", "$(id)", "success", "success", NoOutput)]
    [InlineData("Success", "true", "success", "success", "The changes job has an unknown result")]
    [InlineData("", "true", "success", "success", "The changes job has an unknown result")]
    [InlineData("success", "true", "neutral", "success", "The Windows tests have an unknown result")]
    [InlineData("success", "false", "", "skipped", "The Windows tests have an unknown result")]
    [InlineData("success", "true", "success", "succeeded", "The macOS tests have an unknown result")]
    [InlineData("success", "false", "skipped", "skipped\n", "The macOS tests have an unknown result")]
    public void AnyOtherCombination_ExitsOneWithItsReason(string changes, string tests, string windows, string macos, string reason)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        Assert.Equal((1, "", reason + "\n"), CiScript.RunWithError(Script, [changes, tests, windows, macos], ""));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(5)]
    public void WrongArgumentCount_ExitsOneWithTheUsage(int count)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        string[] arguments = [.. new[] { "success", "true", "success", "success", "success" }.Take(count)];
        Assert.Equal((1, "", Usage + "\n"), CiScript.RunWithError(Script, arguments, ""));
    }
}
