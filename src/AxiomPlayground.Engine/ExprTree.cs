using System.Text;
using AxiomSharp.Core.Expressions;

namespace AxiomPlayground.Engine;

/// <summary>
/// One node of an expression tree for display: <see cref="Kind"/> is the node type (<c>Add</c>, <c>Power</c>, <c>Function</c>,
/// <c>Constant</c>, <c>Variable</c>, ...), <see cref="Label"/> the value of a leaf, the name of a function or the operator
/// symbol of an inner node.
/// </summary>
public sealed record ExprNode(string Kind, string Label, IReadOnlyList<ExprNode> Children)
{
    public bool IsLeaf => Children.Count == 0;

    /// <summary>Compact form: <c>Add[Power[x,2],1]</c>; leaves print their label, functions their name (<c>sin[x]</c>).</summary>
    public string Compact()
    {
        if (IsLeaf) return Label;
        var sb = new StringBuilder();
        Append(sb);
        return sb.ToString();
    }

    private void Append(StringBuilder sb)
    {
        if (IsLeaf) { sb.Append(Label); return; }
        sb.Append(Kind == "Function" ? Label : Kind).Append('[');
        for (int i = 0; i < Children.Count; i++)
        {
            if (i > 0) sb.Append(',');
            Children[i].Append(sb);
        }
        sb.Append(']');
    }

    /// <summary>Number of nodes in the tree.</summary>
    public int Count => 1 + Children.Sum(c => c.Count);
}

/// <summary>Builds an <see cref="ExprNode"/> tree from an AxiomSharp <see cref="Expression"/>.</summary>
public static class ExprTree
{
    private static readonly IReadOnlyList<ExprNode> None = [];

    /// <summary>Deeper subtrees are shown as one leaf, so that the tree stays readable and can be sent to the page.</summary>
    public const int MaxDepth = 48;

    public static ExprNode Build(Expression e) => Build(e, 1);

    private static ExprNode Build(Expression e, int depth) => depth >= MaxDepth ? new(KindOf(e), e.ToString() ?? "", None) : e switch
    {
        ConstantExpression c => new("Constant", c.Value.ToString(), None),
        VariableExpression v => new("Variable", v.Name, None),
        AddExpression a => Binary("Add", "+", a, depth),
        SubtractExpression s => Binary("Subtract", "-", s, depth),
        MultiplyExpression m => Binary("Multiply", "*", m, depth),
        DivideExpression d => Binary("Divide", "/", d, depth),
        PowerExpression p => Binary("Power", "^", p, depth),
        NegateExpression n => new("Negate", "-", [Build(n.Operand, depth + 1)]),
        FunctionExpression f => new("Function", f.FunctionName, [Build(f.Argument, depth + 1)]),
        _ => new(KindOf(e), e.ToString() ?? "", None),
    };

    private static ExprNode Binary(string kind, string symbol, BinaryExpression b, int depth) => new(kind, symbol, [Build(b.Left, depth + 1), Build(b.Right, depth + 1)]);

    // other node types (scalars of other rings, indexed or domain-constrained expressions) are shown as one leaf
    private static string KindOf(Expression e)
    {
        var name = e.GetType().Name;
        int tick = name.IndexOf('`');
        if (tick >= 0) name = name[..tick];
        return name.EndsWith("Expression", StringComparison.Ordinal) && name.Length > "Expression".Length ? name[..^"Expression".Length] : name;
    }
}
