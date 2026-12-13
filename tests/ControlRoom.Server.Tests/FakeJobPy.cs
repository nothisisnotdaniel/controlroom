using System.Collections.Concurrent;

namespace ControlRoom.Server.Tests;

/// <summary>RoomKit's job.py runner seam (<see cref="IJobPyRunner"/>) for tests: records every argument list and
/// answers from <see cref="Respond"/> (by default exit 1 with no output). It starts no process, so no test runs real
/// Python, <c>gh</c> or the network. A run with standard input (<c>backlog story</c>) records its input too; a run without
/// one records <c>null</c>. <see cref="Hold"/> makes every run wait until <see cref="Release"/>, so a test
/// can see the state before the first read finished.</summary>
internal sealed class FakeJobPy : IJobPyRunner
{
    /// <summary>The longest a test waits for job.py runs to be counted; a named bound, never a delay.</summary>
    public static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(30);

    private readonly ConcurrentQueue<(IReadOnlyList<string> Arguments, string? Input)> calls = new();

    private readonly Lock gate = new();

    private readonly List<(int Count, TaskCompletionSource Seen)> waiters = [];

    private TaskCompletionSource? held;

    private int finished;

    /// <summary>The answer for one argument list.</summary>
    public Func<IReadOnlyList<string>, JobPyResult> Respond { get; set; } = _ => new JobPyResult(1, "", "", false);

    /// <summary>Every argument list run so far, in order.</summary>
    public IReadOnlyList<IReadOnlyList<string>> Calls => [.. calls.Select(call => call.Arguments)];

    /// <summary>Each run's standard input, in the order of <see cref="Calls"/>: <c>null</c> for a run without one.
    /// </summary>
    public IReadOnlyList<string?> Inputs => [.. calls.Select(call => call.Input)];

    /// <summary>The <c>backlog show</c> runs so far.</summary>
    public int ShowCount => Calls.Count(IsShow);

    /// <summary>Whether an argument list is a <c>backlog show</c> read.</summary>
    public static bool IsShow(IReadOnlyList<string> arguments)
    {
        return arguments.Contains("backlog") && arguments.Contains("show");
    }

    /// <summary>From now on every run waits until <see cref="Release"/>.</summary>
    public void Hold()
    {
        lock (gate)
        {
            held ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }

    /// <summary>Lets every held run go on.</summary>
    public void Release()
    {
        TaskCompletionSource? open;
        lock (gate)
        {
            open = held;
            held = null;
        }

        open?.TrySetResult();
    }

    /// <summary>Waits until at least <paramref name="count"/> runs have finished (bounded by <see cref="WaitLimit"/>).
    /// </summary>
    public async Task WaitForCalls(int count)
    {
        TaskCompletionSource seen = new(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (gate)
        {
            if (finished >= count)
            {
                return;
            }

            waiters.Add((count, seen));
        }

        await seen.Task.WaitAsync(WaitLimit);
    }

    public Task<JobPyResult> Run(IReadOnlyList<string> arguments, CancellationToken cancellation)
    {
        return Record(arguments, null, cancellation);
    }

    public Task<JobPyResult> Run(IReadOnlyList<string> arguments, string input, CancellationToken cancellation)
    {
        return Record(arguments, input, cancellation);
    }

    private async Task<JobPyResult> Record(IReadOnlyList<string> arguments, string? input,
        CancellationToken cancellation)
    {
        Task? wait;
        lock (gate)
        {
            wait = held?.Task;
        }

        if (wait is not null)
        {
            await wait.WaitAsync(cancellation);
        }

        calls.Enqueue(([.. arguments], input));
        JobPyResult result = Respond(arguments);
        List<TaskCompletionSource> done = [];
        lock (gate)
        {
            finished++;
            foreach ((int count, TaskCompletionSource tcs) in waiters.ToArray())
            {
                if (finished >= count)
                {
                    done.Add(tcs);
                    waiters.Remove((count, tcs));
                }
            }
        }

        foreach (TaskCompletionSource tcs in done)
        {
            tcs.TrySetResult();
        }

        return result;
    }
}
