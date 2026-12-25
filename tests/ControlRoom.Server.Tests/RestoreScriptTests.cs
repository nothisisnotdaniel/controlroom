using System.Diagnostics;
using System.Globalization;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;

namespace ControlRoom.Server.Tests;

/// <summary><c>scripts/restore.sh</c>, copied into a temp folder and run with <c>/bin/sh</c>, a fixed <c>USER</c>
/// and fake <c>security</c> and <c>dotnet</c> first on <c>PATH</c> that log their arguments and their value of
/// <c>NuGetPackageSourceCredentials_github</c>. Nothing reads the real Keychain.</summary>
[UnsupportedOSPlatform("windows")]
public sealed class RestoreScriptTests
{
    private const string Token = "ghp_TestToken123";
    private const string User = "tester";
    private const string Variable = "NuGetPackageSourceCredentials_github";
    private const string Credential = "Username=nothisisnotdaniel;Password=" + Token;
    private const string RefusedLine = "scripts/restore.sh refuses --configfile, --source, -s, response files and "
        + "restore source properties: the token may only go to the github source of nuget.config.\n";

    [Fact]
    public void Success_RunsDotnetRestoreOnceFromTheRepoRootWithTheKeychainToken()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using Fake fake = new();

        Result result = fake.Run("--locked-mode", "a b");

