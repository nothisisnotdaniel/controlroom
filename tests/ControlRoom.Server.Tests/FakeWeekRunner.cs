using System.Collections.Concurrent;

namespace ControlRoom.Server.Tests;

/// <summary>A fake <see cref="IWeekRunner"/>: records each argument list and answers with canned output, never
/// starting a process. <see cref="List"/> answers the list run, <see cref="Plan"/> the plan run (each <c>null</c>
/// means "could not run"); <see cref="Throw"/> makes every run throw.</summary>
internal sealed class FakeWeekRunner : IWeekRunner
{
    private readonly ConcurrentQueue<IReadOnlyList<string>> calls = new();

    public WeekRun? List { get; set; } = new(0, "[]");

    public WeekRun? Plan { get; set; } = new(0, "{}");

    public bool Throw { get; set; }

    /// <summary>Every argument list, in call order.</summary>
    public IReadOnlyList<IReadOnlyList<string>> Calls => [.. calls];

    public Task<WeekRun?> RunAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        calls.Enqueue([.. arguments]);
        if (Throw)
        {
            throw new InvalidOperationException("secret /path stderr text");
        }

        return Task.FromResult(arguments.Contains("--list") ? List : Plan);
    }
}
