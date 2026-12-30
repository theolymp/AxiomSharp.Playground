using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace AxiomPlayground.Engine;

/// <summary>The names a cell defines for later cells, reads from above and changes in place.</summary>
public sealed record CellNames(IReadOnlySet<string> Defines, IReadOnlySet<string> Reads, IReadOnlySet<string> Mutates)
{
    /// <summary>What another cell can notice when this one changes.</summary>
    public IEnumerable<string> Changes => Defines.Concat(Mutates);
}

/// <summary>
/// Which cells use what other cells make. The names come from the syntax of the cells; what a cell reads and writes
/// comes from Roslyn's data flow, with the names from above declared as parameters around the code.
/// </summary>
public static class CellDependencies
{
    private const string Prefix = "class C { void M(";

    // calls that change the value they are called on, also when their result is used
    private static readonly string[] Mutators =
        ["Add", "AddRange", "Push", "Pop", "Insert", "Remove", "RemoveAt", "RemoveAll", "Clear", "Enqueue", "Dequeue", "Sort", "Reverse", "TryAdd"];

    /// <summary>The names of each cell, in notebook order.</summary>
    public static IReadOnlyList<CellNames> Analyze(IReadOnlyList<string> cells)
    {
        var parsed = cells.Select(Declared).ToList();
        var known = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<CellNames>(cells.Count);
        for (int i = 0; i < cells.Count; i++)
        {
            result.Add(FileCell.Parse(cells[i]) is null
                ? Use(cells[i], parsed[i], known)
                : new CellNames(parsed[i], new HashSet<string>(), new HashSet<string>()));
            known.UnionWith(parsed[i]);
        }
        return result;
    }

    /// <summary>
    /// The cells from <paramref name="from"/> on that use the changed <paramref name="names"/>, directly or through each
    /// other. A cell that defines a name anew without reading it ends the old one.
    /// </summary>
    public static IReadOnlyList<int> Dependants(IReadOnlyList<CellNames> cells, int from, IEnumerable<string> names)
    {
        var changed = new HashSet<string>(names, StringComparer.Ordinal);
        var dependants = new List<int>();
        for (int i = Math.Max(from, 0); i < cells.Count; i++)
        {
            if (cells[i].Reads.Overlaps(changed))
            {
                dependants.Add(i);
                changed.UnionWith(cells[i].Changes);
            }
            else changed.ExceptWith(cells[i].Defines);
        }
        return dependants;
    }

    private static MethodDeclarationSyntax? Method(SyntaxTree tree) => tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>().FirstOrDefault();

    private static SyntaxTree Parse(string parameters, string code) =>
        CSharpSyntaxTree.ParseText(Prefix + parameters + ") {\n" + code + "\n;\n} }", new CSharpParseOptions(LanguageVersion.Latest));

    private static IReadOnlySet<string> Declared(string code)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        if (FileCell.Parse(code) is { } file)
        {
            names.Add(file.Name);
            names.UnionWith(file.IsData ? ["data"] : ["audio", "wav"]);
            return names;
        }
        foreach (var statement in Method(Parse("", code))?.Body?.Statements ?? default)
        {
            if (statement is LocalDeclarationStatementSyntax local)
                names.UnionWith(local.Declaration.Variables.Select(v => v.Identifier.ValueText));
            else if (statement is ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax assignment })
                names.UnionWith(assignment.Left.DescendantNodesAndSelf().OfType<SingleVariableDesignationSyntax>().Select(d => d.Identifier.ValueText));
            else if (statement is LocalFunctionStatementSyntax function)
                names.Add(function.Identifier.ValueText);
        }
        names.Remove("");
        return names;
    }

    private static CellNames Use(string code, IReadOnlySet<string> defines, IReadOnlySet<string> known)
    {
        var above = known.Where(n => !defines.Contains(n) && SyntaxFacts.IsValidIdentifier(n)).ToList();
        var tree = Parse(string.Join(", ", above.Select(n => "object @" + n)), code);
        var body = Method(tree)?.Body;
        var reads = new HashSet<string>(StringComparer.Ordinal);
        var mutates = new HashSet<string>(StringComparer.Ordinal);
        if (body is null || body.Statements.Count == 0) return new CellNames(defines, reads, mutates);

        var model = CSharpCompilation.Create("cell", [tree]).GetSemanticModel(tree);
        var flow = model.AnalyzeDataFlow(body.Statements.First(), body.Statements.Last());
        var used = flow is { Succeeded: true }
            ? flow.ReadInside.Concat(flow.WrittenInside).Concat(flow.Captured).Select(s => s.Name)
            : body.DescendantNodes().OfType<IdentifierNameSyntax>().Select(n => n.Identifier.ValueText);
        reads.UnionWith(used.Where(above.Contains));
        // data flow does not count a call of a parameter that is no delegate, as for a function from above
        reads.UnionWith(body.DescendantNodes().OfType<InvocationExpressionSyntax>().Select(i => (i.Expression as IdentifierNameSyntax)?.Identifier.ValueText ?? "")
            .Where(above.Contains));

        foreach (var node in body.DescendantNodes())
        {
            var target = node switch
            {
                AssignmentExpressionSyntax { Left: ElementAccessExpressionSyntax or MemberAccessExpressionSyntax } a => a.Left,
                InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax m } call
                    when call.Parent is ExpressionStatementSyntax { Parent: not null } statement && !IsLast(statement, body)
                        || Mutators.Contains(m.Name.Identifier.ValueText) => m.Expression,
                _ => null,
            };
            while (target is MemberAccessExpressionSyntax or ElementAccessExpressionSyntax)
                target = target is MemberAccessExpressionSyntax member ? member.Expression : ((ElementAccessExpressionSyntax)target).Expression;
            if (target is IdentifierNameSyntax { Identifier.ValueText: var name } && above.Contains(name)) mutates.Add(name);
        }
        return new CellNames(defines, reads, mutates);
    }

    // the last expression of a cell is its value: a call there is asked for its result, not for a change
    private static bool IsLast(StatementSyntax statement, BlockSyntax body) =>
        body.Statements.LastOrDefault(s => s is not ExpressionStatementSyntax { Expression: IdentifierNameSyntax { Identifier.ValueText: "" } } and not EmptyStatementSyntax) == statement;
}
