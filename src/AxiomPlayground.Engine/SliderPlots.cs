using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.SignalProcessing;

namespace AxiomPlayground.Engine;

/// <summary>Magnitude responses whose letters the page moves with sliders.</summary>
internal static class SliderPlots
{
    private const double From = 1.30103, To = 4.30103; // 20 Hz to 20 kHz
    private const int Columns = 560;

    public static Picture Response(EqualizerBand band, IReadOnlyList<(VariableExpression Letter, double Value, double Min, double Max)> sliders)
    {
        ArgumentNullException.ThrowIfNull(band);
        if (sliders.Count > 9) throw new PlainMessageException("At most nine sliders.");
        foreach (var (letter, value, min, max) in sliders)
            if (!(min < max && value >= min && value <= max && double.IsFinite(min) && double.IsFinite(max)))
                throw new PlainMessageException($"The slider {letter.Name} needs a value between its ends.");

        // the library's transfer function H(s) = numerator / denominator; the coefficient of s^k is the k-th derivative at 0 over k!
        var s = Expression.Variable("s");
        if (band.AnalogTransfer(s) is not DivideExpression h) throw new PlainMessageException("This band has no transfer function to draw.");
        var names = sliders.Select((q, i) => (q.Letter.Name, Token: $"p{i}")).ToDictionary(q => q.Name, q => q.Token);
        var numerator = Coefficients(h.Left, s);
        var denominator = Coefficients(h.Right, s);
        string[] Programs(IEnumerable<Expression> c) => [.. c.Select(e => Postfix.Write(e, names)
            ?? throw new PlainMessageException("Every letter of the band needs a slider."))];
        string[] num = Programs(numerator), den = Programs(denominator);

        // the drawing at the starting values, for hosts without scripts
        var values = sliders.Select(q => q.Value).ToArray();
        double[] n = [.. num.Select(p => Evaluate(p, values))], d = [.. den.Select(p => Evaluate(p, values))];
        double Magnitude(double e)
        {
            double w = 2 * Math.PI * Math.Pow(10, e);
            return 20 * Math.Log10(At(n, w).Magnitude / At(d, w).Magnitude);
        }
        const string title = "magnitude (dB) over frequency (Hz)";
        // the whole curve is drawn: the automatic range would cut off a narrow peak as if it were a pole
        var heights = Enumerable.Range(0, Columns + 1).Select(i => Magnitude(From + (To - From) * i / Columns)).Where(double.IsFinite).ToArray();
        (double, double)? range = null;
        if (heights.Length > 0)
        {
            double low = Math.Max(heights.Min(), -80), high = heights.Max(), pad = Math.Max(1, (high - low) * 0.08);
            range = (low - pad, Math.Max(high, low) + pad);
        }
        var svg = SvgPlot.Render([new Curve(band.Shape.ToString(), Magnitude)], From, To, height: 300, samples: Columns, logX: true,
            yRange: range, title: title);
        var live = new LivePlot([], "f", From, To,
            [.. sliders.Select(q => new LiveParameter(q.Letter.Name, q.Value, q.Min, q.Max, q.Min > 0 && q.Max / q.Min >= 50))], "response")
        {
            Response = new LiveResponse(num, den),
        };
        return new Picture(svg, Live: live);
    }

    private static List<Expression> Coefficients(Expression polynomial, VariableExpression s)
    {
        var result = new List<Expression>();
        var derivative = polynomial;
        long factorial = 1;
        for (int k = 0; k <= 2; k++)
        {
            if (k > 1) factorial *= k;
            var at = derivative.Substitute(s, Expression.Constant(0));
            result.Add((at / Expression.Constant(factorial)).Simplify());
            derivative = derivative.Differentiate(s).Simplify();
        }
        return result;
    }

    private static System.Numerics.Complex At(double[] c, double w)
    {
        System.Numerics.Complex sum = 0, jw = new(0, w);
        for (int k = c.Length - 1; k >= 0; k--) sum = sum * jw + c[k];
        return sum;
    }

    // the postfix programs hold numbers, the sliders and the four operations and powers
    private static double Evaluate(string program, double[] p)
    {
        var stack = new Stack<double>();
        foreach (var token in program.Split(' '))
        {
            if (token.Length == 2 && token[0] == 'p' && char.IsAsciiDigit(token[1])) stack.Push(p[token[1] - '0']);
            else if (token is "+" or "-" or "*" or "/" or "^")
            {
                double b = stack.Pop(), a = stack.Pop();
                stack.Push(token switch { "+" => a + b, "-" => a - b, "*" => a * b, "/" => a / b, _ => Math.Pow(a, b) });
            }
            else if (token == "neg") stack.Push(-stack.Pop());
            else if (token == "sqrt") stack.Push(Math.Sqrt(stack.Pop()));
            else if (token == "exp") stack.Push(Math.Exp(stack.Pop()));
            else stack.Push(double.Parse(token, System.Globalization.CultureInfo.InvariantCulture));
        }
        return stack.Pop();
    }
}
