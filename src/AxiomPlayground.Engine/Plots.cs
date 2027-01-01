using System.Globalization;
using System.Text;
using AxiomSharp.Control;
using AxiomSharp.Core.Expressions;

namespace AxiomPlayground.Engine;

/// <summary>Bode, step response and direction field pictures, drawn with <see cref="SvgPlot"/>.</summary>
internal static class Plots
{
    public static Picture Bode(TransferFunction g, double? from, double? to)
    {
        var corners = g.CornerFrequencies().Select(c => c.Value).Where(v => v > 0 && double.IsFinite(v)).ToList();
        double lo = from ?? (corners.Count == 0 ? 0.01 : Math.Pow(10, Math.Floor(Math.Log10(corners.Min())) - 1));
        double hi = to ?? (corners.Count == 0 ? 100 : Math.Pow(10, Math.Ceiling(Math.Log10(corners.Max())) + 1));
        var data = g.Bode(lo, hi, 601);
        double a = Math.Log10(lo), b = Math.Log10(hi);

        // the samples are equally spaced in log10(frequency), which is the horizontal coordinate
        Curve Sampled(string label, double[] values) => new(label, e => values[(int)Math.Round((e - a) / (b - a) * (values.Length - 1))]);

        string Panel(string title, double[] values, double? tick)
        {
            var finite = values.Where(double.IsFinite).ToList();
            double min = finite.Count == 0 ? -1 : finite.Min(), max = finite.Count == 0 ? 1 : finite.Max();
            double pad = Math.Max((max - min) * 0.08, 1);
            return SvgPlot.Render([Sampled(title, values)], a, b, height: 250, samples: values.Length - 1, logX: true,
                yRange: (min - pad, max + pad), yTickStep: tick, title: title);
        }

        double span = data.PhaseDegrees.Max() - data.PhaseDegrees.Min();
        var svg = Panel("magnitude (dB) over ω (rad/s)", [.. data.MagnitudeDb], null)
            + Panel("phase (degrees) over ω (rad/s)", [.. data.PhaseDegrees], span > 360 ? 90 : span > 135 ? 45 : 15);

        // wider than the drawing, so that zooming out keeps the right branch of the phase
        var wide = g.Bode(Math.Pow(10, a - 2), Math.Pow(10, b + 2), 1601);
        double last = 0;
        var anchor = wide.PhaseDegrees.Select(p => last = double.IsFinite(p) ? p : last).ToArray();
        static double[] Numbers(IEnumerable<AxiomSharp.Core.NumberSystems.Rational> c) => c.Select(r => r.ToDouble()).ToArray();
        double[] num = Numbers(g.Numerator.Coefficients), den = Numbers(g.Denominator.Coefficients);
        var live = num.Concat(den).All(double.IsFinite)
            ? new LivePlot([], "ω", a, b, [], "bode") { Bode = new LiveBode(num, den, a - 2, b + 2, anchor) }
            : null;
        return new Picture(svg, "G(s) = " + g.ToTypst(), "G(s) = " + g.ToLatex(), live);
    }

    public static Picture StepResponse(TransferFunction g, double until)
    {
        if (!(until > 0)) throw new ArgumentException("The step response needs an end time above 0.");
        var response = g.StepResponse(NotebookHelpers.t);
        var svg = SvgPlot.Render([new Curve("y", DoubleEvaluator.Compile(response, "t"))], 0, until, height: 300, title: "step response y(t)");
        var program = Postfix.Write(response, new Dictionary<string, string> { ["t"] = "x" });
        var live = program is null ? null : new LivePlot([new LiveCurve("y", program)], "t", 0, until, []) { From = 0 };
        return new Picture(svg, "y(t) = " + response.ToTypst(), "y(t) = " + response.ToLatex(), live);
    }

    public static Picture SlopeField(Expression slope, IReadOnlyList<(double X, double Y)> through,
        double xMin, double xMax, double yMin, double yMax)
    {
        var f = DoubleEvaluator.Compile(slope, "x", "y");
        var curves = through.Select(p => Trace((_, x, y) => (1, f(x, y)), p, (xMax - xMin) / 600, xMin, xMax, yMin, yMax)).ToList();
        var svg = Field((x, y) => (1, f(x, y)), curves, through, false, xMin, xMax, yMin, yMax, "slope field");
        return new Picture(svg, "y' = " + slope.ToTypst(), "y' = " + slope.ToLatex(),
            Plane("slope", [slope], through, xMin, xMax, yMin, yMax));
    }

