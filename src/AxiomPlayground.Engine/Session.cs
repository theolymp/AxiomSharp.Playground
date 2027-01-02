using System.Globalization;
using AxiomSharp.Audio;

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

    // the content of the file cells by cell id
    private readonly Dictionary<string, (object Content, bool Cut, bool Decoded)> _files = new(StringComparer.Ordinal);

    /// <summary>
    /// Gives the file cell <paramref name="id"/> its content; a file that cannot be read leaves the one before in place.
    /// <paramref name="decoded"/> says that the browser turned another format into the WAV bytes.
    /// </summary>
    public OpenedFile OpenFile(string id, string fileName, byte[] bytes, bool decoded = false)
    {
        var (content, cut, error) = Files.Read(decoded ? "decoded.wav" : fileName, bytes);
        if (content is not null) _files[id] = (content, cut, decoded);
        return new OpenedFile(error);
    }

    // a file cell "runs" by handing its content to the cells below
    private CellResult RunFile(string id, FileCell cell)
    {
        static CellResult Failed(string why) => new(null, null, "", [why], TimeSpan.Zero);
        var (content, cut, decoded) = _files.GetValueOrDefault(id);
        if (cell is { IsSample: true, From: SampleSound.Generated }) content = SampleSound.Synthesize();
        if (content is null || content is Dataset != cell.IsData)
            return Failed(cell.IsSample ? "This sound is not loaded yet." : $"Open the file {cell.From} again: it stays on your device and is not part of a link.");
        var values = new Dictionary<string, object?>(StringComparer.Ordinal) { [cell.Name] = content };
        Picture? picture = null;
        string text, type, preview = "";
        if (content is AudioBuffer<double> audio)
        {
            (values["audio"], values["wav"]) = (audio, audio);
            text = string.Create(CultureInfo.InvariantCulture, $"{audio.Duration.ToDouble():0.##} s, {audio.Channels} {(audio.Channels == 1 ? "channel" : "channels")}, {audio.SampleRate} Hz");
            if (cut) text += $" (cut to the first {Sound.KeptSeconds} s)";
            if (decoded) text += "; decoded by the browser, which may have resampled it";
            type = "AudioBuffer<Double>";
            try { picture = NotebookHelpers.Listen(audio); }
            catch (PlainMessageException ex) { preview = ex.Message; }
        }
        else
        {
            var table = (Dataset)content;
            values["data"] = table;
            text = $"{table.Rows} {(table.Rows == 1 ? "row" : "rows")}, {table.Columns.Count} {(table.Columns.Count == 1 ? "column" : "columns")}";
            type = nameof(Dataset);
            var shown = table.Columns.Take(8).Select(c => c.Take(5).Select(v => v.ToDouble().ToString("G6", CultureInfo.InvariantCulture)).Prepend(c.Name).ToList()).ToList();
            var widths = shown.Select(c => c.Max(v => v.Length)).ToList();
            preview = string.Join("\n", Enumerable.Range(0, shown[0].Count).Select(r => string.Join("  ", shown.Select((c, i) => c[r].PadLeft(widths[i])))));
            if (table.Rows > 5 || table.Columns.Count > 8) preview += "\n...";
        }
        return new CellResult(null, text, preview, [], TimeSpan.Zero)
        {
            Picture = picture,
            Values = values,
            Symbols = [new NotebookSymbol(cell.Name, SymbolKind.Variable, type, text, null, 0)],
        };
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
            "colors" => new AssistDto(Colors: service.Colors(code, above)),
            "members" => new AssistDto(Members: service.Members(code, request.Position, above)),
            _ => new AssistDto(Info: service.Describe(code, request.Position, above)),
        };
    }

    /// <summary>
    /// Runs one cell. <paramref name="order"/> is the notebook order of all cell ids; the cells above <paramref name="id"/>
    /// are the ones whose results the cell sees. Cells that left the notebook are forgotten.
    /// </summary>
    public async Task<CellResult> RunCellAsync(string id, string code, IReadOnlyList<string> order, IReadOnlyDictionary<string, double>? controls = null,
        IReadOnlyDictionary<string, string>? texts = null)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(order);
        _order = order.ToList();
        foreach (var gone in _results.Keys.Where(k => !_order.Contains(k)).ToList())
        {
            _results.Remove(gone);
            _files.Remove(gone);
        }
        if (FileCell.Parse(code) is { } file) return _results[id] = RunFile(id, file);
        int index = _order.IndexOf(id);
        var above = (index < 0 ? _order : _order.Take(index)).Select(i => _results.GetValueOrDefault(i)).ToList();
        _runner.ControlStates = controls;
        _runner.ControlTexts = texts;
        NotebookHelpers.CellId = id;
        // from the results, not the opened files: a computed sound has none
        TimeSpan? limit = above.Any(r => r?.Values.Any(v => v.Value is AudioBuffer<double> or LiveCell) == true) ? RunBudget.SoundLimit : null;
        var result = await _runner.RunAsync(code, above, new RunBudget(CancellationToken.None, limit));
        _results[id] = result;
        return result;
    }

    /// <summary>
    /// The live result of a cell at other control values, under its own time budget; null when the engine holds no panel for
    /// the cell (not run since the engine started).
    /// </summary>
    public LiveOutput? Live(string id, IReadOnlyDictionary<string, double> values, TimeSpan? limit = null,
        IReadOnlyDictionary<string, string>? texts = null)
    {
        if (_results.GetValueOrDefault(id)?.Live is not { } live) return null;
        NotebookHelpers.Budget = new RunBudget(CancellationToken.None, limit);
        try { return live.Evaluate(values, texts); }
        finally { NotebookHelpers.Budget = null; }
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
