using AxiomSharp.Core.Expressions;

namespace AxiomPlayground.Engine;

public enum SymbolKind { BuiltIn, Variable, Function }

/// <summary>One name of the notebook session. <see cref="Cell"/> is the 1-based cell that defines it (0 for built-ins).</summary>
public sealed record NotebookSymbol(string Name, SymbolKind Kind, string Type, string Text, string? Latex, int Cell, Expression? Value = null);

/// <summary>
/// The names defined by the notebook cells: every top-level local variable and local function of a cell that ran
/// successfully, plus the predefined names. The values are a snapshot taken when the cell ran; cells below see them
/// (see <see cref="NotebookRunner.Run"/>), and the formula line can use the expression-valued symbols (<c>f</c> defined in a cell, then
/// <c>integrate f</c> in the formula line).
/// </summary>
public sealed class SymbolTable
{
    private static readonly IReadOnlyList<NotebookSymbol> BuiltIns =
    [
        .. new[] { "x", "y", "z", "t", "n" }.Select(v => new NotebookSymbol(v, SymbolKind.BuiltIn, "Variable", v, v, 0)),
        new NotebookSymbol("P", SymbolKind.BuiltIn, "Function", "Expression P(string text)", null, 0),
    ];

    private readonly List<NotebookSymbol> _symbols;

    private SymbolTable(List<NotebookSymbol> symbols) => _symbols = symbols;

    public SymbolTable() : this([]) { }

    /// <summary>Builds the table from the results of the notebook cells in order (null: not run). Later cells override earlier ones.</summary>
    public static SymbolTable From(IEnumerable<CellResult?> results)
    {
        var byName = new Dictionary<string, NotebookSymbol>(StringComparer.Ordinal);
        int cell = 0;
        foreach (var result in results)
        {
            cell++;
            if (result is null || !result.Succeeded) continue;
            foreach (var s in result.Symbols) byName[s.Name] = s with { Cell = cell };
        }
        return new SymbolTable([.. byName.Values]);
    }

    /// <summary>The defined symbols (without the built-ins), in order of definition.</summary>
    public IReadOnlyList<NotebookSymbol> Defined => _symbols;

    /// <summary>Built-ins first, then the defined symbols.</summary>
    public IReadOnlyList<NotebookSymbol> Snapshot() => [.. BuiltIns, .. _symbols];

    /// <summary>Expression-valued symbols that a formula can refer to by name.</summary>
    public IReadOnlyDictionary<string, Expression> Bindings()
    {
        var map = new Dictionary<string, Expression>(StringComparer.Ordinal);
        foreach (var s in _symbols)
        {
            if (s.Kind != SymbolKind.Variable || s.Value is null) continue;
            if (s.Value is VariableExpression v && v.Name == s.Name) continue; // x = x changes nothing
            map[s.Name] = s.Value;
        }
        return map;
    }

    /// <summary>Runs a formula-line query in which the notebook symbols stand for their values.</summary>
    public QueryResult Query(string input)
    {
        var bindings = Bindings();
        if (bindings.Count == 0) return new QueryEngine().Run(input);
        var parser = new SubstitutingParser(FormulaParsers.Default, bindings);
        var result = new QueryEngine(parser).Run(input);
        if (result.IsError || parser.Used.Count == 0) return result;
        var used = string.Join(@",\quad ", parser.Used.Select(n => $"{LatexName(n)} = {bindings[n].ToLatex()}"));
        return result with { Pods = [Pod.Math("Notebook symbols used", used), .. result.Pods] };
    }

    /// <summary>Cooperative <see cref="Query"/>, see <see cref="QueryEngine.RunAsync"/>.</summary>
    public Task<QueryResult> QueryAsync(string input, RunBudget budget) => new QueryEngine().RunAsync(input, budget, Query);

    private static string LatexName(string name) => name.Length == 1 ? name : $@"\mathrm{{{name}}}";
}

/// <summary>Replaces the variables that name notebook symbols by the symbol values after parsing.</summary>
public sealed class SubstitutingParser(IFormulaParser inner, IReadOnlyDictionary<string, Expression> bindings) : IFormulaParser
{
    private readonly SortedSet<string> _used = new(StringComparer.Ordinal);

    /// <summary>Names that were replaced so far.</summary>
    public IReadOnlyCollection<string> Used => _used;

    public Expression Parse(string text)
    {
        var e = inner.Parse(text);
        foreach (var name in e.GetVariables().Where(bindings.ContainsKey).ToList())
        {
            e = e.Substitute(name, bindings[name]);
            _used.Add(name);
        }
        return e;
    }
}
