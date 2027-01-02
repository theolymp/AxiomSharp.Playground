using AxiomSharp.Core.Expressions;

namespace AxiomPlayground.Engine;

/// <summary>
/// Fast floating-point evaluation of an expression tree for plotting. The tree is turned into nested delegates once, so
/// that names and exact constants are looked up and converted once and not at every point. Node types it does not know are evaluated
/// exactly by the library and converted, so every expression the library can evaluate still plots (more slowly).
/// </summary>
public static class DoubleEvaluator
{
    /// <summary>Builds a function of <paramref name="variable"/>; other free variables are not allowed.</summary>
    public static Func<double, double> Compile(Expression expression, string variable)
    {
        var extra = expression.GetVariables().Remove(variable);
        if (!extra.IsEmpty)
            throw new ArgumentException($"Cannot plot: unknown symbol {string.Join(", ", extra.Order())} besides {variable}.");
        var node = Build(expression, variable, null);
        return x => node(x, 0);
    }

    /// <summary>Builds a function of two variables; other free variables are not allowed.</summary>
    public static Func<double, double, double> Compile(Expression expression, string first, string second)
    {
        var extra = expression.GetVariables().Remove(first).Remove(second);
        if (!extra.IsEmpty)
            throw new ArgumentException($"Cannot plot: unknown symbol {string.Join(", ", extra.Order())} besides {first} and {second}.");
        return new Func<double, double, double>(Build(expression, first, second));
    }

    private delegate double Node(double x, double y);

    private static Node Build(Expression e, string v, string? w)
    {
        switch (e)
        {
            case ConstantExpression c: return Constant(c.Value.ToDouble());
            case VariableExpression ve:
                if (ve.Name == v) return static (x, _) => x;
                return ve.Name == w ? static (_, y) => y : Constant(double.NaN);
            case AddExpression a: { var (l, r) = (Build(a.Left, v, w), Build(a.Right, v, w)); return (x, y) => l(x, y) + r(x, y); }
            case SubtractExpression s: { var (l, r) = (Build(s.Left, v, w), Build(s.Right, v, w)); return (x, y) => l(x, y) - r(x, y); }
            case MultiplyExpression m: { var (l, r) = (Build(m.Left, v, w), Build(m.Right, v, w)); return (x, y) => l(x, y) * r(x, y); }
            case DivideExpression d: { var (l, r) = (Build(d.Left, v, w), Build(d.Right, v, w)); return (x, y) => l(x, y) / r(x, y); }
            case NegateExpression n: { var operand = Build(n.Operand, v, w); return (x, y) => -operand(x, y); }
            case PowerExpression p: return Power(Build(p.Base, v, w), Build(p.Exponent, v, w), p.Exponent);
            case FunctionExpression { FunctionName: "pi" }: return Constant(Math.PI);
            case FunctionExpression { FunctionName: "e" }: return Constant(Math.E);
            case FunctionExpression f when Known(f.FunctionName) is { } function:
                var argument = Build(f.Argument, v, w);
                return (x, y) => function(argument(x, y));
            default: return Exact(e, v, w);
        }
    }

    private static Node Constant(double value) => (_, _) => value;

    // the library evaluates what is not known here, exactly and once per point
    private static Node Exact(Expression e, string v, string? w) => (x, y) =>
    {
        try
        {
            var first = new Binding(v, AxiomSharp.Core.NumberSystems.Rational.FromDouble(x));
            return w is null ? e.EvaluateDouble(first) : e.EvaluateDouble(first, new Binding(w, AxiomSharp.Core.NumberSystems.Rational.FromDouble(y)));
        }
        catch (Exception) { return double.NaN; }
    };

    private static Node Power(Node b, Node e, Expression exponent)
    {
        // odd roots of negative numbers: x^(1/3) is real for x < 0
        if (exponent is ConstantExpression c && c.Value.Denominator % 2 == 1 && c.Value.Denominator != 1)
        {
            var sign = c.Value.Numerator % 2 == 0 ? 1 : -1;
            return (x, y) =>
            {
                var number = b(x, y);
                return number < 0 ? sign * Math.Pow(-number, e(x, y)) : Math.Pow(number, e(x, y));
            };
        }
        return (x, y) => Math.Pow(b(x, y), e(x, y));
    }

    private static Func<double, double>? Known(string name) => name switch
    {
        "sin" => Math.Sin,
        "cos" => Math.Cos,
        "tan" => Math.Tan,
        "asin" or "arcsin" => Math.Asin,
        "acos" or "arccos" => Math.Acos,
        "atan" or "arctan" => Math.Atan,
        "sinh" => Math.Sinh,
        "cosh" => Math.Cosh,
        "tanh" => Math.Tanh,
        "exp" => Math.Exp,
        "ln" or "log" => Math.Log,
        "log2" => Math.Log2,
        "log10" => Math.Log10,
        "cbrt" => Math.Cbrt,
        "sqrt" => Math.Sqrt,
        "abs" => Math.Abs,
        "floor" => Math.Floor,
        "ceil" => Math.Ceiling,
        "sign" => static a => double.IsNaN(a) ? a : Math.Sign(a),
        _ => null,
    };
}
