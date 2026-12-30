using System.Globalization;
using System.Text;
using AxiomSharp.Core.Expressions;

namespace AxiomPlayground.Engine;

/// <summary>A curve for the page to draw: its formula as a postfix program (see <see cref="Postfix"/>).</summary>
public sealed record LiveCurve(string Label, string Program);

/// <summary>A letter besides the plot variable, offered as a slider; <see cref="Log"/> moves it on a logarithmic scale.</summary>
public sealed record LiveParameter(string Name, double Value, double Min = -5, double Max = 5, bool Log = false);

/// <summary>
/// The coefficients (constant term first) of a transfer function as postfix programs in the sliders: the page evaluates
/// them and draws the magnitude in dB over log10 of the frequency in Hz.
/// </summary>
public sealed record LiveResponse(IReadOnlyList<string> Numerator, IReadOnlyList<string> Denominator);

/// <summary>
/// The coefficients (constant term first) of a transfer function, and the library's unwrapped phase in degrees, equally
/// spaced in log10 of the frequency from <see cref="AnchorFrom"/> to <see cref="AnchorTo"/>: the page computes the response
/// itself and takes the branch of the phase from these samples.
/// </summary>
public sealed record LiveBode(double[] Numerator, double[] Denominator, double AnchorFrom, double AnchorTo, double[] Anchor);

/// <summary>
/// What the page needs to redraw a picture itself while it is zoomed, panned, read or a slider moves. <see cref="Kind"/> is
/// <c>curves</c>, <c>surface</c>, <c>contour</c>, <c>slope</c> (one program: y'), <c>phase</c> (two: x', y'), <c>bode</c>
/// or <c>response</c> (for the last two x is log10 of the frequency).
/// </summary>
public sealed record LivePlot(IReadOnlyList<LiveCurve> Curves, string Variable, double XMin, double XMax, IReadOnlyList<LiveParameter> Parameters, string Kind = "curves")
{
    /// <summary>The vertical range of a plane picture.</summary>
    public double YMin { get; init; }
    public double YMax { get; init; }
    /// <summary>The curves are not defined left of this (a step response starts at 0).</summary>
    public double? From { get; init; }
    /// <summary>Start points (x, y) of the trajectories of a slope field or phase portrait.</summary>
    public IReadOnlyList<double[]>? Starts { get; init; }
    /// <summary>The levels of a contour plot.</summary>
    public IReadOnlyList<double>? Levels { get; init; }
    public LiveBode? Bode { get; init; }
    public LiveResponse? Response { get; init; }
}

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