    public static Picture Phase(Expression dx, Expression dy, IReadOnlyList<(double X, double Y)> from,
        double xMin, double xMax, double yMin, double yMax)
    {
        var f = DoubleEvaluator.Compile(dx, "x", "y");
        var g = DoubleEvaluator.Compile(dy, "x", "y");
        double h = 0.01;
        var curves = from.Select(p => Trace((_, x, y) => (f(x, y), g(x, y)), p, h, xMin, xMax, yMin, yMax)).ToList();
        var svg = Field((x, y) => (f(x, y), g(x, y)), curves, from, true, xMin, xMax, yMin, yMax, "phase portrait");
        return new Picture(svg, $"x' = {dx.ToTypst()}, quad y' = {dy.ToTypst()}", $@"x' = {dx.ToLatex()}, \quad y' = {dy.ToLatex()}",
            Plane("phase", [dx, dy], from, xMin, xMax, yMin, yMax));
    }

    /// <summary>Level curves by following the sign changes through the squares of a grid (marching squares).</summary>
    public static Picture Contours(string title, Func<double, double, double> f, IReadOnlyList<double> levels,
        double xMin, double xMax, double yMin, double yMax, IReadOnlyList<(string Name, double X, double Y)> marks)
    {
        ArgumentNullException.ThrowIfNull(f);
        if (!(xMax > xMin) || !(yMax > yMin)) throw new ArgumentException("The plot range must have max > min.");
        if (levels.Count == 0) throw new PlainMessageException("Give at least one level.");
        const int columns = 90;
        // about square cells, so that circles stay round
        int height = (int)Math.Clamp(640 * (yMax - yMin) / (xMax - xMin), 240, 640), rows = columns * height / 640;
        var values = new double[columns + 1, rows + 1];
        double dx = (xMax - xMin) / columns, dy = (yMax - yMin) / rows;
        for (int i = 0; i <= columns; i++)
        {
            NotebookHelpers.CheckBudget();
            for (int j = 0; j <= rows; j++) values[i, j] = f(xMin + i * dx, yMin + j * dy);
        }
        static string F(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);
        var legend = levels.Select(l => new Curve("level " + l.ToString("0.###", CultureInfo.InvariantCulture), _ => double.NaN)).ToList();
        var svg = SvgPlot.Render(legend, xMin, xMax, height: height, samples: 1, yRange: (yMin, yMax), title: title, overlay: (sb, sx, sy) =>
        {
            for (int l = 0; l < levels.Count; l++)
            {
                var d = new StringBuilder();
                Span<(double X, double Y)> cut = stackalloc (double, double)[4];
                for (int i = 0; i < columns; i++)
                    for (int j = 0; j < rows; j++)
                    {
                        double a = values[i, j] - levels[l], b = values[i + 1, j] - levels[l],
                            c = values[i + 1, j + 1] - levels[l], e = values[i, j + 1] - levels[l];
                        if (!double.IsFinite(a + b + c + e)) continue;
                        double x = xMin + i * dx, y = yMin + j * dy;
                        int n = 0;
                        if (a < 0 != b < 0) cut[n++] = (x + dx * a / (a - b), y);
                        if (b < 0 != c < 0) cut[n++] = (x + dx, y + dy * b / (b - c));
                        if (e < 0 != c < 0) cut[n++] = (x + dx * e / (e - c), y + dy);
                        if (a < 0 != e < 0) cut[n++] = (x, y + dy * a / (a - e));
                        for (int k = 0; k + 1 < n; k += 2)
                            d.Append('M').Append(F(sx(cut[k].X))).Append(' ').Append(F(sy(cut[k].Y)))
                             .Append('L').Append(F(sx(cut[k + 1].X))).Append(' ').Append(F(sy(cut[k + 1].Y)));
                    }
                sb.Append($"<path d=\"{d}\" fill=\"none\" style=\"stroke:{SvgPlot.Colors[l % SvgPlot.Colors.Length]}\" stroke-width=\"2\" class=\"level-curve\"/>");
            }
            foreach (var (name, x, y) in marks)
                sb.Append(CultureInfo.InvariantCulture, $"<circle cx=\"{F(sx(x))}\" cy=\"{F(sy(y))}\" r=\"4\" style=\"fill:currentColor\"/><text x=\"{F(sx(x) + 6)}\" y=\"{F(sy(y) - 6)}\" font-size=\"16\" class=\"scene-note\" style=\"fill:currentColor\">{System.Net.WebUtility.HtmlEncode(name)}</text>");
        });
        return new Picture(svg);
    }

    /// <summary>The live form of a picture over the (x, y) plane, or null when the page cannot evaluate a formula.</summary>
    internal static LivePlot? Plane(string kind, IReadOnlyList<Expression> formulas, IReadOnlyList<(double X, double Y)> starts,
        double xMin, double xMax, double yMin, double yMax)
    {
        var names = new Dictionary<string, string> { ["x"] = "x", ["y"] = "y" };
        var curves = new List<LiveCurve>();
        foreach (var f in formulas)
        {
            if (Postfix.Write(f, names) is not { } program) return null;
            curves.Add(new LiveCurve(f.ToString() ?? "", program));
        }
        return new LivePlot(curves, "x", xMin, xMax, [], kind)
        {
            YMin = yMin,
            YMax = yMax,
            Starts = starts.Where(p => double.IsFinite(p.X) && double.IsFinite(p.Y)).Select(p => new[] { p.X, p.Y }).ToList(),
        };
    }

