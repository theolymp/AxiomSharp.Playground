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

    /// <summary>Values of the top-level variables of the running cell, collected by the code the runner appends to the cell.</summary>
    public static readonly List<(string Name, object? Value)> Captured = [];

    /// <summary>Variables inherited from the cells above the running cell.</summary>
    public static IReadOnlyDictionary<string, object?> Scope { get; set; } = new Dictionary<string, object?>();

    /// <summary>Called by the generated prelude of a cell to read an inherited variable; not meant for cell authors.</summary>
    public static object? __Get(string name) => Scope[name];

    /// <summary>Called by the generated code at the end of a cell; not meant for cell authors.</summary>
    public static void __Capture(string name, object? value) => Captured.Add((name, value));
}
