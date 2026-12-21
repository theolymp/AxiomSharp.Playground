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

    /// <summary>Top-level variables and local functions the cell defines, with the values they had at the end of the cell.</summary>
    public IReadOnlyList<NotebookSymbol> Symbols { get; init; } = [];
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
        "using Vector = AxiomSharp.LinearAlgebra.Vector; using Matrix = AxiomSharp.LinearAlgebra.Matrix; using static AxiomPlayground.Engine.NotebookHelpers; " +
        "public static class __Cell { public static object __Run() {";

    private static readonly string[] SeedAssemblies =
    [
        "System.Private.CoreLib", "System.Runtime", "System.Collections", "System.Linq", "System.Console",
        "System.Runtime.Numerics", "System.Collections.Immutable", "System.Text.RegularExpressions", "System.Memory",
        "System.Runtime.InteropServices", "netstandard", "System.Linq.Expressions", "System.ObjectModel",
        "AxiomSharp.Core", "AxiomSharp.Calculus", "AxiomSharp.AlgebraicStructures", "AxiomSharp.LinearAlgebra",
        "AxiomSharp.Units", "AxiomSharp.AdvancedFunctions", "AxiomSharp.Statistics", "AxiomPlayground.Engine",
    ];

    private static IReadOnlyList<MetadataReference>? _references;
    private static readonly object Gate = new();

    public CellResult Run(string code)
    {
        var started = DateTime.UtcNow;
        code ??= "";
        if (string.IsNullOrWhiteSpace(code))
            return new CellResult(null, null, "", ["The cell is empty."], TimeSpan.Zero);

        var (names, functions) = Analyze(code);
        var (assemblyBytes, errors) = Compile(code, names);
        if (assemblyBytes is null) return new CellResult(null, null, "", errors, DateTime.UtcNow - started);

        var writer = new StringWriter();
        var previous = Console.Out;
        object? value = null;
        try
        {
            Console.SetOut(writer);
            NotebookHelpers.Captured.Clear();
            var assembly = Assembly.Load(assemblyBytes);
            value = assembly.GetType("__Cell")!.GetMethod("__Run")!.Invoke(null, null);
        }
        catch (TargetInvocationException ex)
        {
            return new CellResult(null, null, writer.ToString(), [$"{ex.InnerException?.GetType().Name}: {ex.InnerException?.Message}"], DateTime.UtcNow - started);
        }
        catch (Exception ex)
        {
            return new CellResult(null, null, writer.ToString(), [$"{ex.GetType().Name}: {ex.Message}"], DateTime.UtcNow - started);
        }
        finally
        {
            Console.SetOut(previous);
        }
        var (latex, text) = Describe(value);
        ExprNode? tree = value is Expression expr and not (AxiomSharp.LinearAlgebra.Matrix or AxiomSharp.LinearAlgebra.Vector) ? ExprTree.Build(expr) : null;
        return new CellResult(latex, text, writer.ToString(), [], DateTime.UtcNow - started, tree)
        {
            Symbols = [.. NotebookHelpers.Captured.Select(c => Symbol(c.Name, c.Value)), .. functions],
        };
    }

    /// <summary>Latex (for math objects) and plain text of a cell value.</summary>
    public static (string? Latex, string? Text) Describe(object? value)
    {
        switch (value)
        {
            case null: return (null, null);
            // matrices and vectors are expressions without their own LaTeX form
            case AxiomSharp.LinearAlgebra.Matrix m: return (QueryEngine.MatrixLatex(m), m.ToString());
            case AxiomSharp.LinearAlgebra.Vector v:
                return (@"\begin{pmatrix} " + string.Join(@" \\ ", v.Select(c => c.Simplify().ToLatex())) + @" \end{pmatrix}", v.ToString());
            case Expression e: return (e.ToLatex(), e.ToString());
            case AxiomSharp.Core.Solving.EquationSolver.SolutionResult r:
                return (r.Solutions.IsEmpty ? null : string.Join(@",\quad ", r.Solutions.Select(s => s.ToLatex())),
                        r.Solutions.IsEmpty ? "no solution found" : string.Join(", ", r.Solutions));
            case IMathFormattable m: return (m.ToLatex(), value.ToString());
            case string s: return (null, s);
            case System.Collections.IEnumerable list:
                return (null, "[" + string.Join(", ", list.Cast<object?>().Select(o => Describe(o).Text ?? "null")) + "]");
            default: return (null, value.ToString());
        }
    }

    private static string CaptureStatement(IReadOnlyList<string> names)
        => string.Concat(names.Select(n => $"__Capture(\"{n}\", (object)({n}));"));

    /// <summary>Names of the top-level variables (with initializer) and the local functions of a cell.</summary>
    private static (IReadOnlyList<string> Variables, IReadOnlyList<NotebookSymbol> Functions) Analyze(string code)
    {
        var tree = CSharpSyntaxTree.ParseText("class C { object M() {\n" + code + "\n} }", new CSharpParseOptions(LanguageVersion.Latest));
        var body = tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>().FirstOrDefault()?.Body;
        var variables = new List<string>();
        var functions = new List<NotebookSymbol>();
        if (body is null) return (variables, functions);
        foreach (var statement in body.Statements)
        {
            if (statement is LocalDeclarationStatementSyntax { UsingKeyword.RawKind: 0 } local)
            {
                foreach (var d in local.Declaration.Variables)
                    if (d.Initializer is not null && !variables.Contains(d.Identifier.ValueText)) variables.Add(d.Identifier.ValueText);
            }
            else if (statement is LocalFunctionStatementSyntax fn)
            {
                var signature = $"{fn.ReturnType} {fn.Identifier.ValueText}{fn.ParameterList}";
                functions.Add(new NotebookSymbol(fn.Identifier.ValueText, SymbolKind.Function, "Function", signature, null, 0));
            }
        }
        return (variables, functions);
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
        var t = value.GetType();
        var name = t.Name;
        int tick = name.IndexOf('`');
        if (tick < 0) return name;
        return name[..tick] + "<" + string.Join(", ", t.GetGenericArguments().Select(a => a.Name)) + ">";
    }

    private static (byte[]? Bytes, IReadOnlyList<string> Errors) Compile(string code, IReadOnlyList<string> names)
    {
        // with the capture of the variables first; a cell the capture code does not fit (ref structs, ...) runs without it
        var withCapture = names.Count > 0 ? TryCompile(code, CaptureStatement(names)) : (null, []);
        if (withCapture.Bytes is not null) return withCapture;
        return TryCompile(code, "");
    }

    private static (byte[]? Bytes, IReadOnlyList<string> Errors) TryCompile(string code, string capture)
    {
        var candidates = new List<string>();
        var rewritten = ReturnLastExpression(code, capture);
        if (rewritten is not null) candidates.Add(rewritten);
        candidates.Add(code + "\n" + capture + "return null;");

        IReadOnlyList<string> lastErrors = [];
        foreach (var body in candidates)
        {
            var tree = CSharpSyntaxTree.ParseText(Header + "\n" + body + "\n} }", new CSharpParseOptions(LanguageVersion.Latest));
            var compilation = CSharpCompilation.Create(
                "Cell" + Guid.NewGuid().ToString("N"),
                [tree],
                References(),
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, optimizationLevel: OptimizationLevel.Release,
                    nullableContextOptions: NullableContextOptions.Disable, allowUnsafe: false,
                    concurrentBuild: false));
            using var stream = new MemoryStream();
            var emit = compilation.Emit(stream);
            if (emit.Success) return (stream.ToArray(), []);
            lastErrors = emit.Diagnostics
                .Where(d => d.Severity == DiagnosticSeverity.Error)
                .Select(d => $"line {d.Location.GetLineSpan().StartLinePosition.Line}: {d.GetMessage()} ({d.Id})")
                .Distinct().ToList();
        }
        return (null, lastErrors);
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

    private static IReadOnlyList<MetadataReference> References()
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
