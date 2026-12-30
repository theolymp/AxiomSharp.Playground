namespace AxiomPlayground.Engine;

/// <summary>
/// The engine state of one playground page: the results of the notebook cells by stable id, in notebook order, with the
/// live objects they hold (the formula line uses the expression-valued symbols). It lives in the engine worker, which runs
/// one request at a time; the page only sees the DTOs of <see cref="PlaygroundProtocol"/>.
/// </summary>
public sealed class PlaygroundSession
{
    private readonly NotebookRunner _runner = new();
    private readonly Dictionary<string, CellResult> _results = new(StringComparer.Ordinal);
    private List<string> _order = [];
    private readonly DocIndex _docs = new();

    /// <summary>Adds one file of the documentation index (see <see cref="DocBuilder"/>).</summary>
    public void AddDocs(string json) => _docs.Add(json);

    /// <summary>Opens a WAV file for the cells; a file that cannot be read leaves the one before in place.</summary>
    public WavInfo OpenWav(byte[] bytes)
    {
        var (audio, info) = Sound.Open(bytes);
        if (audio is not null) _runner.Wav = audio;
        return info;
    }

    /// <summary>A language request. It reads the results of the cells above and changes nothing.</summary>
    public AssistDto Assist(WorkerRequest request)
    {
        if (request.Op == "doc") return new AssistDto(Doc: _docs.Find(request.Input));
        var order = request.Order ?? [];
        var above = order.TakeWhile(i => i != request.Id).Select(i => _results.GetValueOrDefault(i)).ToList();
        var service = new LanguageService(_docs);
        var code = request.Code ?? "";
        return request.Op switch
        {
            "complete" => new AssistDto(Completion: service.Complete(code, request.Position, above)),
            "signature" => new AssistDto(Signatures: service.Signatures(code, request.Position, above)),
            _ => new AssistDto(Info: service.Describe(code, request.Position, above)),
        };
    }

    /// <summary>
    /// Runs one cell. <paramref name="order"/> is the notebook order of all cell ids; the cells above <paramref name="id"/>
    /// are the ones whose results the cell sees. Cells that left the notebook are forgotten.
    /// </summary>
    public async Task<CellResult> RunCellAsync(string id, string code, IReadOnlyList<string> order)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(order);
        _order = order.ToList();
        foreach (var gone in _results.Keys.Where(k => !_order.Contains(k)).ToList()) _results.Remove(gone);
        int index = _order.IndexOf(id);
        var above = (index < 0 ? _order : _order.Take(index)).Select(i => _results.GetValueOrDefault(i)).ToList();
        var result = await _runner.RunAsync(code, above, new RunBudget(CancellationToken.None));
        _results[id] = result;
        return result;
    }

    /// <summary>A formula-line query in which the symbols of the cells (last successful runs) stand for their values.</summary>
    public async Task<QueryResult> RunQueryAsync(string input)
    {
        var table = SymbolTable.From(_order.Select(id => _results.GetValueOrDefault(id)));
        var budget = new RunBudget(CancellationToken.None);
        // the formula line shows simplified forms under the same budget as the cells (see ExpressionDisplay)
        NotebookHelpers.Budget = budget;
        try { return await table.QueryAsync(input ?? "", budget); }
        finally { NotebookHelpers.Budget = null; }
    }
}

/// <summary>
/// What the page remembers about the cells to restore them after the engine worker was restarted: the source of each
/// cell's last run and whether that run succeeded. Only successful cells are replayed, in notebook order, with the source
/// they last ran with (a failed cell contributed nothing to the session anyway).
/// </summary>
public sealed class CellLedger
{
    private readonly Dictionary<string, (string Code, bool Succeeded)> _last = new(StringComparer.Ordinal);

    public void Record(string id, string code, bool succeeded) => _last[id] = (code, succeeded);

    public void Forget(string id) => _last.Remove(id);

    /// <summary>The cells to run again, in the order of <paramref name="order"/>, with the source of their last successful run.</summary>
    public IReadOnlyList<(string Id, string Code)> ReplayPlan(IReadOnlyList<string> order) =>
        order.Where(id => _last.TryGetValue(id, out var run) && run.Succeeded)
             .Select(id => (id, _last[id].Code))
             .ToList();
}
