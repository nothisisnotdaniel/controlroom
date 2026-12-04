using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace ControlRoom.Server;

/// <summary>One finished <c>job.py week</c> run: its exit code and its whole stdout (UTF-8).</summary>
internal sealed record WeekRun(int ExitCode, string Output);

/// <summary>Runs one of the two fixed <c>job.py week</c> argument lists (<see cref="WeekRunner.ListArguments"/>,
/// <see cref="WeekRunner.PlanArguments"/>). Returns <c>null</c> when the run could not be done (refused arguments, a
/// linked or missing <c>job.py</c>, a program that will not start, a timeout or output over the cap). Registered in
/// DI so tests can replace it.</summary>
internal interface IWeekRunner
{
    public Task<WeekRun?> RunAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken);
}

/// <summary>The real <see cref="IWeekRunner"/>: starts the program named by config key <see cref="ConfigKey"/>
/// (never a request; default <c>python3</c>, <c>python</c> on Windows) with <c>ArgumentList</c>, no shell and the
/// factory root as working directory, and only for exactly one of the two fixed argument lists. <c>-B</c> keeps it
/// from writing <c>__pycache__</c> into the root. stdout is capped at <see cref="MaxOutputBytes"/>, a run is stopped
/// after <see cref="Timeout"/> with its process tree killed, only one run happens at a time, and stderr is drained and
/// dropped (never sent or logged).</summary>
internal sealed class WeekRunner : IWeekRunner
{
    public const string ConfigKey = "FACTORY_PYTHON";

    public const int MaxOutputBytes = 2 * 1024 * 1024;

    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private readonly string factoryRoot;

    private readonly SemaphoreSlim gate = new(1, 1);

    public WeekRunner(string factoryRoot, string? program)
    {
        this.factoryRoot = factoryRoot;
        Program = string.IsNullOrWhiteSpace(program) ? DefaultProgram : program;
    }

    /// <summary>The program that is started: the configured one, else the platform default.</summary>
    public string Program { get; }

    public static string DefaultProgram => OperatingSystem.IsWindows() ? "python" : "python3";

    /// <summary>The path of <c>job.py</c>, built from the factory root only.</summary>
    public static string JobPy(string factoryRoot)
    {
        return Path.Combine(factoryRoot, "factory", "tools", "job.py");
    }

    /// <summary><c>-B &lt;root&gt;/factory/tools/job.py week --list --json</c>.</summary>
    public static IReadOnlyList<string> ListArguments(string factoryRoot)
    {
        return ["-B", JobPy(factoryRoot), "week", "--list", "--json"];
    }

    /// <summary><c>-B &lt;root&gt;/factory/tools/job.py week --json --week &lt;YYYYWW&gt;</c>; the week must already
    /// be valid (<see cref="WeekEndpoint.IsWeek"/>).</summary>
    public static IReadOnlyList<string> PlanArguments(string factoryRoot, string week)
    {
        if (!WeekEndpoint.IsWeek(week))
        {
            throw new ArgumentException("not a week", nameof(week));
        }

        return ["-B", JobPy(factoryRoot), "week", "--json", "--week", week];
    }

    /// <summary>Whether the arguments are exactly one of the two fixed lists for this root.</summary>
    public bool IsAllowed(IReadOnlyList<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        if (arguments.SequenceEqual(ListArguments(factoryRoot), StringComparer.Ordinal))
        {
            return true;
        }

        return arguments.Count == 6 && WeekEndpoint.IsWeek(arguments[5])
            && arguments.SequenceEqual(PlanArguments(factoryRoot, arguments[5]), StringComparer.Ordinal);
    }

    /// <summary>The start info for allowed arguments (not started here).</summary>
    public ProcessStartInfo StartInfo(IReadOnlyList<string> arguments)
    {
        if (!IsAllowed(arguments))
        {
            throw new ArgumentException("not an allowed argument list", nameof(arguments));
        }

        ProcessStartInfo start = new()
        {
            FileName = Program,
            UseShellExecute = false,
            WorkingDirectory = factoryRoot,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        foreach (string argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        start.Environment["PYTHONIOENCODING"] = "utf-8";
        start.Environment["PYTHONDONTWRITEBYTECODE"] = "1";
        return start;
    }

    /// <summary>Whether <c>job.py</c> is a regular file and not a link (a dangling link counts as a link).</summary>
    public bool JobPyIsRegularFile()
    {
        try
        {
            FileInfo info = new(JobPy(factoryRoot));
            return info.LinkTarget is null
                && (info.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Directory)) == 0
                && info.Exists;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public async Task<WeekRun?> RunAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        if (!IsAllowed(arguments) || !JobPyIsRegularFile())
        {
            return null;
        }

        await gate.WaitAsync(cancellationToken);
        try
        {
            return await RunOne(StartInfo(arguments), cancellationToken);
        }
        finally
        {
            gate.Release();
        }
    }

    private static async Task<WeekRun?> RunOne(ProcessStartInfo start, CancellationToken cancellationToken)
    {
        using Process process = new() { StartInfo = start };
        try
        {
            if (!process.Start())
            {
                return null;
            }
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or IOException)
        {
            return null;
        }

        using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(Timeout);
        try
        {
            process.StandardInput.Close();
            Task drain = process.StandardError.BaseStream.CopyToAsync(Stream.Null, limit.Token);
            byte[]? output = await ReadCapped(process.StandardOutput.BaseStream, limit.Token);
            if (output is null)
            {
                return null;
            }

            await drain;
            await process.WaitForExitAsync(limit.Token);
            string text;
            try
            {
                text = StrictUtf8.GetString(output);
            }
            catch (DecoderFallbackException)
            {
                return null;
            }

            return new WeekRun(process.ExitCode, text);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (IOException)
        {
            return null;
        }
        finally
        {
            Kill(process);
        }
    }

    /// <summary>The whole stream, or <c>null</c> when it holds more than <see cref="MaxOutputBytes"/>.</summary>
    private static async Task<byte[]?> ReadCapped(Stream stream, CancellationToken cancellationToken)
    {
        using MemoryStream buffer = new();
        byte[] chunk = new byte[81920];
        while (true)
        {
            int read = await stream.ReadAsync(chunk, cancellationToken);
            if (read == 0)
            {
                return buffer.ToArray();
            }

            if (buffer.Length + read > MaxOutputBytes)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }
    }

    private static void Kill(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception
            or NotSupportedException or AggregateException)
        {
            // Already gone or not ours to stop: nothing more to do.
        }
    }
}
