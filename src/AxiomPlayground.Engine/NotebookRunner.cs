using System.Globalization;
using System.Reflection;
using System.Reflection.Metadata;
using System.Text;
using AxiomSharp.Core.Expressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace AxiomPlayground.Engine;

/// <summary>The outcome of running one notebook cell.</summary>
/// <param name="Latex">Typeset value when the result is an expression or other formattable math object.</param>
/// <param name="Text">Plain-text value (also set when <paramref name="Latex"/> is).</param>
/// <param name="Console">Text the cell wrote to <see cref="Console"/>.</param>
/// <param name="Errors">Compiler or runtime errors; empty on success.</param>
/// <param name="Tree">Node tree of the value when it is an expression (not a matrix or vector).</param>
public sealed record CellResult(string? Latex, string? Text, string Console, IReadOnlyList<string> Errors, TimeSpan Elapsed, ExprNode? Tree = null)
{
    public bool Succeeded => Errors.Count == 0;

    /// <summary>Worked steps when the value is a <see cref="Solution{T}"/> (the value shown is then its result).</summary>
    public IReadOnlyList<StepView> Steps { get; init; } = [];

    /// <summary>Plot and sources when the value is drawn as a picture; the page shows it instead of the typeset value.</summary>
    public Picture? Picture { get; init; }

    /// <summary>Whether the value shown is exact or rounded; none without a value.</summary>
    public Precision Precision { get; init; }

    /// <summary>Typst source of a typeset value, where the library can write one.</summary>
    public string? Typst { get; init; }

    /// <summary>What can be done with the value, each as the code of a new cell.</summary>
    public IReadOnlyList<NextStep> Next { get; init; } = [];

    /// <summary>The computation behind a panel with controls.</summary>
    internal LiveCell? Live { get; init; }

    /// <summary>Top-level variables and local functions the cell defines, with the values they had at the end of the cell.</summary>
    public IReadOnlyList<NotebookSymbol> Symbols { get; init; } = [];

    /// <summary>Values of <see cref="Symbols"/> that later cells can use (only variables with a public runtime type).</summary>
    internal IReadOnlyDictionary<string, object?> Values { get; init; } = new Dictionary<string, object?>();

    /// <summary>Source of the local functions the cell defines; later cells get them in front of their own code.</summary>
    internal IReadOnlyList<(string Name, string Source)> FunctionSources { get; init; } = [];
}

/// <summary>
/// Compiles and runs C# snippets with Roslyn. The snippet is the body of a method: statements, with the last
/// expression returned as the cell value (<c>f.Differentiate(x)</c> with or without a semicolon).
/// References come from the assemblies loaded in the running process, which works in the browser as well,
/// where no files exist to read.
/// </summary>
public sealed class NotebookRunner
{
    private const string Header =
        "using System; using System.Linq; using System.Collections.Generic; using System.Numerics; " +
        "using AxiomSharp.Core.Expressions; using AxiomSharp.Core.NumberSystems; using AxiomSharp.Core.Algebra; " +
        "using AxiomSharp.Core.Solving; using AxiomSharp.Calculus; using AxiomSharp.LinearAlgebra; using AxiomSharp.Statistics; " +
        "using AxiomSharp.Units.Core; using AxiomSharp.Units.Quantities; using AxiomSharp.Units.Solving; " +
        "using AxiomSharp.Logic; using AxiomSharp.Streaming; using AxiomSharp.SignalProcessing; using AxiomSharp.Audio; using AxiomSharp.Control; using AxiomSharp.GraphTheory; using AxiomSharp.Combinatorics; using AxiomSharp.Geometry; using AxiomSharp.NumberTheory; using AxiomSharp.Quantum; using AxiomSharp.Optimization; using AxiomSharp.AlgebraicStructures; " +
        "using AxiomSharp.Circuits; using AxiomSharp.Antennas; using AxiomSharp.Physics; using AxiomSharp.Optics; using AxiomSharp.Chemistry; using AxiomSharp.Colors; using AxiomSharp.Formulas.Calculus; using AxiomSharp.Algorithms; using AxiomSharp.FunctionalAnalysis; using AxiomSharp.NumberSystems.Conversion; using AxiomSharp.Topology; using AxiomSharp.Sets; using AxiomSharp.Finance; using AxiomSharp.Dynamics; using AxiomSharp.Astronomy; using AxiomSharp.Biology; using AxiomSharp.Languages; using AxiomSharp.Earth; using AxiomSharp.Visualization; " +
        "using Point = AxiomSharp.Geometry.Shapes.Point; using Circle = AxiomSharp.Geometry.Shapes.Circle; using Polygon = AxiomSharp.Geometry.Shapes.Polygon; using Rectangle = AxiomSharp.Geometry.Shapes.Rectangle; using Triangle = AxiomSharp.Geometry.Shapes.Triangle; " +
        "using Ink = AxiomPlayground.Engine.Ink; using SceneShape = AxiomPlayground.Engine.SceneShape; using ScenePoint = AxiomPlayground.Engine.ScenePoint; using MassShape = AxiomPlayground.Engine.MassShape; using RackStage = AxiomPlayground.Engine.RackStage; using Vector = AxiomSharp.LinearAlgebra.Vector; using Matrix = AxiomSharp.LinearAlgebra.Matrix; using static AxiomPlayground.Engine.NotebookHelpers; using static AxiomSharp.Core.Expressions.Fn; using static AxiomSharp.Circuits.CircuitNode; " +
        "public static class __Cell { ";