        Assert.Equal(0, result.Exit);
        Assert.Equal(["restore", "--disable-build-servers", "-nodeReuse:false", "--locked-mode", "a b"], fake.DotnetArgs());
        Assert.Equal([fake.Folder], fake.DotnetValues("pwd"));
        Assert.Equal([Credential], fake.DotnetValues("env"));
        Assert.Equal(
            [["find-generic-password", "-s", "roomkit-nuget", "-a", User],
             ["find-generic-password", "-s", "roomkit-nuget", "-a", User, "-w"]],
            fake.SecurityCalls());
        Assert.DoesNotContain(Token, result.Stdout + result.Stderr, StringComparison.Ordinal);
    }

    [Fact]
    public void DotnetFailure_ExitsWithDotnetsCodeAndPrintsNoToken()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using Fake fake = new();
        fake.DotnetExit = 1;

        Result result = fake.Run();

        Assert.Equal(1, result.Exit);
        Assert.Equal(["restore", "--disable-build-servers", "-nodeReuse:false"], fake.DotnetArgs());
        Assert.DoesNotContain(Token, result.Stdout + result.Stderr, StringComparison.Ordinal);
    }

    [Fact]
    public void EmptyUser_UsesTheAccountFromIdUn()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using Fake fake = new();

        Result result = fake.RunWith(user: "");

        Assert.Equal(0, result.Exit);
        Assert.Equal(["find-generic-password", "-s", "roomkit-nuget", "-a", Environment.UserName], fake.SecurityCalls()[0]);
    }

    [Fact]
    public void Security_NeverSeesTheCredentialVariable()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using Fake fake = new();

        fake.Run();

        Assert.Equal(["unset", "unset"], fake.SecurityEnvironments());
    }

    [Fact]
    public void ScriptText_SetsTheVariableOnlyAsAPrefixOfDotnetRestore()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        string path = Path.Combine(Fake.RepoFolder(), "scripts", "restore.sh");
        string text = File.ReadAllText(path);
        string[] lines = text.Split('\n');

        Assert.Equal("#!/bin/sh", lines[0]);
        Assert.Contains("set -u", lines);
        Assert.DoesNotContain("export", text, StringComparison.Ordinal);
        Assert.DoesNotContain("set -a", text, StringComparison.Ordinal);
        string line = Assert.Single(lines, l => l.Contains(Variable + "=", StringComparison.Ordinal));
        Assert.Matches(new Regex("^" + Variable + "=\"[^\"]*\" dotnet restore "), line);
        UnixFileMode executable = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
            | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute;
        Assert.Equal(executable, File.GetUnixFileMode(path));
    }

    [Fact]
    public void PresetVariable_WarnsWithoutItsValueAndUsesTheKeychainToken()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using Fake fake = new();

        Result result = fake.RunWith(preset: "Username=x;Password=OLDSECRET");

        Assert.Equal(0, result.Exit);
        Assert.Contains(Variable, result.Stderr, StringComparison.Ordinal);
        Assert.DoesNotContain("OLDSECRET", result.Stdout + result.Stderr, StringComparison.Ordinal);
        Assert.DoesNotContain(Token, result.Stdout + result.Stderr, StringComparison.Ordinal);
        Assert.Equal([Credential], fake.DotnetValues("env"));
        Assert.Equal(["unset", "unset"], fake.SecurityEnvironments());
    }

    [Fact]
    public void MissingItem_ExitsOneWithTheAddCommandAndNeverReadsTheToken()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using Fake fake = new();
        fake.LookupExit = 44;

        Result result = fake.Run();

        Assert.Equal(1, result.Exit);
        string line = Assert.Single(result.Stderr.TrimEnd('\n').Split('\n'));
        Assert.Contains("roomkit-nuget", line, StringComparison.Ordinal);
        Assert.Contains("security add-generic-password", line, StringComparison.Ordinal);
        Assert.Empty(fake.DotnetArgs());
        Assert.Equal([["find-generic-password", "-s", "roomkit-nuget", "-a", User]], fake.SecurityCalls());
        Assert.DoesNotContain(Token, result.Stdout + result.Stderr, StringComparison.Ordinal);
    }

    [Fact]
    public void ReadDenied_ExitsOneWithOneLineAndNoDotnet()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using Fake fake = new();
        fake.ReadExit = 128;

        Result result = fake.Run();

        Assert.Equal(1, result.Exit);
        string line = Assert.Single(result.Stderr.TrimEnd('\n').Split('\n'));
        Assert.Contains("did not hand out the token", line, StringComparison.Ordinal);
        Assert.Empty(fake.DotnetArgs());
        Assert.DoesNotContain(Token, result.Stdout + result.Stderr, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("ghp_TestToken123;Password=x")]
    [InlineData("ghp_Test\nToken123")]
    [InlineData("ghp_Test-Token123")]
    [InlineData("ghp_Test Token123")]
    [InlineData("ghp_TestTökén123")]
    [InlineData("LONG")]
    public void RefusedToken_ExitsTwoWithoutDotnet(string token)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        string value = token == "LONG" ? new string('a', 256) : token;
        using Fake fake = new();
        fake.Token = value;

        Result result = fake.Run();

        Assert.Equal(2, result.Exit);
        Assert.Equal("The token is refused.\n", result.Stderr);
        Assert.Equal("", result.Stdout);
        Assert.Empty(fake.DotnetArgs());
    }

    [Fact]
    public void LongestAllowedToken_IsUsed()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        string token = new('a', 255);
        using Fake fake = new();
        fake.Token = token;

        Result result = fake.Run();

        Assert.Equal(0, result.Exit);
        Assert.Equal(["Username=nothisisnotdaniel;Password=" + token], fake.DotnetValues("env"));
    }

    [Fact]
    public void NoSecurityOnPath_ExitsOneSayingItNeedsTheKeychain()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using Fake fake = new();
        string bin = fake.NoSecurityBin();
        Assert.False(File.Exists(Path.Combine(bin, "security")));

        Result result = fake.RunWith(path: bin);

        Assert.Equal(1, result.Exit);
        Assert.Contains("needs the macOS Keychain", result.Stderr, StringComparison.Ordinal);
        Assert.Empty(fake.DotnetArgs());
        Assert.Empty(fake.SecurityCalls());
    }

    [Theory]
    [InlineData("CLAUDE.md")]
    [InlineData("README.md")]
    public void Docs_NameTheScriptAndTheKeychainItem(string file)
    {
        string text = File.ReadAllText(Path.Combine(Fake.RepoFolder(), file));

        Assert.Contains("scripts/restore.sh", text, StringComparison.Ordinal);
        Assert.Contains("roomkit-nuget", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("--configfile", "x")]
    [InlineData("--configfile=x")]
    [InlineData("--configfile:x")]
    [InlineData("--source", "x")]
    [InlineData("--source=x")]
    [InlineData("--source:x")]
    [InlineData("-s", "x")]
    [InlineData("-s=x")]
    [InlineData("-s:x")]
    [InlineData("-sx")]
    [InlineData("--SOURCE", "x")]
    [InlineData("--ConfigFile=x")]
    [InlineData("-S", "x")]
    [InlineData("--locked-mode", "--source", "x")]
    [InlineData("--", "-s", "x")]
    [InlineData("@restore.rsp")]
    [InlineData("-p:RestoreSources=x")]
    [InlineData("/p:restoreconfigfile=x")]
    [InlineData("-property:RestoreAdditionalProjectSources=x")]
    public void RefusedArgument_ExitsOneBeforeTheKeychainAndDotnet(params string[] arguments)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using Fake fake = new();

        Result result = fake.Run(arguments);

        Assert.Equal(1, result.Exit);
        Assert.Equal(RefusedLine, result.Stderr);
        Assert.Equal("", result.Stdout);
        Assert.Empty(fake.DotnetArgs());
        Assert.Empty(fake.SecurityCalls());
    }

    [Fact]
    public void AllowedArguments_PassThroughUnchanged()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using Fake fake = new();

        Result result = fake.Run("--locked-mode", "-v", "q", "--no-cache", "--sources-ignored", "x--source");

        Assert.Equal(0, result.Exit);
        Assert.Equal(
            ["restore", "--disable-build-servers", "-nodeReuse:false", "--locked-mode", "-v", "q", "--no-cache", "--sources-ignored", "x--source"],
            fake.DotnetArgs());
    }

    [Fact]
    public void ScriptText_EndsWithTheDotnetRestoreLineAndNoExitStatusLine()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        string[] lines = File.ReadAllText(Path.Combine(Fake.RepoFolder(), "scripts", "restore.sh")).Split('\n');

        string last = lines.Last(l => l.Trim().Length > 0);
        Assert.StartsWith(Variable + "=", last, StringComparison.Ordinal);
        Assert.Contains(" dotnet restore --disable-build-servers -nodeReuse:false \"$@\"", last, StringComparison.Ordinal);
        Assert.DoesNotContain(lines, l => l.Trim() == "exit $?");
    }

    [Fact]
    public void Readme_SaysTheRestoreRunsWithoutLastingBuildServers()
    {
        string text = File.ReadAllText(Path.Combine(Fake.RepoFolder(), "README.md"));

        Assert.Contains("--disable-build-servers -nodeReuse:false", text, StringComparison.Ordinal);
    }

    private sealed record Result(int Exit, string Stdout, string Stderr);

    /// <summary>A temp folder with a copy of the script at <c>scripts/restore.sh</c>, and <c>bin/</c> with the fake
    /// <c>security</c> and <c>dotnet</c>, their canned answers, exit codes and logs.</summary>
    private sealed class Fake : IDisposable
    {
        private const UnixFileMode Executable = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

        public Fake()
        {
            Folder = Path.Combine(Path.GetTempPath(), "controlroom-restore-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(Folder, "scripts"));
            Directory.CreateDirectory(Path.Combine(Folder, "bin"));
            string script = Path.Combine(Folder, "scripts", "restore.sh");
            File.Copy(Path.Combine(RepoFolder(), "scripts", "restore.sh"), script);
            File.SetUnixFileMode(script, Executable);
            WriteExecutable(Path.Combine(Folder, "bin", "security"),
                "#!/bin/sh\n"
                + "dir='" + Folder + "'\n"
                + "for arg in \"$@\"; do printf '%s\\n' \"$arg\" >> \"$dir/security.log\"; done\n"
                + "if [ -n \"${" + Variable + "+x}\" ]; then printf 'env=set\\n' >> \"$dir/security.log\"; "
                + "else printf 'env=unset\\n' >> \"$dir/security.log\"; fi\n"
                + "printf '%s\\n' '--end--' >> \"$dir/security.log\"\n"
                + "case \" $* \" in\n"
                + "  *' -w '*) cat \"$dir/token\"; printf '\\n'; read code < \"$dir/read-exit\"; exit \"$code\" ;;\n"
                + "esac\n"
                + "read code < \"$dir/lookup-exit\"\n"
                + "exit \"$code\"\n");
            WriteExecutable(Path.Combine(Folder, "bin", "dotnet"), DotnetFake());
            Token = RestoreScriptTests.Token;
            LookupExit = 0;
            ReadExit = 0;
            DotnetExit = 0;
        }

        public string Folder { get; }

        public string Token
        {
            set => File.WriteAllText(Path.Combine(Folder, "token"), value);
        }

        public int LookupExit
        {
            set => WriteNumber("lookup-exit", value);
        }

        public int ReadExit
        {
            set => WriteNumber("read-exit", value);
        }

        public int DotnetExit
        {
            set => WriteNumber("dotnet-exit", value);
        }

        /// <summary>A <c>PATH</c> folder with only the fake <c>dotnet</c> and links to the external tools the script
        /// uses, so a run with it as the whole <c>PATH</c> has no <c>security</c>.</summary>
        public string NoSecurityBin()
        {
            string bin = Path.Combine(Folder, "nosec-bin");
            Directory.CreateDirectory(bin);
            WriteExecutable(Path.Combine(bin, "dotnet"), DotnetFake());
            foreach (string tool in new[] { "dirname", "id", "tr" })
            {
                string target = File.Exists("/usr/bin/" + tool) ? "/usr/bin/" + tool : "/bin/" + tool;
                File.CreateSymbolicLink(Path.Combine(bin, tool), target);
            }

            return bin;
        }

        public Result Run(params string[] arguments)
        {
            return Run(arguments, User, null, null);
        }

        public Result RunWith(string? user = User, string? preset = null, string? path = null)
        {
            return Run([], user, preset, path);
        }

        /// <summary>The fake <c>dotnet</c>'s arguments (one call at most is expected).</summary>
        public List<string> DotnetArgs()
        {
            return DotnetValues("arg");
        }

        /// <summary>The fake <c>dotnet</c>'s logged values of one kind: <c>arg</c>, <c>pwd</c> or <c>env</c>.</summary>
        public List<string> DotnetValues(string kind)
        {
            string log = Path.Combine(Folder, "dotnet.log");
            if (!File.Exists(log))
            {
                return [];
            }

            string prefix = kind + "=";
            return File.ReadAllLines(log)
                .Where(line => line.StartsWith(prefix, StringComparison.Ordinal))
                .Select(line => line[prefix.Length..])
                .ToList();
        }

        /// <summary>Each <c>security</c> call's arguments, in call order.</summary>
        public List<List<string>> SecurityCalls()
        {
            return SecurityLog().Select(call => call.Where(line => !line.StartsWith("env=", StringComparison.Ordinal)).ToList()).ToList();
        }

        /// <summary>For each <c>security</c> call, whether the credential variable was <c>set</c> or <c>unset</c>.</summary>
        public List<string> SecurityEnvironments()
        {
            return SecurityLog().Select(call => call.Single(line => line.StartsWith("env=", StringComparison.Ordinal))[4..]).ToList();
        }

        public void Dispose()
        {
            Directory.Delete(Folder, recursive: true);
        }

        public static string RepoFolder()
        {
            DirectoryInfo? current = new(AppContext.BaseDirectory);
            while (current is not null && !File.Exists(Path.Combine(current.FullName, "ControlRoom.slnx")))
            {
                current = current.Parent;
            }

            Assert.NotNull(current);
            return current.FullName;
        }

        private Result Run(string[] arguments, string? user, string? preset, string? path)
        {
            ProcessStartInfo start = new("/bin/sh")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                WorkingDirectory = Path.Combine(Folder, "bin"),
            };
            start.ArgumentList.Add(Path.Combine(Folder, "scripts", "restore.sh"));
            foreach (string argument in arguments)
            {
                start.ArgumentList.Add(argument);
            }

            start.Environment["PATH"] = path ?? Path.Combine(Folder, "bin") + ":/usr/bin:/bin";
            start.Environment["USER"] = user;
            start.Environment.Remove(Variable);
            if (preset is not null)
            {
                start.Environment[Variable] = preset;
            }

            using Process process = Process.Start(start)!;
            Task<string> stdout = process.StandardOutput.ReadToEndAsync();
            Task<string> stderr = process.StandardError.ReadToEndAsync();
            Assert.True(process.WaitForExit(TimeSpan.FromSeconds(30)), "restore.sh did not exit within 30 s");
            process.WaitForExit();
            return new Result(process.ExitCode, stdout.GetAwaiter().GetResult(), stderr.GetAwaiter().GetResult());
        }

        /// <summary>The fake <c>dotnet</c>, built from shell builtins only so it also runs with the no-security
        /// <c>PATH</c>.</summary>
        private string DotnetFake()
        {
            return "#!/bin/sh\n"
                + "dir='" + Folder + "'\n"
                + "for arg in \"$@\"; do printf 'arg=%s\\n' \"$arg\" >> \"$dir/dotnet.log\"; done\n"
                + "printf 'pwd=%s\\n' \"$(pwd)\" >> \"$dir/dotnet.log\"\n"
                + "printf 'env=%s\\n' \"${" + Variable + "-<unset>}\" >> \"$dir/dotnet.log\"\n"
                + "read code < \"$dir/dotnet-exit\"\n"
                + "exit \"$code\"\n";
        }

        private List<List<string>> SecurityLog()
        {
            string log = Path.Combine(Folder, "security.log");
            List<List<string>> calls = [];
            if (!File.Exists(log))
            {
                return calls;
            }

            List<string> current = [];
            foreach (string line in File.ReadAllLines(log))
            {
                if (line == "--end--")
                {
                    calls.Add(current);
                    current = [];
                }
                else
                {
                    current.Add(line);
                }
            }

            return calls;
        }

        private void WriteNumber(string name, int value)
        {
            File.WriteAllText(Path.Combine(Folder, name), value.ToString(CultureInfo.InvariantCulture) + "\n");
        }

        private static void WriteExecutable(string path, string text)
        {
            File.WriteAllText(path, text);
            File.SetUnixFileMode(path, Executable);
        }
    }
}
