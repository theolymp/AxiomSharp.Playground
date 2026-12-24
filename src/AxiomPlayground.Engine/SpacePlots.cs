using System.Globalization;
using System.Text;
using AxiomSharp.Core.Expressions;

namespace AxiomPlayground.Engine;

/// <summary>Surfaces, contour lines and vector fields of two variables, over the same square range of x and y.</summary>
internal static class SpacePlots
{
    private const int Cells = 36;
    private const double Azimuth = 0.6, Elevation = 0.5;

    private static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
    private static string N(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
    private static string Hue(double t) => $"hsl({F(210 - 190 * Math.Clamp(t, 0, 1))},62%,50%)";

    private static (double[,] Z, double Min, double Max) Sample(Func<double, double, double> f, double lo, double hi, int n)
    {
        var z = new double[n + 1, n + 1];
        double min = double.PositiveInfinity, max = double.NegativeInfinity;
        for (int i = 0; i <= n; i++)
        {
            NotebookHelpers.CheckBudget();
            for (int j = 0; j <= n; j++)
            {
                double v = f(lo + (hi - lo) * i / n, lo + (hi - lo) * j / n);
                z[i, j] = v;
                if (!double.IsFinite(v)) continue;
                min = Math.Min(min, v);
                max = Math.Max(max, v);
            }
        }
        if (min > max) throw new ArgumentException("The formula has no real value on this range.");
        if (max - min < 1e-9) { min -= 1; max += 1; }
        return (z, min, max);
    }

    private static StringBuilder Open(int width, int height, string label)
        => new StringBuilder($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {width} {height}\" class=\"plot-svg\" role=\"img\" aria-label=\"{label}\">");

    /// <summary>The surface seen from the front left and above, drawn back to front. The page can turn it (js/plot.js).</summary>
    public static string Surface(Func<double, double, double> f, double lo, double hi)
    {
        var (z, min, max) = Sample(f, lo, hi, Cells);
        (double X, double Y, double Depth) Project(double x, double y, double h)
        {
            double u = x * Math.Cos(Azimuth) - y * Math.Sin(Azimuth), w = x * Math.Sin(Azimuth) + y * Math.Cos(Azimuth);
            return (320 + 165 * u, 220 - 165 * (h * Math.Cos(Elevation) + w * Math.Sin(Elevation)), w * Math.Cos(Elevation) - h * Math.Sin(Elevation));
        }
        double Height(double v) => 1.2 * ((v - min) / (max - min)) - 0.6;
        double At(int i) => 2.0 * i / Cells - 1;

        var faces = new List<(double Depth, string Svg)>();
        for (int i = 0; i < Cells; i++)
            for (int j = 0; j < Cells; j++)
            {
                (int I, int J)[] corners = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)];
                if (corners.Any(c => !double.IsFinite(z[c.I, c.J]))) continue;
                var p = corners.Select(c => Project(At(c.I), At(c.J), Height(z[c.I, c.J]))).ToList();
                double mean = corners.Average(c => z[c.I, c.J]);
                faces.Add((p.Average(q => q.Depth),
                    $"<path d=\"M{string.Join("L", p.Select(q => F(q.X) + " " + F(q.Y)))}Z\" fill=\"{Hue((mean - min) / (max - min))}\" class=\"face\"/>"));
            }