    private const string RunHeader = "public static object __Run() {";

    private static readonly string[] SeedAssemblies =
    [
        "System.Private.CoreLib", "System.Runtime", "System.Collections", "System.Linq", "System.Console",
        "System.Runtime.Numerics", "System.Collections.Immutable", "System.Text.RegularExpressions", "System.Memory",
        "System.Runtime.InteropServices", "netstandard", "System.Linq.Expressions", "System.ObjectModel",
        "AxiomSharp.Core", "AxiomSharp.Calculus", "AxiomSharp.AlgebraicStructures", "AxiomSharp.LinearAlgebra",
        "AxiomSharp.Units", "AxiomSharp.AdvancedFunctions", "AxiomSharp.Statistics", "AxiomPlayground.Engine",
        "AxiomSharp.Logic", "AxiomSharp.Streaming", "AxiomSharp.SignalProcessing", "AxiomSharp.Audio", "AxiomSharp.Control",
        "AxiomSharp.GraphTheory", "AxiomSharp.Combinatorics", "AxiomSharp.Geometry", "AxiomSharp.NumberTheory", "AxiomSharp.Quantum", "AxiomSharp.Optimization",
        "AxiomSharp.Circuits", "AxiomSharp.Antennas", "AxiomSharp.Physics", "AxiomSharp.Optics", "AxiomSharp.Chemistry", "AxiomSharp.Color", "AxiomSharp.Formulas", "AxiomSharp.Algorithms", "AxiomSharp.FunctionalAnalysis", "AxiomSharp.NumberSystems.Conversion", "AxiomSharp.Topology", "AxiomSharp.Visualization", "AxiomSharp.Sets", "AxiomSharp.Finance", "AxiomSharp.Dynamics", "AxiomSharp.Astronomy", "AxiomSharp.Biology", "AxiomSharp.Languages", "AxiomSharp.Earth",
    ];

    /// <summary>Positions of the controls for the next run, by name.</summary>
    public IReadOnlyDictionary<string, double>? ControlStates { get; set; }

    /// <summary>The states of the number fields of the next run.</summary>
    public IReadOnlyDictionary<string, string>? ControlTexts { get; set; }

    private static IReadOnlyList<MetadataReference>? _references;
    private static readonly object Gate = new();

    /// <summary>
    /// Runs a cell. <paramref name="above"/> are the results of the cells above it (null entries: not run or failed);
    /// their variables and local functions are visible to this cell, later cells override earlier ones, and a name the
    /// cell declares itself (in any scope, such as a loop variable) shadows the inherited one. Assignments to an inherited variable stay local to the cell.
    /// </summary>
    public CellResult Run(string code, IEnumerable<CellResult?>? above = null)
    {
        var prepared = Prepare(code, above, out var failure);
        return failure ?? Execute(prepared!);
    }

    /// <summary>
    /// Like <see cref="Run"/>, but cooperative: it yields to the host before compiling and before running (so a UI can
    /// repaint and handle a Stop click), stops when <paramref name="budget"/> is cancelled or exhausted, and lets the cell
    /// code poll the budget with <c>CheckBudget()</c>. A cell that is already running (a tight loop) cannot be interrupted
    /// on a single thread; a budget that ran out meanwhile is reported after the cell returned.
    /// </summary>
    public async Task<CellResult> RunAsync(string code, IEnumerable<CellResult?>? above, RunBudget budget)
    {
        await Task.Delay(1);
        if (budget.Stopped is { } early) return Stopped(early, budget);
        var prepared = Prepare(code, above, out var failure);
        if (failure is not null) return failure;
        await Task.Delay(1);
        if (budget.Stopped is { } beforeRun) return Stopped(beforeRun, budget);
        NotebookHelpers.Budget = budget;
        try
        {
            var result = Execute(prepared!);
            return budget.Stopped is { } late && result.Succeeded ? Stopped(late, budget) : result;
        }
        finally { NotebookHelpers.Budget = null; }
    }

    private static CellResult Stopped(string reason, RunBudget budget)
        => new(null, null, "", [reason], budget.Elapsed);

    private sealed record Prepared(byte[] Bytes, DateTime Started, IReadOnlyList<(NotebookSymbol Symbol, string Source)> Functions, Inherited Inherited, string? Source);

