using System.Text.Json;
using AxiomPlayground.Engine;
using Microsoft.JSInterop;

namespace AxiomPlayground.Web;

/// <summary>
/// Page side of the engine worker. Every request waits for the one before it (a gate), turns the replies into the engine's
/// result types, and remembers which cells ran successfully. <see cref="StopAsync"/> terminates the worker, so a loop or a
/// long library call stops for good; the next request, or the background restore Stop starts, first replays the cells
/// that ran successfully in a fresh worker, so the notebook and the formula line see their values again.
/// </summary>
public sealed class PlaygroundClient(IJSRuntime js)
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly CellLedger _ledger = new();
    private IReadOnlyList<string> _order = [];
    private bool _restoreNeeded;
    private int _stops;
    private int _crashes;
    private readonly LanguageQueue _language = new();
    private readonly Dictionary<string, IReadOnlyDictionary<string, double>> _controls = [];
    private readonly Dictionary<string, IReadOnlyDictionary<string, string>> _texts = [];

    /// <summary>Raised when the state of a run, a restore or the busy flags changed.</summary>
    public event Action? Changed;

    /// <summary>Raised for each cell a restore ran again, with its new result.</summary>
    public event Action<string, CellResult>? CellRestored;

    /// <summary>True while a cell or a query runs in the worker.</summary>
    public bool Busy { get; private set; }

    /// <summary>True while the cells are replayed after a Stop.</summary>
    public bool Restoring { get; private set; }

    /// <summary>Starts the worker in the background (the first request would start it anyway).</summary>
    public ValueTask StartAsync() => js.InvokeVoidAsync("axiomWorker.start");

    /// <summary>A formula-line answer; <see cref="Kind"/> is the intent kind (null for an error).</summary>
    public sealed record QueryOutcome(QueryResult Result, string? Kind);

    /// <summary>
    /// Completion, signature help, symbol information or a documentation entry as JSON, or null. It does not wait for runs:
    /// while the engine is busy or restoring the request is dropped. It changes neither the busy flags nor the ledger.
    /// </summary>
    public Task<string?> LanguageAsync(string kind, string id, string text, int position, IReadOnlyList<string> order)
    {
        if (Busy || Restoring || _restoreNeeded) return Task.FromResult<string?>(null);
        // every editor waits for its own colours (position 1: sample code in one of its cards)
        return _language.RunAsync(kind == "colors" ? $"{kind} {id} {position}" : kind, async () =>
        {
            if (Busy || Restoring) return null;
            var request = kind == "doc" ? new WorkerRequest(kind, Input: text) : new WorkerRequest(kind, id, text, order, Position: position);
            var reply = await Send(request);
            return reply.Assist is { } assist ? JsonSerializer.Serialize(assist, DocIndex.Json) : null;
        });
    }

    public async Task<CellResult> RunCellAsync(string id, string code, IReadOnlyList<string> order)
    {
        await _gate.WaitAsync();
        SetBusy(true);
        try
        {
            _order = order.ToList();
            await RestoreIfNeededAsync();
            var result = await SendCellAsync(id, code, _order);
            _ledger.Record(id, code, result.Succeeded);
            return result;
        }
        catch (EngineStoppedException ex)
        {
            _ledger.Record(id, code, false);
            return new CellResult(null, null, "", [ex.Message], TimeSpan.Zero);
        }
        finally
        {
            SetBusy(false);
            _gate.Release();
        }
    }

    public async Task<QueryOutcome> RunQueryAsync(string input)
    {
        await _gate.WaitAsync();
        SetBusy(true);
        try
        {
            await RestoreIfNeededAsync();
            var reply = await Send(new WorkerRequest("query", Input: input));
            return reply.Query is { } q
                ? new QueryOutcome(PlaygroundProtocol.FromDto(q), q.Kind)
                : new QueryOutcome(new QueryResult(input, null, null, [], reply.Error ?? "The engine gave no answer."), null);
        }
        catch (EngineStoppedException ex)
        {
            return new QueryOutcome(new QueryResult(input, null, null, [], ex.Message), null);
        }
        finally
        {
            SetBusy(false);
            _gate.Release();
        }
    }

    /// <summary>
    /// Stops the run in progress (its worker is terminated, the next request starts a new one) and restores the cells in
    /// the background. The page stays usable; a request made meanwhile waits for the restore before it runs.
    /// </summary>
    public async Task StopAsync(IReadOnlyList<string> order)
    {
        _order = order.ToList();
        _restoreNeeded = true;
        _stops++;
        await js.InvokeVoidAsync("axiomWorker.restart");
        _ = RestoreInBackgroundAsync();
    }

    /// <summary>Forgets a removed cell so that it is not replayed.</summary>
    public void Forget(string id)
    {
        _ledger.Forget(id);
        _controls.Remove(id);
        _texts.Remove(id);
    }

    /// <summary>The positions of a cell's controls, or null while they are at their start values.</summary>
    public IReadOnlyDictionary<string, double>? ControlsOf(string id) => _controls.GetValueOrDefault(id);

    /// <summary>The states of a cell's number fields, or null while they are at their start values.</summary>
    public IReadOnlyDictionary<string, string>? TextsOf(string id) => _texts.GetValueOrDefault(id);

    /// <summary>Sets what the next run of a cell starts with (from a link); null forgets it.</summary>
    public void SetControls(string id, IReadOnlyDictionary<string, double>? values, IReadOnlyDictionary<string, string>? texts = null)
    {
        if (values is null) _controls.Remove(id);
        else _controls[id] = values;
        if (texts is null) _texts.Remove(id);
        else _texts[id] = texts;
    }

    /// <summary>The live result of a cell with these control positions. It does not mark the page as busy.</summary>
    public async Task<LiveOutput> LiveAsync(string id, IReadOnlyDictionary<string, double> values,
        IReadOnlyDictionary<string, string>? texts = null)
    {
        await _gate.WaitAsync();
        try
        {
            await RestoreIfNeededAsync();
            var reply = await Send(new WorkerRequest("live", id, Values: values, Texts: texts));
            if (reply.Live is { } live)
            {
                // only positions that gave an answer are replayed: one that hung the engine must not hang it again
                _controls[id] = values;
                if (texts is { Count: > 0 }) _texts[id] = texts;
                return live;
            }
            return Failed(reply.Error ?? "Run the cell again to use its controls.");
        }
        catch (EngineStoppedException ex)
        {
            return Failed(ex.Message);
        }
        finally
        {
            _gate.Release();
        }

        static LiveOutput Failed(string message) => new(null, null, "", null, message, 0);
    }

    private async Task RestoreInBackgroundAsync()
    {
        await _gate.WaitAsync();
        try
        {
            await RestoreIfNeededAsync();
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Replays the successful cells after a Stop (or a crash). Runs under the gate, before the request that follows.</summary>
    private async Task RestoreIfNeededAsync()
    {
        // a worker that crashed, also while idle, lost the session
        var crashes = await js.InvokeAsync<int>("axiomWorker.crashes");
        if (crashes != _crashes) (_crashes, _restoreNeeded) = (crashes, true);
        if (!_restoreNeeded) return;
        _restoreNeeded = false;
        Restoring = true;
        Changed?.Invoke();
        try
        {
            foreach (var (id, code) in _ledger.ReplayPlan(_order))
            {
                int stops = _stops;
                CellResult result;
                try { result = await SendCellAsync(id, code, _order); }
                catch (EngineStoppedException ex)
                {
                    // the next request tries again; a cell that took the worker down is not replayed a second time
                    _restoreNeeded = true;
                    if (stops != _stops) return;
                    _ledger.Record(id, code, false);
                    CellRestored?.Invoke(id, new CellResult(null, null, "", [ex.Message], TimeSpan.Zero));
                    return;
                }
                _ledger.Record(id, code, result.Succeeded);
                CellRestored?.Invoke(id, result);
            }
        }
        finally
        {
            Restoring = false;
            Changed?.Invoke();
        }
    }

    private async Task<CellResult> SendCellAsync(string id, string code, IReadOnlyList<string> order)
    {
        var reply = await Send(new WorkerRequest("cell", id, code, order, Values: ControlsOf(id), Texts: TextsOf(id)));
        return reply.Cell is { } cell
            ? PlaygroundProtocol.FromDto(cell)
            : new CellResult(null, null, "", [reply.Error ?? "The engine gave no answer."], TimeSpan.Zero);
    }

    private async Task<WorkerReply> Send(WorkerRequest request)
    {
        string json = JsonSerializer.Serialize(request, PlaygroundProtocol.Json);
        string reply;
        try
        {
            reply = await js.InvokeAsync<string>("axiomWorker.request", json);
        }
        catch (JSException ex)
        {
            // the message of a rejected promise carries the JavaScript stack after its first line
            throw new EngineStoppedException(ex.Message.Split('\n')[0].Trim());
        }
        return JsonSerializer.Deserialize<WorkerReply>(reply, PlaygroundProtocol.Json)
            ?? throw new InvalidOperationException("The engine sent an empty reply.");
    }

    private void SetBusy(bool busy)
    {
        Busy = busy;
        Changed?.Invoke();
    }

    /// <summary>The worker went away while a request waited for its reply (Stop, or a crash).</summary>
    private sealed class EngineStoppedException(string message) : Exception(message);
}