        var sb = new StringBuilder("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"60 0 520 440\" class=\"plot-svg\" role=\"img\" aria-label=\"Surface plot\">");
        var floor = new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) }.Select(c => Project(c.Item1, c.Item2, -0.6)).ToList();
        sb.Append($"<path d=\"M{string.Join("L", floor.Select(q => F(q.X) + " " + F(q.Y)))}Z\" class=\"plot-grid\" fill=\"none\"/>");
        foreach (var face in faces.OrderByDescending(x => x.Depth)) sb.Append(face.Svg);
        foreach (var (x, y, text) in new[] { (1.18, -1.0, "x"), (-1.0, 1.18, "y") })
        {
            var p = Project(x, y, -0.6);
            sb.Append($"<text x=\"{F(p.X)}\" y=\"{F(p.Y + 4)}\" class=\"plot-tick axis-name\" text-anchor=\"middle\">{text}</text>");
        }
        sb.Append($"<text x=\"68\" y=\"16\" class=\"plot-tick\">x, y: {N(lo)} to {N(hi)}, z: {N(min)} to {N(max)}</text></svg>");
        return sb.ToString();
    }

    // a square drawing with equal scales: plot area from (48, 14), 420 units wide
    private const double Left = 48, Top = 14, Side = 420;

    private static StringBuilder Square(double lo, double hi, string label)
    {
        var sb = Open(482, 464, label);
        sb.Append($"<rect x=\"{Left}\" y=\"{Top}\" width=\"{Side}\" height=\"{Side}\" class=\"plot-frame\"/>");
        foreach (double t in SvgPlot.Ticks(lo, hi, 6))
        {
            double x = Left + (t - lo) / (hi - lo) * Side, y = Top + (hi - t) / (hi - lo) * Side;
            sb.Append($"<line x1=\"{F(x)}\" y1=\"{Top}\" x2=\"{F(x)}\" y2=\"{Top + Side}\" class=\"plot-grid\"/>");
            sb.Append($"<line x1=\"{Left}\" y1=\"{F(y)}\" x2=\"{Left + Side}\" y2=\"{F(y)}\" class=\"plot-grid\"/>");
            sb.Append($"<text x=\"{F(x)}\" y=\"{Top + Side + 18}\" class=\"plot-tick\" text-anchor=\"middle\">{N(t)}</text>");
            sb.Append($"<text x=\"{Left - 6}\" y=\"{F(y + 4)}\" class=\"plot-tick\" text-anchor=\"end\">{N(t)}</text>");
        }
        return sb;
    }

    /// <summary>Level lines by marching squares, coloured by their level, which each line carries as a tooltip.</summary>
    public static (string Svg, IReadOnlyList<double> Levels) Contour(Func<double, double, double> f, double lo, double hi)
    {
        const int n = 120;
        var (z, min, max) = Sample(f, lo, hi, n);
        // levels inside the middle of the values, so that a pole does not take all of them
        var values = z.Cast<double>().Where(double.IsFinite).Order().ToList();
        double a = values[(int)((values.Count - 1) * 0.02)], b = values[(int)((values.Count - 1) * 0.98)];
        if (b - a < 1e-9) (a, b) = (min, max);
        var levels = SvgPlot.Ticks(a, b, 9).ToList();
        var sb = Square(lo, hi, "Contour plot");
        double step = Side / n;
        foreach (double level in levels)
        {
            var d = new StringBuilder();
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    // corners counter-clockwise; an edge is crossed when its ends lie on different sides of the level
                    (int I, int J)[] c = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)];
                    var v = c.Select(p => z[p.I, p.J]).ToArray();
                    if (v.Any(x => !double.IsFinite(x))) continue;
                    var cuts = new List<string>(4);
                    for (int k = 0; k < 4; k++)
                    {
                        int m = (k + 1) % 4;
                        if ((v[k] < level) == (v[m] < level)) continue;
                        double t = (level - v[k]) / (v[m] - v[k]);
                        cuts.Add(F(Left + (c[k].I + t * (c[m].I - c[k].I)) * step) + " " + F(Top + Side - (c[k].J + t * (c[m].J - c[k].J)) * step));
                    }
                    for (int k = 0; k + 1 < cuts.Count; k += 2) d.Append('M').Append(cuts[k]).Append('L').Append(cuts[k + 1]);
                }
            sb.Append($"<path d=\"{d}\" fill=\"none\" stroke=\"{Hue((level - a) / (b - a))}\" stroke-width=\"1.8\"><title>f = {N(level)}</title></path>");
        }
        sb.Append("</svg>");
        return (sb.ToString(), levels);
    }

    /// <summary>Arrows showing direction, longer and warmer where the field is stronger.</summary>
    public static string Vectors(Func<double, double, double> u, Func<double, double, double> v, double lo, double hi)
    {
        const int n = 17;
        double cell = (hi - lo) / n;
        var arrows = new List<(double X, double Y, double U, double V, double Norm)>();
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                NotebookHelpers.CheckBudget();
                double x = lo + (i + 0.5) * cell, y = lo + (j + 0.5) * cell, p = u(x, y), q = v(x, y), norm = Math.Sqrt(p * p + q * q);
                if (double.IsFinite(norm)) arrows.Add((x, y, p, q, norm));
            }
        if (arrows.Count == 0) throw new ArgumentException("The field has no real value on this range.");
        var norms = arrows.Select(a => a.Norm).Order().ToList();
        double large = Math.Max(norms[(int)((norms.Count - 1) * 0.95)], 1e-12);
        var sb = Square(lo, hi, "Vector field");
        foreach (var a in arrows.Where(a => a.Norm > 0))
        {
            double t = Math.Min(a.Norm / large, 1), length = Side / n * (0.3 + 0.6 * t);
            double px = a.U / a.Norm * length, py = -a.V / a.Norm * length;
            double cx = Left + (a.X - lo) / (hi - lo) * Side, cy = Top + (hi - a.Y) / (hi - lo) * Side, ex = cx + px / 2, ey = cy + py / 2;
            sb.Append($"<path d=\"M{F(cx - px / 2)} {F(cy - py / 2)}L{F(ex)} {F(ey)}M{F(ex - 0.35 * px - 0.2 * py)} {F(ey - 0.35 * py + 0.2 * px)}")
              .Append($"L{F(ex)} {F(ey)}L{F(ex - 0.35 * px + 0.2 * py)} {F(ey - 0.35 * py - 0.2 * px)}\" fill=\"none\" stroke=\"{Hue(t)}\" stroke-width=\"1.6\"/>");
        }
        sb.Append("</svg>");
        return sb.ToString();
    }
}