    private static Prepared? Prepare(string code, IEnumerable<CellResult?>? above, out CellResult? failure)
    {
        var started = DateTime.UtcNow;
        failure = null;
        code ??= "";
        if (string.IsNullOrWhiteSpace(code))
        {
            failure = new CellResult(null, null, "", ["The cell is empty."], TimeSpan.Zero);
            return null;
        }

        var source = NextSteps.Source(code);
        (code, var types) = SplitTypes(code);
        code = InsertBudgetChecks(code);
        var (names, functions) = Analyze(code);
        var inherited = Inherit(above);
        var (assemblyBytes, errors, used) = Compile(code, types, names, inherited);
        inherited = used;
        if (assemblyBytes is null)
        {
            failure = new CellResult(null, null, "", errors, DateTime.UtcNow - started);
            return null;
        }
        return new Prepared(assemblyBytes, started, functions, inherited, source);
    }

    /// <summary>
    /// The enums, records, structs and classes a cell declares after its statements, which cannot stand inside a method:
    /// they are blanked out of the statements (lines and columns stay) and returned to be placed next to them. A later
    /// cell does not see them.
    /// </summary>
    internal static (string Statements, string Types) SplitTypes(string code)
    {
        var declared = CSharpSyntaxTree.ParseText(code, new CSharpParseOptions(LanguageVersion.Latest))
            .GetCompilationUnitRoot().Members.OfType<BaseTypeDeclarationSyntax>().ToList();
        if (declared.Count == 0) return (code, "");
        var statements = code.ToCharArray();
        var types = new StringBuilder();
        foreach (var type in declared)
        {
            // public: the browser runtime refuses the library's access to a private nested type, which the desktop allows
            var text = type.ToString();
            if (!type.Modifiers.Any(m => SyntaxFacts.IsAccessibilityModifier(m.Kind())))
                text = text.Insert(type.AttributeLists.Count == 0 ? 0 : type.AttributeLists.Last().Span.End - type.SpanStart, " public ");
            types.Append(text).Append('\n');
            for (int i = type.SpanStart; i < type.Span.End; i++)
                if (statements[i] is not ('\n' or '\r')) statements[i] = ' ';
        }
        return (new string(statements), types.ToString());
    }

    private const string BudgetPrefix = "class C { object M() {\n";
    private const string BudgetSuffix = "\n} }";

    /// <summary>
    /// Puts a <c>CheckBudget()</c> call at the start of every loop body, so a runaway loop in a cell stops at the time
    /// budget (or the Stop button) instead of blocking the browser tab for good. Lines and columns after the inserted
    /// call shift only within the same line; the source is otherwise unchanged.
    /// </summary>
    internal static string InsertBudgetChecks(string code)
    {
        var tree = CSharpSyntaxTree.ParseText(BudgetPrefix + code + BudgetSuffix, new CSharpParseOptions(LanguageVersion.Latest));
        var root = tree.GetRoot();
        var rewritten = new LoopGuard().Visit(root).ToFullString();
        if (!rewritten.StartsWith(BudgetPrefix, StringComparison.Ordinal) || !rewritten.EndsWith(BudgetSuffix, StringComparison.Ordinal))
            return code;
        return rewritten[BudgetPrefix.Length..^BudgetSuffix.Length];
    }

    private sealed class LoopGuard : CSharpSyntaxRewriter
    {
        private static StatementSyntax Guard(StatementSyntax body)
        {
            var check = SyntaxFactory.ParseStatement("CheckBudget();");
            return body is BlockSyntax block
                ? block.WithStatements(block.Statements.Insert(0, check))
                : SyntaxFactory.Block(check, body);
        }

        public override SyntaxNode? VisitWhileStatement(WhileStatementSyntax node)
        {
            var w = (WhileStatementSyntax)base.VisitWhileStatement(node)!;
            return w.WithStatement(Guard(w.Statement));
        }

        public override SyntaxNode? VisitDoStatement(DoStatementSyntax node)
        {
            var d = (DoStatementSyntax)base.VisitDoStatement(node)!;
            return d.WithStatement(Guard(d.Statement));
        }

        public override SyntaxNode? VisitForStatement(ForStatementSyntax node)
        {
            var f = (ForStatementSyntax)base.VisitForStatement(node)!;
            return f.WithStatement(Guard(f.Statement));
        }

        public override SyntaxNode? VisitForEachStatement(ForEachStatementSyntax node)
        {
            var f = (ForEachStatementSyntax)base.VisitForEachStatement(node)!;
            return f.WithStatement(Guard(f.Statement));
        }

        public override SyntaxNode? VisitForEachVariableStatement(ForEachVariableStatementSyntax node)
        {
            var f = (ForEachVariableStatementSyntax)base.VisitForEachVariableStatement(node)!;
            return f.WithStatement(Guard(f.Statement));
        }
    }

