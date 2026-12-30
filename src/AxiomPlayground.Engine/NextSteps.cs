using AxiomSharp.Audio;
using AxiomSharp.Calculus;
using AxiomSharp.Control;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Solving;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace AxiomPlayground.Engine;

/// <summary>Something to do next with a result: what it is called and the cell that does it, in ordinary C#.</summary>
public sealed record NextStep(string Label, string Code);

/// <summary>
/// The next steps that fit the type of a result. Only what surely works is offered: what can fail is tried on small
/// values and left out on large ones.
/// </summary>
public static class NextSteps
{
    // a longer expression is not repeated in a new cell
    private const int MaxSource = 200;

    // larger expressions and matrices are not tried
    private const int MaxNodes = 30, MaxSize = 4;

    /// <summary>The last expression of a cell as a new cell can write it, if there is one.</summary>
    public static string? Source(string code)
    {
        var tree = CSharpSyntaxTree.ParseText("class C { void M() {\n" + code + "\n;\n} }", new CSharpParseOptions(LanguageVersion.Latest));
        var body = tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>().FirstOrDefault()?.Body;
        var last = body?.Statements.LastOrDefault(s => s is not EmptyStatementSyntax);
        if (last is not ExpressionStatementSyntax { Expression: var expression } || expression is AssignmentExpressionSyntax) return null;
        var source = expression.ToString();
        if (source.Length is 0 or > MaxSource || source.Contains('\n')) return null;
        return expression is IdentifierNameSyntax or InvocationExpressionSyntax or MemberAccessExpressionSyntax or ElementAccessExpressionSyntax
            ? source : $"({source})";
    }

    /// <summary>At most four steps for a value written as <paramref name="source"/>; <paramref name="visible"/> says which names a later cell knows.</summary>
    public static IReadOnlyList<NextStep> For(object? value, string? source, Func<string, bool> visible)
    {
        if (source is null) return [];
        return value switch
        {
            AxiomSharp.LinearAlgebra.Matrix matrix => ForMatrix(matrix, source),
            AxiomSharp.LinearAlgebra.Vector => [],
            Expression expression => ForExpression(expression, source, visible),
            TransferFunction =>
            [
                new("Bode plot", $"BodePlot({source})"),
                new("Poles", $"{source}.Poles"),
                new("Step response", $"StepPlot({source})"),
            ],
            AudioBuffer<double> => [new("Spectrum", $"SpectrumPlot({source})"), new("Play", $"Listen({source})")],
            _ => [],
        };
    }

    private static List<NextStep> ForMatrix(AxiomSharp.LinearAlgebra.Matrix matrix, string source)
    {
        var steps = new List<NextStep>();
        if (matrix.Rows != matrix.Columns || matrix.Rows > MaxSize) return steps;
        Expression? determinant = null;
        if (Works(() => determinant = matrix.Determinant)) steps.Add(new("Determinant", $"{source}.Determinant"));
        if (Works(() => AxiomSharp.LinearAlgebra.Decompositions.Eigenvalues(matrix))) steps.Add(new("Eigenvalues", $"Decompositions.Eigenvalues({source}).Eigenvalues"));
        if (determinant is not null && determinant.Simplify().ToString() != "0") steps.Add(new("Inverse", $"{source}.Inverse"));
        return steps;
    }

    private static List<NextStep> ForExpression(Expression expression, string source, Func<string, bool> visible)
    {
        var steps = new List<NextStep>();
        var variables = expression.GetVariables();
        if (variables.Count != 1 || variables.First() is not { } name || !visible(name) || !SyntaxFacts.IsValidIdentifier(name)) return steps;
        var letter = Expression.Variable(name);
        bool small = ExprTree.Build(expression) is { Count: <= MaxNodes };
        steps.Add(new("Differentiate", $"{source}.Differentiate({name})"));
        if (small && Works(() => expression.Integrate(letter))) steps.Add(new("Integrate", $"{source}.Integrate({name})"));
        if (small && Works(() =>
            {
                if (PolynomialRoots.Factor(expression, name).ToString() == expression.ToString()) throw new InvalidOperationException("Nothing to factor.");
            }))
            steps.Add(new("Factor", $"PolynomialRoots.Factor({source}, \"{name}\")"));
        steps.Add(new("Plot", $"LinePlot(\"{source.Replace("\"", "")}\", -5, 5, (\"value\", Numeric({source}, {name})))"));
        return steps;
    }

    private static bool Works(Action attempt)
    {
        try
        {
            attempt();
            return true;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return false;
        }
    }
}
