using AxiomSharp.Core.Expressions;

namespace AxiomPlayground.Engine;

/// <summary>
/// Fast floating-point evaluation of an expression tree for plotting. Node types it does not know are evaluated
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
        return x => Eval(expression, variable, x);
    }

    /// <summary>Builds a function of two variables; other free variables are not allowed.</summary>
    public static Func<double, double, double> Compile(Expression expression, string first, string second)
    {
        var extra = expression.GetVariables().Remove(first).Remove(second);
        if (!extra.IsEmpty)
            throw new ArgumentException($"Cannot plot: unknown symbol {string.Join(", ", extra.Order())} besides {first} and {second}.");
        return (x, y) => Eval(expression, first, x, second, y);
    }

    private static double Eval(Expression e, string v, double x, string? w = null, double y = 0)
    {
        switch (e)
        {
            case ConstantExpression c: return c.Value.ToDouble();
            case VariableExpression ve: return ve.Name == v ? x : ve.Name == w ? y : double.NaN;
            case AddExpression a: return Eval(a.Left, v, x, w, y) + Eval(a.Right, v, x, w, y);
            case SubtractExpression s: return Eval(s.Left, v, x, w, y) - Eval(s.Right, v, x, w, y);
            case MultiplyExpression m: return Eval(m.Left, v, x, w, y) * Eval(m.Right, v, x, w, y);
            case DivideExpression d: return Eval(d.Left, v, x, w, y) / Eval(d.Right, v, x, w, y);
            case NegateExpression n: return -Eval(n.Operand, v, x, w, y);
            case PowerExpression p: return Power(Eval(p.Base, v, x, w, y), Eval(p.Exponent, v, x, w, y), p.Exponent);
            case FunctionExpression f when TryFunction(f, v, x, w, y, out var r): return r;
            default:
                try
                {
                    var first = new Binding(v, AxiomSharp.Core.NumberSystems.Rational.FromDouble(x));
                    return w is null ? e.EvaluateDouble(first) : e.EvaluateDouble(first, new Binding(w, AxiomSharp.Core.NumberSystems.Rational.FromDouble(y)));
                }
                catch (Exception) { return double.NaN; }
        }
    }

    private static double Power(double b, double e, Expression exponent)
    {
        // odd roots of negative numbers: x^(1/3) is real for x < 0
        if (b < 0 && exponent is ConstantExpression c && c.Value.Denominator % 2 == 1 && c.Value.Denominator != 1)
        {
            double r = Math.Pow(-b, e);
            return c.Value.Numerator % 2 == 0 ? r : -r;
        }
        return Math.Pow(b, e);
    }

    private static bool TryFunction(FunctionExpression f, string v, double x, string? w, double y, out double result)
    {
        if (f.FunctionName == "pi") { result = Math.PI; return true; }
        if (f.FunctionName == "e") { result = Math.E; return true; }
        double a = Eval(f.Argument, v, x, w, y);
        double? r = f.FunctionName switch
        {
            "sin" => Math.Sin(a),
            "cos" => Math.Cos(a),
            "tan" => Math.Tan(a),
            "asin" or "arcsin" => Math.Asin(a),
            "acos" or "arccos" => Math.Acos(a),
            "atan" or "arctan" => Math.Atan(a),
            "sinh" => Math.Sinh(a),
            "cosh" => Math.Cosh(a),
            "tanh" => Math.Tanh(a),
            "exp" => Math.Exp(a),
            "ln" or "log" => Math.Log(a),
            "log2" => Math.Log2(a),
            "log10" => Math.Log10(a),
            "cbrt" => Math.Cbrt(a),
            "sqrt" => Math.Sqrt(a),
            "abs" => Math.Abs(a),
            "floor" => Math.Floor(a),
            "ceil" => Math.Ceiling(a),
            "sign" => Math.Sign(a),
            _ => null,
        };
        result = r ?? double.NaN;
        return r is not null;
    }
}