    private CellResult Execute(Prepared p)
    {
        var (assemblyBytes, started, functions, inherited) = (p.Bytes, p.Started, p.Functions, p.Inherited);
        var writer = new StringWriter();
        var previous = Console.Out;
        object? value = null;
        try
        {
            Console.SetOut(writer);
            NotebookHelpers.Captured.Clear();
            NotebookHelpers.Scope = inherited.Values;
            NotebookHelpers.ControlStates = ControlStates;
            NotebookHelpers.ControlTexts = ControlTexts;
            (NotebookHelpers.LastRack, NotebookHelpers.RackCount) = (null, 0);
            var assembly = Assembly.Load(assemblyBytes);
            value = assembly.GetType("__Cell")!.GetMethod("__Run")!.Invoke(null, null);
        }
        catch (TargetInvocationException ex) when (ex.InnerException is OperationCanceledException)
        {
            return new CellResult(null, null, writer.ToString(), [NotebookHelpers.Budget?.Stopped ?? "The cell was cancelled."], DateTime.UtcNow - started);
        }
        catch (TargetInvocationException ex)
        {
            return new CellResult(null, null, writer.ToString(), [Message(ex.InnerException ?? ex)], DateTime.UtcNow - started);
        }
        catch (Exception ex)
        {
            return new CellResult(null, null, writer.ToString(), [$"{ex.GetType().Name}: {ex.Message}"], DateTime.UtcNow - started);
        }
        finally
        {
            Console.SetOut(previous);
            (NotebookHelpers.ControlStates, NotebookHelpers.ControlTexts) = (null, null);
        }
        IReadOnlyList<StepView> steps = [];
        if (value?.GetType() is { IsGenericType: true } solution && solution.GetGenericTypeDefinition() == typeof(Solution<>))
        {
            steps = [.. ((Derivation)solution.GetProperty("Steps")!.GetValue(value)!).Select(s => new StepView(s.Depth, s.Description, s.Formula))];
            value = solution.GetProperty("Value")!.GetValue(value);
        }
        var (latex, text) = Describe(value);
        Picture? picture;
        // a cell that ends in `var eq = Rack(...);` still shows the player of that rack
        var live = value as LiveCell ?? (value is null ? NotebookHelpers.LastRack : null);
        if (live is not null) (latex, text) = (null, null);
        try { picture = live is not null ? live.Show() : Draw(value); }
        catch (Exception ex) { return new CellResult(null, null, writer.ToString(), [Message(ex)], DateTime.UtcNow - started); }
        ExprNode? tree = value is Expression expr and not (AxiomSharp.LinearAlgebra.Matrix or AxiomSharp.LinearAlgebra.Vector) ? ExprTree.Build(expr) : null;
        return new CellResult(latex, text, writer.ToString(), [], DateTime.UtcNow - started, tree)
        {
            Steps = steps,
            Picture = picture,
            Precision = picture is null ? Exactness.Of(value) : Precision.None,
            Live = live,
            Next = picture is null ? NextSteps.For(value, p.Source, name => name is "x" or "y" or "z" or "t" or "n"
                || p.Inherited.Values.ContainsKey(name) || NotebookHelpers.Captured.Any(c => c.Name == name)) : [],
            Typst = picture is null ? TypstSource.Of(value, latex) : null,
            Symbols = [.. NotebookHelpers.Captured.Select(c => Symbol(c.Name, c.Value)), .. functions.Select(f => f.Symbol)],
            Values = NotebookHelpers.Captured.Where(c => c.Value is not null && SpellableTypeName(c.Value.GetType()) is not null)
                .GroupBy(c => c.Name).ToDictionary(g => g.Key, g => g.Last().Value),
            FunctionSources = [.. functions.Select(f => (f.Symbol.Name, f.Source))],
        };
    }

    internal static string Message(Exception ex) => ex switch
    {
        PlainMessageException => ex.Message,
        // a gain is often passed where the quality factor of an equaliser band belongs: say which number is which
        ArgumentOutOfRangeException { ParamName: "q" } => ex.Message.Split(" (Parameter")[0].TrimEnd('.') + ": this is the quality q of an equaliser band. "
            + "It sets the width and is not a gain: to boost or cut by some decibels use EqualizerBand.Peaking(frequency, gainDb, q).",
        _ => $"{ex.GetType().Name}: {ex.Message}",
    };

    // listed by type: a lookup of ToSvg/ToTypst by reflection would not survive trimming
    internal static Picture? Draw(object? value) => value switch
    {
        AxiomSharp.Logic.KarnaughMap map => new(map.ToSvg(), map.ToTypst(), map.ToLatex()),
        Picture picture => picture,
        AxiomSharp.Circuits.LineResponse line => new(line.ToSvg()),
        AxiomSharp.Circuits.GateSimulation run => new(run.ToSvg()),
        AxiomSharp.Circuits.SmithChart chart => NotebookHelpers.Themed(chart.ToSvg()),
        AxiomSharp.Visualization.SvgPlot plot => NotebookHelpers.Themed(plot.ToSvg()),
        AxiomSharp.Audio.AudioBuffer<double> audio => NotebookHelpers.Listen(audio),
        AxiomSharp.Audio.AudioBuffer<float> audio => NotebookHelpers.Listen(audio.ConvertTo<double>()),
        AxiomSharp.GraphTheory.Graph<string> graph => NotebookHelpers.GraphPlot(graph),
        AxiomSharp.GraphTheory.Graph<int> graph => NotebookHelpers.GraphPlot(graph),
        _ => null,
    };

