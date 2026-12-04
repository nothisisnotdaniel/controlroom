using System.Diagnostics;

namespace ControlRoom.Server.Tests;

/// <summary>The real <see cref="WeekRunner"/> (#192, AC-3): its start info is checked without starting it; a refused
/// argument list, a missing or linked <c>job.py</c> and a program that will not start give <c>null</c>. No test starts
/// Python.</summary>
public sealed class WeekRunnerTests
{
    [Fact]
    public void StartInfo_UsesTheConfiguredProgramNoShellAndTheFixedListArguments()
    {
        using TempFactoryRoot root = new();
        WeekRunner runner = new(root.Path, "/opt/test/python3.12");

        ProcessStartInfo start = runner.StartInfo(WeekRunner.ListArguments(root.Path));

        Assert.Equal("/opt/test/python3.12", start.FileName);
        Assert.False(start.UseShellExecute);
        Assert.Equal(root.Path, start.WorkingDirectory);
        Assert.Equal(string.Empty, start.Arguments);
        Assert.Equal(WeekApiTests.ListArgs(root.Path), start.ArgumentList);
        Assert.True(start.RedirectStandardOutput);
        Assert.True(start.RedirectStandardError);
    }

    [Fact]
    public void StartInfo_PlanArgumentsCarryTheValidatedWeekOnly()
    {
        using TempFactoryRoot root = new();
        WeekRunner runner = new(root.Path, null);

        ProcessStartInfo start = runner.StartInfo(WeekRunner.PlanArguments(root.Path, "202649"));

        Assert.Equal(WeekApiTests.PlanArgs(root.Path, "202649"), start.ArgumentList);
        Assert.Equal("202649", start.ArgumentList[^1]);
        Assert.Equal(Path.Combine(root.Path, "factory", "tools", "job.py"), start.ArgumentList[1]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Program_DefaultsToPython3OrPythonOnWindows(string? configured)
    {
        using TempFactoryRoot root = new();
        WeekRunner runner = new(root.Path, configured);

        Assert.Equal(OperatingSystem.IsWindows() ? "python" : "python3", runner.Program);
    }

    [Theory]
    [InlineData("20261")]
    [InlineData("202654")]
    [InlineData("2026-49")]
    [InlineData("202649; rm")]
    public void PlanArguments_RefuseAnInvalidWeek(string week)
    {
        Assert.Throws<ArgumentException>(() => WeekRunner.PlanArguments("/root", week));
    }

    [Fact]
    public void OtherArgumentLists_AreRefused()
    {
        using TempFactoryRoot root = new();
        WeekRunner runner = new(root.Path, null);
        using TempFactoryRoot other = new();

        Assert.False(runner.IsAllowed(["-c", "print(1)"]));
        Assert.False(runner.IsAllowed(WeekRunner.ListArguments(other.Path)));
        Assert.False(runner.IsAllowed(
            ["-B", WeekRunner.JobPy(root.Path), "week", "--json", "--week", "202649", "--md"]));
        Assert.False(runner.IsAllowed(["-B", WeekRunner.JobPy(root.Path), "week", "--json", "--week", "2026xx"]));
        Assert.Throws<ArgumentException>(() => runner.StartInfo(["-c", "print(1)"]));
        Assert.True(runner.IsAllowed(WeekRunner.ListArguments(root.Path)));
        Assert.True(runner.IsAllowed(WeekRunner.PlanArguments(root.Path, "202601")));
    }

    [Fact]
    public async Task RefusedArguments_GiveNullWithoutAProcess()
    {
        using TempFactoryRoot root = new();
        WriteJobPy(root.Path);
        WeekRunner runner = new(root.Path, MissingProgram(root.Path));

        Assert.Null(await runner.RunAsync(["-c", "print(1)"], CancellationToken.None));
    }

    [Fact]
    public async Task MissingJobPy_GivesNull()
    {
        using TempFactoryRoot root = new();
        WeekRunner runner = new(root.Path, MissingProgram(root.Path));

        Assert.False(runner.JobPyIsRegularFile());
        Assert.Null(await runner.RunAsync(WeekRunner.ListArguments(root.Path), CancellationToken.None));
    }

    [Fact]
    public async Task LinkedJobPy_GivesNull()
    {
        using TempFactoryRoot root = new();
        string target = Path.Combine(root.Path, "elsewhere.py");
        File.WriteAllText(target, "print('[]')\n");
        string tools = Path.Combine(root.Path, "factory", "tools");
        Directory.CreateDirectory(tools);
        File.CreateSymbolicLink(Path.Combine(tools, "job.py"), target);
        WeekRunner runner = new(root.Path, MissingProgram(root.Path));

        Assert.False(runner.JobPyIsRegularFile());
        Assert.Null(await runner.RunAsync(WeekRunner.ListArguments(root.Path), CancellationToken.None));
    }

    [Fact]
    public async Task ProgramThatWillNotStart_GivesNull()
    {
        using TempFactoryRoot root = new();
        WriteJobPy(root.Path);
        WeekRunner runner = new(root.Path, MissingProgram(root.Path));

        Assert.True(runner.JobPyIsRegularFile());
        Assert.Null(await runner.RunAsync(WeekRunner.ListArguments(root.Path), CancellationToken.None));
    }

    [Fact]
    public void Limits_AreTheDocumentedOnes()
    {
        Assert.Equal(2 * 1024 * 1024, WeekRunner.MaxOutputBytes);
        Assert.Equal(TimeSpan.FromSeconds(30), WeekRunner.Timeout);
        Assert.Equal("FACTORY_PYTHON", WeekRunner.ConfigKey);
    }

    private static void WriteJobPy(string root)
    {
        string tools = Path.Combine(root, "factory", "tools");
        Directory.CreateDirectory(tools);
        File.WriteAllText(Path.Combine(tools, "job.py"), "print('[]')\n");
    }

    // An absolute program path inside the temp root that does not exist, so starting it fails at once.
    private static string MissingProgram(string root)
    {
        return Path.Combine(root, "no-such-python");
    }
}