    /// <summary>Classical Runge-Kutta, forwards and backwards from the start until the curve leaves the (widened) window.</summary>
    private static List<(double X, double Y)> Trace(Func<double, double, double, (double U, double V)> field, (double X, double Y) start,
        double h, double xMin, double xMax, double yMin, double yMax)
    {
        double mx = xMax - xMin, my = yMax - yMin;
        List<(double, double)> Run(double step)
        {
            var points = new List<(double, double)>();
            var (x, y) = start;
            var before = start;
            for (int i = 0; i < 2000; i++)
            {
                NotebookHelpers.CheckBudget();
                var k1 = field(0, x, y);
                var k2 = field(0, x + step / 2 * k1.U, y + step / 2 * k1.V);
                var k3 = field(0, x + step / 2 * k2.U, y + step / 2 * k2.V);
                var k4 = field(0, x + step * k3.U, y + step * k3.V);
                x += step / 6 * (k1.U + 2 * k2.U + 2 * k3.U + k4.U);
                y += step / 6 * (k1.V + 2 * k2.V + 2 * k3.V + k4.V);
                if (!double.IsFinite(x) || !double.IsFinite(y) || x < xMin - mx || x > xMax + mx || y < yMin - my || y > yMax + my) break;
                // a curve that has come to rest would repeat one point, and points closer than the eye sees only cost time
                bool resting = Math.Abs(x - before.X) / mx + Math.Abs(y - before.Y) / my < 1e-6;
                var last = points.Count > 0 ? points[^1] : start;
                if (resting || Math.Abs(x - last.Item1) / mx + Math.Abs(y - last.Item2) / my >= 1.5e-3) points.Add((x, y));
                before = (x, y);
                if (resting) break;
            }
            return points;
        }

        var back = Run(-h);
        back.Reverse();
        return [.. back, start, .. Run(h)];
    }

    private static string Field(Func<double, double, (double U, double V)> field, List<List<(double X, double Y)>> curves,
        IReadOnlyList<(double X, double Y)> starts, bool arrows, double xMin, double xMax, double yMin, double yMax, string title)
    {
        if (!(xMax > xMin) || !(yMax > yMin)) throw new ArgumentException("The plot range must have max > min.");
        const int columns = 23, rows = 15;
        var colors = SvgPlot.Colors;
        static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        void Overlay(StringBuilder sb, Func<double, double> sx, Func<double, double> sy)
        {
            double cellX = (xMax - xMin) / columns, cellY = (yMax - yMin) / rows;
            double length = 0.65 * Math.Min(Math.Abs(sx(xMin + cellX) - sx(xMin)), Math.Abs(sy(yMin + cellY) - sy(yMin)));
            var d = new StringBuilder();
            for (int i = 0; i < columns; i++)
                for (int j = 0; j < rows; j++)
                {
                    double x = xMin + (i + 0.5) * cellX, y = yMin + (j + 0.5) * cellY;
                    var (u, v) = field(x, y);
                    // the direction in pixels: the two axes may have different scales
                    double px = u * (sx(1) - sx(0)), py = v * (sy(1) - sy(0));
                    double norm = Math.Sqrt(px * px + py * py);
                    if (!double.IsFinite(norm) || norm == 0) continue;
                    px *= length / norm;
                    py *= length / norm;
                    double cx = sx(x), cy = sy(y), ex = cx + px / 2, ey = cy + py / 2;
                    d.Append('M').Append(F(cx - px / 2)).Append(' ').Append(F(cy - py / 2)).Append('L').Append(F(ex)).Append(' ').Append(F(ey));
                    if (arrows)
                        d.Append('M').Append(F(ex - 0.35 * px - 0.2 * py)).Append(' ').Append(F(ey - 0.35 * py + 0.2 * px))
                         .Append('L').Append(F(ex)).Append(' ').Append(F(ey))
                         .Append('L').Append(F(ex - 0.35 * px + 0.2 * py)).Append(' ').Append(F(ey - 0.35 * py - 0.2 * px));
                }
            sb.Append($"<path d=\"{d}\" class=\"field-mark\"/>");
            for (int s = 0; s < curves.Count; s++)
            {
                var path = string.Concat(curves[s].Select((p, k) => (k == 0 ? "M" : "L") + F(sx(p.X)) + " " + F(sy(p.Y))));
                sb.Append($"<path d=\"{path}\" fill=\"none\" style=\"stroke:{colors[s % colors.Length]}\" stroke-width=\"2\" class=\"field-curve\"/>");
                sb.Append($"<circle cx=\"{F(sx(starts[s].X))}\" cy=\"{F(sy(starts[s].Y))}\" r=\"3.5\" style=\"fill:{colors[s % colors.Length]}\"/>");
            }
        }

        return SvgPlot.Render([], xMin, xMax, height: 420, yRange: (yMin, yMax), title: title, overlay: Overlay);
    }
}