    /// <summary>Latex (for math objects) and plain text of a cell value.</summary>
    public static (string? Latex, string? Text) Describe(object? value)
    {
        switch (value)
        {
            case null: return (null, null);
            case Picture: return (null, "plot");
            case AxiomSharp.Circuits.LineResponse: return (null, "plot");
            case AxiomSharp.Circuits.GateSimulation: return (null, "plot");
            case AxiomSharp.Circuits.SmithChart: return (null, "plot");
            case AxiomSharp.Visualization.SvgPlot: return (null, "plot");
            case AxiomSharp.Audio.AudioBuffer<double> a: return (null, $"{a.Channels} channel(s), {a.Frames} frames at {a.SampleRate} Hz");
            // matrices and vectors are expressions without their own LaTeX form
            case AxiomSharp.LinearAlgebra.Matrix m: return (QueryEngine.MatrixLatex(m), m.ToString());
            case AxiomSharp.LinearAlgebra.Vector v:
                return (@"\begin{pmatrix} " + string.Join(@" \\ ", v.Select(c => c.Simplify().ToLatex())) + @" \end{pmatrix}", v.ToString());
            case Expression e: return (ExpressionDisplay.Show(e), e.ToString());
            case AxiomSharp.Core.Solving.EquationSolver.SolutionResult r:
                return (r.Solutions.IsEmpty ? null : string.Join(@",\quad ", r.Solutions.Select(s => s.ToLatex())),
                        r.Solutions.IsEmpty ? "no solution found" : string.Join(", ", r.Solutions));
            case IMathFormattable m: return (m.ToLatex(), value.ToString());
            case AxiomSharp.Quantum.SignedRoot root: return (ExpressionDisplay.Show(root.ToExpression()), root.ToString());
            case AxiomSharp.Statistics.StatisticalTests.TestResult test: return Describe(test);
            case AxiomSharp.Control.ExactLqrResult lqr: return Describe(lqr);
            case string s: return (null, s);
            case System.Collections.IEnumerable list:
                return (null, "[" + string.Join(", ", list.Cast<object?>().Select(o => Describe(o).Text ?? "null")) + "]");
            default: return (null, value.ToString());
        }
    }

    // four decimals: the statistic and the p-value are long decimal approximations
    private static (string Latex, string Text) Describe(AxiomSharp.Statistics.StatisticalTests.TestResult test)
    {
        var t = test.TestStatistic.ToDouble().ToString("F4", CultureInfo.InvariantCulture);
        var p = test.PValue.ToDouble().ToString("F4", CultureInfo.InvariantCulture);
        var verdict = test.RejectNull ? "reject" : "do not reject";
        return ($@"t \approx {t}, \quad p \approx {p}, \quad \text{{{verdict} }} H_0", $"t = {t}, p = {p}, {verdict} H0");
    }

    private static (string Latex, string Text) Describe(AxiomSharp.Control.ExactLqrResult lqr)
    {
        var gain = lqr.K.Select(k => k.Simplify()).ToList();
        var latex = @"K = \begin{pmatrix} " + string.Join(" & ", gain.Select(k => k.ToLatex())) + @" \end{pmatrix}";
        var text = "K = [" + string.Join(", ", gain) + "]";
        if (lqr.RiccatiMatrix is { } riccati)
        {
            latex = "P = " + QueryEngine.MatrixLatex(riccati) + @", \quad " + latex;
            text = $"P = {riccati}, " + text;
        }
        else if (lqr.P is { } scalar)
        {
            latex = "P = " + scalar.Simplify().ToLatex() + @", \quad " + latex;
            text = $"P = {scalar.Simplify()}, " + text;
        }
        return (latex, text);
    }

    private static string CaptureStatement(IReadOnlyList<string> names)
        => string.Concat(names.Select(n => $"__Capture(\"{n}\", (object)({n}));"));

