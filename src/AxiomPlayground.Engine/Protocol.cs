using System.Text.Json;

namespace AxiomPlayground.Engine;

/// <summary>
/// Request from the page to the engine worker, as JSON. <see cref="Op"/> is <c>live</c> (with <see cref="Id"/> and <see cref="Values"/>, the positions of the
/// controls), <c>cell</c> (with <see cref="Id"/>,
/// <see cref="Code"/> and <see cref="Order"/>), <c>query</c> (with <see cref="Input"/>), one of the language requests
/// <c>complete</c>, <c>signature</c> and <c>info</c> (with <see cref="Id"/>, <see cref="Code"/>, <see cref="Position"/> and
/// <see cref="Order"/>) or <c>doc</c> (with a documentation id in <see cref="Input"/>).
/// </summary>
public sealed record WorkerRequest(string Op, string? Id = null, string? Code = null, IReadOnlyList<string>? Order = null, string? Input = null, int Position = 0,
    IReadOnlyDictionary<string, double>? Values = null, IReadOnlyDictionary<string, string>? Texts = null);

/// <summary>The answer of the language service; one of the properties is set, or none when there is nothing to show.</summary>
public sealed record AssistDto(Completion? Completion = null, SignatureHelp? Signatures = null, SymbolDetails? Info = null, DocEntry? Doc = null,
    IReadOnlyList<MemberGroup>? Members = null, IReadOnlyList<ColorSpan>? Colors = null);

/// <summary>A notebook symbol as the page shows it (the live value stays in the worker).</summary>
public sealed record SymbolDto(string Name, SymbolKind Kind, string Type, string Text, string? Latex, int Cell);

/// <summary>The outcome of a cell run as plain data.</summary>
public sealed record CellDto(string? Latex, string? Text, string Console, IReadOnlyList<string> Errors, double ElapsedMs,
    ExprNode? Tree, IReadOnlyList<SymbolDto> Symbols, IReadOnlyList<StepView>? Steps = null, Picture? Picture = null, string? Typst = null,
    Precision Precision = Precision.None, IReadOnlyList<NextStep>? Next = null);

/// <summary>The outcome of a formula-line query as plain data.</summary>
public sealed record QueryDto(string Input, string? Kind, string? InterpretationLatex, IReadOnlyList<Pod> Pods, string? Error);

/// <summary>The reply of the engine worker: <see cref="Cell"/> for <c>cell</c>, <see cref="Query"/> for <c>query</c>, <see cref="Error"/> for a request it could not handle.</summary>
public sealed record WorkerReply(string Op, string? Id, CellDto? Cell, QueryDto? Query, string? Error, AssistDto? Assist = null, LiveOutput? Live = null);

/// <summary>JSON protocol between the page and the engine worker. Both sides use <see cref="Json"/>.</summary>
public static class PlaygroundProtocol
{
    // expression trees nest one object and one array per level (see ExprTree.MaxDepth)
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { MaxDepth = 4 * ExprTree.MaxDepth };

    /// <summary>Handles one JSON request and returns the JSON reply; a failing request yields an error reply instead of throwing.</summary>
    public static async Task<string> HandleAsync(PlaygroundSession session, string requestJson)
    {
        WorkerReply reply;
        try
        {
            var request = JsonSerializer.Deserialize<WorkerRequest>(requestJson, Json) ?? throw new FormatException("The request is empty.");
            reply = request.Op switch
            {
                "cell" => await CellAsync(session, request),
                "live" => new WorkerReply("live", request.Id, null, null, null,
                    Live: session.Live(request.Id ?? "", request.Values ?? new Dictionary<string, double>(), texts: request.Texts)),
                "query" => Query(await session.RunQueryAsync(request.Input ?? "")),
                "complete" or "signature" or "info" or "doc" or "members" or "colors" => new WorkerReply(request.Op, request.Id, null, null, null, session.Assist(request)),
                _ => new WorkerReply(request.Op, request.Id, null, null, $"Unknown operation: {request.Op}"),
            };
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            reply = new WorkerReply("error", null, null, null, ex.Message);
        }
        return JsonSerializer.Serialize(reply, Json);
    }

    private static async Task<WorkerReply> CellAsync(PlaygroundSession session, WorkerRequest request)
    {
        if (string.IsNullOrEmpty(request.Id)) return new WorkerReply("cell", null, null, null, "A cell needs an id.");
        var result = await session.RunCellAsync(request.Id, request.Code ?? "", request.Order ?? [request.Id], request.Values, request.Texts);
        return new WorkerReply("cell", request.Id, ToDto(result), null, null);
    }

    private static WorkerReply Query(QueryResult result) =>
        new("query", null, null, new QueryDto(result.Input, result.Intent?.Kind.ToString(), result.InterpretationLatex, result.Pods, result.Error), null);

    /// <summary>Plain data of a cell result (the symbol values are dropped).</summary>
    public static CellDto ToDto(CellResult r) => new(r.Latex, r.Text, r.Console, r.Errors, r.Elapsed.TotalMilliseconds, r.Tree,
        r.Symbols.Select(s => new SymbolDto(s.Name, s.Kind, s.Type, s.Text, s.Latex, s.Cell)).ToList(), r.Steps, r.Picture, r.Typst, r.Precision, r.Next);

    /// <summary>The query result a page rebuilds from a <see cref="QueryDto"/> (the intent itself stays in the worker; its kind is kept as text).</summary>
    public static QueryResult FromDto(QueryDto d) => new(d.Input, null, d.InterpretationLatex, d.Pods, d.Error);

    /// <summary>The cell result a page rebuilds from a <see cref="CellDto"/>.</summary>
    public static CellResult FromDto(CellDto d) => new(d.Latex, d.Text, d.Console, d.Errors, TimeSpan.FromMilliseconds(d.ElapsedMs), d.Tree)
    {
        Steps = d.Steps ?? [],
        Picture = d.Picture,
        Typst = d.Typst,
        Precision = d.Precision,
        Next = d.Next ?? [],
        Symbols = d.Symbols.Select(s => new NotebookSymbol(s.Name, s.Kind, s.Type, s.Text, s.Latex, s.Cell)).ToList(),
    };
}
