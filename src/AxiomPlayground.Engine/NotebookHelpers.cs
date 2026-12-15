using AxiomSharp.Core.Expressions;

namespace AxiomPlayground.Engine;

/// <summary>Names every notebook cell can use without a declaration (imported with <c>using static</c>).</summary>
public static class NotebookHelpers
{
    public static readonly VariableExpression x = Expression.Variable("x");
    public static readonly VariableExpression y = Expression.Variable("y");
    public static readonly VariableExpression z = Expression.Variable("z");
    public static readonly VariableExpression t = Expression.Variable("t");
    public static readonly VariableExpression n = Expression.Variable("n");

    /// <summary>Parses plain math text with the playground's active formula parser: <c>P("x^2 sin x")</c>.</summary>
    public static Expression P(string text) => FormulaParsers.Default.Parse(text);
}
