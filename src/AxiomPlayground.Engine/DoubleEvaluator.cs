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

    private static double Eval(Expression e, string v, double x)
    {
        switch (e)
        {
            case ConstantExpression c: return c.Value.ToDouble();
            case VariableExpression ve: return ve.Name == v ? x : double.NaN;
            case AddExpression a: return Eval(a.Left, v, x) + Eval(a.Right, v, x);
            case SubtractExpression s: return Eval(s.Left, v, x) - Eval(s.Right, v, x);
            case MultiplyExpression m: return Eval(m.Left, v, x) * Eval(m.Right, v, x);
            case DivideExpression d: return Eval(d.Left, v, x) / Eval(d.Right, v, x);
            case NegateExpression n: return -Eval(n.Operand, v, x);
            case PowerExpression p: return Power(Eval(p.Base, v, x), Eval(p.Exponent, v, x), p.Exponent);
            case FunctionExpression f when TryFunction(f, v, x, out var r): return r;
            default:
                try { return e.EvaluateDouble(new Binding(v, AxiomSharp.Core.NumberSystems.Rational.FromDouble(x))); }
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

    private static bool TryFunction(FunctionExpression f, string v, double x, out double result)
    {
        if (f.FunctionName == "pi") { result = Math.PI; return true; }
        if (f.FunctionName == "e") { result = Math.E; return true; }
        double a = Eval(f.Argument, v, x);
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
