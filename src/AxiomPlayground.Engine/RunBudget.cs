using System.Diagnostics;

namespace AxiomPlayground.Engine;

/// <summary>
/// Cooperative limit of one run: a time budget plus a cancellation token (the Stop button). Nothing interrupts running
/// code by itself (the browser has one thread); the engine and cell code check the budget at safe points.
/// </summary>
public sealed class RunBudget(CancellationToken cancel, TimeSpan? limit = null)
{
    /// <summary>The default time budget of a cell or formula-line run.</summary>
    public static readonly TimeSpan DefaultLimit = TimeSpan.FromSeconds(10);

    /// <summary>The budget of a cell with a sound above: analysing seconds of samples is real work in the browser.</summary>
    public static readonly TimeSpan SoundLimit = TimeSpan.FromSeconds(60);

    private readonly Stopwatch _clock = Stopwatch.StartNew();

    public TimeSpan Limit { get; } = limit ?? DefaultLimit;

    public TimeSpan Elapsed => _clock.Elapsed;

    /// <summary>The reason to stop (cancelled or out of time), or null while the run may continue.</summary>
    public string? Stopped =>
        cancel.IsCancellationRequested ? "Stopped."
        : _clock.Elapsed > Limit ? $"The run exceeded the time budget of {Limit.TotalSeconds:0.#} s."
        : null;

    /// <summary>Throws <see cref="OperationCanceledException"/> when <see cref="Stopped"/> is set.</summary>
    public void ThrowIfStopped()
    {
        if (Stopped is { } reason) throw new OperationCanceledException(reason, cancel);
    }
}