    /// <summary>Names of the top-level variables (with initializer) and the local functions of a cell.</summary>
    private static (IReadOnlyList<string> Variables, IReadOnlyList<(NotebookSymbol Symbol, string Source)> Functions) Analyze(string code)
    {
        var tree = CSharpSyntaxTree.ParseText("class C { object M() {\n" + code + "\n} }", new CSharpParseOptions(LanguageVersion.Latest));
        var body = tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>().FirstOrDefault()?.Body;
        var variables = new List<string>();
        var functions = new List<(NotebookSymbol, string)>();
        if (body is null) return (variables, functions);
        foreach (var statement in body.Statements)
        {
            if (statement is LocalDeclarationStatementSyntax { UsingKeyword.RawKind: 0 } local)
            {
                foreach (var d in local.Declaration.Variables)
                    if (!variables.Contains(d.Identifier.ValueText)) variables.Add(d.Identifier.ValueText);
            }
            else if (statement is ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax assignment })
            {
                foreach (var d in assignment.Left.DescendantNodesAndSelf().OfType<SingleVariableDesignationSyntax>())
                    if (!variables.Contains(d.Identifier.ValueText)) variables.Add(d.Identifier.ValueText);
            }
            else if (statement is LocalFunctionStatementSyntax fn)
            {
                var signature = $"{fn.ReturnType} {fn.Identifier.ValueText}{fn.ParameterList}";
                functions.Add((new NotebookSymbol(fn.Identifier.ValueText, SymbolKind.Function, "Function", signature, null, 0), AsMember(fn)));
            }
        }
        return (variables, functions);
    }

    /// <summary>Source of a local function as a static member of the cell class.</summary>
    private static string AsMember(LocalFunctionStatementSyntax fn)
        => (fn.Modifiers.Any(SyntaxKind.StaticKeyword) ? "" : "static ") + fn.WithoutLeadingTrivia().ToFullString();

    /// <summary>What a run puts before and after the cell's code, for the language service.</summary>
    internal static (string Prefix, string Suffix) Frame(IEnumerable<CellResult?>? above, string types = "")
        => (Header + Usable(Inherit(above)).Prelude + RunHeader + "\n", "\n;\nreturn null;\n}\n" + types + "}");

    /// <summary>The members of the cell class for the cells above: <see cref="Functions"/> first, then <see cref="Fields"/>.</summary>
    private sealed record Inherited(IReadOnlyList<(string Name, string Source)> Functions, string Fields,
        IReadOnlyDictionary<string, object?> Values, IReadOnlyList<(string Name, string Why)> Dropped)
    {
        public string Prelude => string.Concat(Functions.Select(f => f.Source + "\n")) + Fields;

        /// <summary>
        /// Without the functions that have errors on the given lines of the prelude: a function of an earlier cell may use
        /// something later cells cannot see (a value of an unnamed type, say), and must not break them.
        /// </summary>
        public Inherited Without(IReadOnlyList<(int Line, string Message)> errors)
        {
            var kept = new List<(string Name, string Source)>();
            var dropped = Dropped.ToList();
            int line = 0;
            foreach (var f in Functions)
            {
                int next = line + f.Source.Count(c => c == '\n') + 1;
                var error = errors.FirstOrDefault(e => e.Line >= line && e.Line < next);
                if (error.Message is null) kept.Add(f);
                else dropped.Add((f.Name, error.Message));
                line = next;
            }
            return this with { Functions = kept, Dropped = dropped };
        }
    }

    /// <summary>Drops the functions that do not compile on their own.</summary>
    private static Inherited Usable(Inherited inherited)
    {
        while (inherited.Functions.Count > 0)
        {
            var (bytes, _, prelude) = TryCompile("", "", "", inherited.Prelude);
            if (bytes is not null || prelude.Count == 0) break;
            var smaller = inherited.Without(prelude);
            if (smaller.Functions.Count == inherited.Functions.Count) break;
            inherited = smaller;
        }
        return inherited;
    }

    /// <summary>
    /// Builds the members of the cell class for the cells above: functions, and fields read from
    /// <see cref="NotebookHelpers.Scope"/>. As members (not locals) they can be shadowed by any declaration of the cell.
    /// </summary>
    private static Inherited Inherit(IEnumerable<CellResult?>? above)
    {
        var values = new Dictionary<string, object?>(StringComparer.Ordinal);
        var functions = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var r in above ?? [])
        {
            if (r is null || !r.Succeeded) continue;
            foreach (var (name, value) in r.Values) { values[name] = value; functions.Remove(name); }
            foreach (var (name, source) in r.FunctionSources) { functions[name] = source; values.Remove(name); }
        }
        var sb = new StringBuilder();
        var kept = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var (name, value) in values)
        {
            if (value is null || SpellableTypeName(value.GetType()) is not { } type) continue;
            kept[name] = value;
            // @ keeps a name such as "event" (declared as @event) valid
            sb.Append("static ").Append(type).Append(" @").Append(name).Append(" = (").Append(type).Append(")__Get(\"").Append(name).Append("\");");
        }
        return new Inherited([.. functions.Select(f => (f.Key, f.Value))], sb.ToString(), kept, []);
    }

    /// <summary>
    /// The type later cells declare a value with: its own type, or, for an internal type such as the iterator behind
    /// <c>Where</c>, the nearest public base class or collection interface.
    /// </summary>
    private static string? SpellableTypeName(Type t)
    {
        if (CSharpTypeName(t) is { } own) return own;
        for (var b = t.BaseType; b is not null && b != typeof(object) && b != typeof(ValueType); b = b.BaseType)
            if (CSharpTypeName(b) is { } name) return name;
        // listed by definition, so that the order does not depend on reflection
        Type[] wanted = [typeof(IReadOnlyList<>), typeof(IReadOnlyDictionary<,>), typeof(IReadOnlyCollection<>), typeof(IEnumerable<>)];
        var interfaces = t.GetInterfaces();
        foreach (var definition in wanted)
            foreach (var i in interfaces)
                if (i.IsGenericType && i.GetGenericTypeDefinition() == definition && CSharpTypeName(i) is { } name) return name;
        return null;
    }

    /// <summary>C# name of a type cell code can spell, or null for non-public and compiler-generated types.</summary>
    private static string? CSharpTypeName(Type t)
    {
        // a type a cell declares lives in the assembly of that cell only
        if (!t.IsVisible || t.IsPointer || t.IsByRef || t.Assembly.GetName().Name!.StartsWith("Cell", StringComparison.Ordinal)) return null;
        if (t.IsArray) return CSharpTypeName(t.GetElementType()!) is { } e ? e + "[" + new string(',', t.GetArrayRank() - 1) + "]" : null;
        var args = t.IsGenericType ? t.GetGenericArguments() : [];
        var names = new List<string>();
        foreach (var a in args)
        {
            if (CSharpTypeName(a) is not { } n) return null;
            names.Add(n);
        }
        // a type nested in a generic type (Graph<T>.Edge<T>) carries the arguments of its outer types first
        var chain = new Stack<Type>();
        for (var c = t; c is not null; c = c.DeclaringType) chain.Push(c);
        var sb = new StringBuilder("global::").Append(t.Namespace);
        int used = 0;
        foreach (var part in chain)
        {
            int tick = part.Name.IndexOf('`');
            sb.Append('.').Append(tick < 0 ? part.Name : part.Name[..tick]);
            if (tick < 0) continue;
            int own = int.Parse(part.Name[(tick + 1)..], CultureInfo.InvariantCulture);
            sb.Append('<').Append(string.Join(", ", names.GetRange(used, own))).Append('>');
            used += own;
        }
        return sb.ToString();
    }

    private static NotebookSymbol Symbol(string name, object? value)
    {
        string? latex = null, text;
        try
        {
            (latex, text) = Describe(value);
        }
        catch (Exception) { text = value?.ToString(); }
        text ??= value is null ? "null" : "";
        if (text.Length > 120) text = text[..117] + "...";
        // a plain-text value needs no LaTeX copy; very long formulas are not worth typesetting in a table
        if (latex is { Length: > 300 }) latex = null;
        return new NotebookSymbol(name, SymbolKind.Variable, TypeName(value), text, latex, 0, value as Expression);
    }

    private static string TypeName(object? value)
    {
        if (value is null) return "null";
        if (value is Expression) return "Expression";
        var t = value.GetType();
        var name = t.Name;
        int tick = name.IndexOf('`');
        if (tick < 0) return name;
        return name[..tick] + "<" + string.Join(", ", t.GetGenericArguments().Select(a => a.Name)) + ">";
    }

    private static (byte[]? Bytes, IReadOnlyList<string> Errors, Inherited Used) Compile(string code, string types, IReadOnlyList<string> names, Inherited inherited)
    {
        while (true)
        {
            // with the capture of the variables first; a cell the capture code does not fit (ref structs, unassigned variables, ...)
            // runs without it
            var result = TryCompile(code, types, names.Count > 0 ? CaptureStatement(names) : "", inherited.Prelude);
            if (result.Bytes is null && names.Count > 0) result = TryCompile(code, types, "", inherited.Prelude);
            if (result.Bytes is null && result.Prelude.Count > 0)
            {
                var smaller = inherited.Without(result.Prelude);
                if (smaller.Functions.Count < inherited.Functions.Count) { inherited = smaller; continue; }
            }
            IReadOnlyList<string> errors = result.Errors;
            if (result.Bytes is null)
                errors = [.. errors, .. inherited.Dropped.Where(d => errors.Any(e => e.Contains($"'{d.Name}'", StringComparison.Ordinal)))
                    .Select(d => $"The function '{d.Name}' of a cell above cannot be used here: {d.Why}")];
            return (result.Bytes, errors, inherited);
        }
    }

    private static (byte[]? Bytes, IReadOnlyList<string> Errors, IReadOnlyList<(int Line, string Message)> Prelude) TryCompile(string code, string types, string capture, string prelude)
    {
        var candidates = new List<string>();
        var rewritten = ReturnLastExpression(code, capture);
        if (rewritten is not null) candidates.Add(rewritten);
        // the lone semicolon completes a trailing expression, so that the errors are about the cell and not about "; expected"
        candidates.Add(code + "\n;\n" + capture + "return null;");

        IReadOnlyList<string> lastErrors = [];
        IReadOnlyList<(int, string)> inPrelude = [];
        int preludeLines = prelude.Count(c => c == '\n');
        foreach (var body in candidates)
        {
            var tree = CSharpSyntaxTree.ParseText(Header + prelude + RunHeader + "\n" + body + "\n}\n" + types + "}", new CSharpParseOptions(LanguageVersion.Latest));
            var compilation = CSharpCompilation.Create(
                "Cell" + Guid.NewGuid().ToString("N"),
                [tree],
                References(),
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, optimizationLevel: OptimizationLevel.Release,
                    nullableContextOptions: NullableContextOptions.Disable, allowUnsafe: false,
                    concurrentBuild: false));
            using var stream = new MemoryStream();
            // `var x = Var.New();` takes the name x; errors are always those of the cell as written
            var named = NameCapture.Apply(compilation, tree);
            if (named != tree)
            {
                if (compilation.ReplaceSyntaxTree(tree, named).Emit(stream).Success) return (stream.ToArray(), [], []);
                stream.SetLength(0);
            }
            var emit = compilation.Emit(stream);
            if (emit.Success) return (stream.ToArray(), [], []);
            var failures = emit.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
            inPrelude = [.. failures.Select(d => (Line: d.Location.GetLineSpan().StartLinePosition.Line, Message: d.GetMessage()))
                .Where(e => e.Line < preludeLines)];
            static int Line(Diagnostic d) => d.Location.GetLineSpan().StartLinePosition.Line;
            // "only ... can be used as a statement" (CS0201) next to the error that kept the line from being a value says nothing new
            lastErrors = failures
                .Where(d => d.Id != "CS0201" || !failures.Any(other => other.Id != "CS0201" && Line(other) == Line(d)))
                .Select(d => $"line {d.Location.GetLineSpan().StartLinePosition.Line - preludeLines}: {d.GetMessage()} ({d.Id}){SoundHint(d)}{ControlHint(d)}")
                .Distinct().ToList();
        }
        return (null, lastErrors, inPrelude);
    }

    /// <summary>A control used where its value is meant.</summary>
    private static string ControlHint(Diagnostic error)
        => error.Id is "CS0019" or "CS0023" or "CS0029" or "CS1503" && error.GetMessage().Contains(nameof(PanelControl), StringComparison.Ordinal)
            ? ". A control has a value only inside the cell function: write v[time] * 2, not time * 2."
            : "";

    /// <summary>An unknown name that is a supplied recording: where to load it.</summary>
    private static string SoundHint(Diagnostic error)
    {
        if (error.Id != "CS0103" || error.Location.SourceTree is not { } tree) return "";
        string name = tree.GetText().ToString(error.Location.SourceSpan);
        return SampleSound.Find(name) is null ? "" : $". '{name}' is a supplied sound: load it with Add, Sound or data, and move its cell above this one.";
    }

    /// <summary>Turns a trailing expression statement into <c>return expr;</c>; null if the cell does not end in one.</summary>
    private static string? ReturnLastExpression(string code, string capture)
    {
        var tree = CSharpSyntaxTree.ParseText("class C { object M() {\n" + code + "\n} }", new CSharpParseOptions(LanguageVersion.Latest));
        var body = tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>().FirstOrDefault()?.Body;
        if (body is null || body.Statements.Count == 0) return null;
        if (body.Statements[^1] is not ExpressionStatementSyntax last) return null;
        var sb = new StringBuilder();
        foreach (var s in body.Statements.Take(body.Statements.Count - 1)) sb.Append(s.ToFullString());
        // the value is computed before the capture so that the capture sees the state after the last expression
        sb.Append("var __value = (object)(").Append(last.Expression.ToFullString().Trim()).Append(");").Append(capture).Append("return __value;");
        return sb.ToString();
    }

    internal static IReadOnlyList<MetadataReference> References()
    {
        lock (Gate)
        {
            return _references ??= BuildReferences();
        }
    }

    private static unsafe List<MetadataReference> BuildReferences()
    {
        var seen = new Dictionary<string, Assembly>(StringComparer.OrdinalIgnoreCase);
        var queue = new Queue<Assembly>();
        void Add(Assembly? a)
        {
            var name = a?.GetName().Name;
            if (a is null || name is null || a.IsDynamic || name.StartsWith("Microsoft.CodeAnalysis", StringComparison.Ordinal)) return;
            if (seen.TryAdd(name, a)) queue.Enqueue(a);
        }
        foreach (var n in SeedAssemblies)
        {
            try { Add(Assembly.Load(new AssemblyName(n))); } catch (Exception) { /* not part of this host */ }
        }
        while (queue.Count > 0)
        {
            var a = queue.Dequeue();
            foreach (var r in a.GetReferencedAssemblies())
            {
                if (seen.ContainsKey(r.Name ?? "")) continue;
                try { Add(Assembly.Load(r)); } catch (Exception) { /* optional reference */ }
            }
        }
        var list = new List<MetadataReference>();
        foreach (var a in seen.Values)
        {
            if (a.TryGetRawMetadata(out byte* blob, out int length))
                list.Add(AssemblyMetadata.Create(ModuleMetadata.CreateFromMetadata((IntPtr)blob, length)).GetReference(display: a.GetName().Name));
        }
        return list;
    }
}
