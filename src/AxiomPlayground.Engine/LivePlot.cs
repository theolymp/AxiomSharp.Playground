using System.Globalization;
using System.Text;
using AxiomSharp.Core.Expressions;

namespace AxiomPlayground.Engine;

/// <summary>A curve for the page to draw: its formula as a postfix program (see <see cref="Postfix"/>).</summary>
public sealed record LiveCurve(string Label, string Program);

/// <summary>A letter besides the plot variable, offered as a slider.</summary>
public sealed record LiveParameter(string Name, double Value);

/// <summary>What the page needs to redraw a function plot itself while it is zoomed, panned or a slider moves.</summary>
public sealed record LivePlot(IReadOnlyList<LiveCurve> Curves, string Variable, double XMin, double XMax, IReadOnlyList<LiveParameter> Parameters, string Kind = "curves");

/// <summary>
/// Writes an expression as space-separated postfix tokens: numbers, <c>x</c> and <c>y</c> for the variables, <c>p0</c>,
/// <c>p1</c>, ... for parameters, the operators <c>+ - * / ^ neg</c>, <c>root:n:d</c> for a real odd root and function names.
/// </summary>
public static class Postfix
{
    private static readonly HashSet<string> Functions = ["sin", "cos", "tan", "asin", "arcsin", "acos", "arccos", "atan", "arctan",
        "sinh", "cosh", "tanh", "exp", "ln", "log", "sqrt", "abs", "floor", "ceil", "sign"];

    /// <summary>Null when the expression holds something the page cannot evaluate.</summary>
    public static string? Write(Expression e, IReadOnlyDictionary<string, string> names)
    {
        var sb = new StringBuilder();
        return Append(e, names, sb) ? sb.ToString().TrimEnd() : null;
    }

    private static bool Append(Expression e, IReadOnlyDictionary<string, string> names, StringBuilder sb)
    {
        bool Both(BinaryExpression b, string op) => Append(b.Left, names, sb) && Append(b.Right, names, sb) && Token(op);
        bool Token(string t) { sb.Append(t).Append(' '); return true; }
        static string Number(double d) => d.ToString("R", CultureInfo.InvariantCulture);

        return e switch
        {
            ConstantExpression c => double.IsFinite(c.Value.ToDouble()) && Token(Number(c.Value.ToDouble())),
            VariableExpression v => names.TryGetValue(v.Name, out var n) && Token(n),
            AddExpression a => Both(a, "+"),
            SubtractExpression s => Both(s, "-"),
            MultiplyExpression m => Both(m, "*"),
            DivideExpression d => Both(d, "/"),
            NegateExpression n => Append(n.Operand, names, sb) && Token("neg"),
            PowerExpression { Exponent: ConstantExpression c } p when c.Value.Denominator != 1 && c.Value.Denominator % 2 == 1
                => Append(p.Base, names, sb) && Token($"root:{c.Value.Numerator}:{c.Value.Denominator}"),
            PowerExpression p => Both(p, "^"),
            FunctionExpression { FunctionName: "pi" } => Token(Number(Math.PI)),
            FunctionExpression { FunctionName: "e" } => Token(Number(Math.E)),
            FunctionExpression f => Functions.Contains(f.FunctionName) && Append(f.Argument, names, sb) && Token(f.FunctionName),
            _ => false,
        };
    }
}
