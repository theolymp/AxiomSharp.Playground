using System.Globalization;
using System.Text;

namespace AxiomPlayground.Engine;

/// <summary>A curve to draw: a label and a function of one real variable.</summary>
public sealed record Curve(string Label, Func<double, double> Function);

/// <summary>Renders function graphs as a self-contained SVG string (no scripts, themed through CSS variables).</summary>
public static class SvgPlot
{
    private static int _counter;
    /// <summary>Series colours: CSS variables the page sets per colour scheme, with the light values as fallback.</summary>
    internal static readonly string[] Colors = ["var(--s0,#1f6fb2)", "var(--s1,#c2410c)", "var(--s2,#15803d)", "var(--s3,#7e22ce)", "var(--s4,#b45309)", "var(--s5,#0f766e)"];

    private const int LegendRow = 20, LegendLength = 64;

    public static string Render(IReadOnlyList<Curve> curves, double xMin, double xMax, int width = 640, int height = 380, int samples = 600,
        bool logX = false, (double Min, double Max)? yRange = null, double? yTickStep = null, string? title = null,
        Action<StringBuilder, Func<double, double>, Func<double, double>>? overlay = null, bool logY = false, int right = 14,
        IReadOnlyList<string>? xNames = null)
    {
        if (!(xMax > xMin)) throw new ArgumentException("The plot range must have xMax > xMin.");
        var series = new List<List<(double X, double Y)>>();
        var ys = new List<double>();
        foreach (var curve in curves)
        {
            var pts = new List<(double, double)>(samples + 1);
            for (int i = 0; i <= samples; i++)
            {
                double x = xMin + (xMax - xMin) * i / samples;
                double y;
                try { y = curve.Function(x); } catch (Exception) { y = double.NaN; }
                pts.Add((x, y));
                if (double.IsFinite(y)) ys.Add(y);
            }
            series.Add(pts);
        }

        // y range: robust against poles (use the 2nd..98th percentile, then pad)
        double yMin, yMax;
        if (yRange is { } fixedRange) { (yMin, yMax) = fixedRange; }
        else if (ys.Count == 0) { yMin = -1; yMax = 1; }
        else
        {
            ys.Sort();
            double lo = ys[(int)((ys.Count - 1) * 0.02)], hi = ys[(int)((ys.Count - 1) * 0.98)];
            if (ys[0] >= lo - 1e-12 * Math.Abs(lo) && ys[^1] <= hi + 1e-12 * Math.Abs(hi)) { lo = ys[0]; hi = ys[^1]; }
            if (hi - lo < 1e-9) { lo -= 1; hi += 1; }
            double pad = (hi - lo) * 0.08;
            yMin = lo - pad; yMax = hi + pad;
        }

        // a title "A over B" names the axes and is written there; any other title stands above the plot
        var (yLabel, xLabel) = AxisLabels(title);
        // on a phone the tick labels are 17 px high in the units of the drawing, about 9.6 px per character
        var yTicks = yTickStep is { } step
            ? Enumerable.Range((int)Math.Ceiling(yMin / step), Math.Max(0, (int)Math.Floor(yMax / step) - (int)Math.Ceiling(yMin / step) + 1)).Select(k => k * step).ToList()
            : logY ? LogTicks(yMin, yMax)
            : Ticks(yMin, yMax, 6);
        int longest = yTicks.Count == 0 ? 0 : yTicks.Max(t => YTick(t).Length);
        int left = Math.Max(yLabel is null ? 48 : 70, (int)Math.Ceiling(9.6 * longest) + (yLabel is null ? 8 : 34)), bottom = xLabel is null ? 30 : 46;
        int top = title is null || yLabel is not null ? 14 : 24;
        string YTick(double t) => Label(logY ? Math.Round(Math.Pow(10, t)) : t);
        double pw = width - left - right, ph = height - top - bottom;
        double SX(double x) => left + (x - xMin) / (xMax - xMin) * pw;
        double SY(double y) => top + (yMax - y) / (yMax - yMin) * ph;
        static string F(double d) => d.ToString("0.##", CultureInfo.InvariantCulture);

        int id = Interlocked.Increment(ref _counter);
        var sb = new StringBuilder();
        sb.Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {width} {height + (curves.Count > 1 ? curves.Count * LegendRow + 4 : 0)}\" class=\"plot-svg\" role=\"img\" aria-label=\"{System.Net.WebUtility.HtmlEncode(title ?? "Function plot")}\">");
        sb.Append($"<rect x=\"{left}\" y=\"{top}\" width=\"{F(pw)}\" height=\"{F(ph)}\" class=\"plot-frame\"/>");

        // on a logarithmic axis x is the decimal exponent; one tick per decade, thinned for wide ranges
        var xTicks = xNames is not null ? [.. Enumerable.Range(1, xNames.Count).Select(k => (double)k)]
            : logX
            ? Ticks(xMin, xMax, 8).Where(t => Math.Abs(t - Math.Round(t)) < 1e-9).ToList()
            : Ticks(xMin, xMax, 8);
        // where the numbers would run into each other only every second or third is written, counted from zero;
        // the grid lines stay
        double apart = xTicks.Count > 1 ? xTicks[1] - xTicks[0] : 1;
        int widest = xNames is null && xTicks.Count > 0 ? xTicks.Max(t => Label(logX ? Math.Pow(10, t) : t).Length) : 0;
        int every = Math.Max(1, (int)Math.Ceiling((9.6 * widest + 4) / (apart / (xMax - xMin) * pw)));
        double labelled = double.NegativeInfinity;
        foreach (double t in xTicks)
        {
            double px = SX(t);
            sb.Append($"<line x1=\"{F(px)}\" y1=\"{top}\" x2=\"{F(px)}\" y2=\"{F(top + ph)}\" class=\"plot-grid\"/>");
            // a label at the right edge ends there, or half of it would be cut off
            var (tx, anchor) = px > width - 36 && right < 36 ? (width - 1.0, "end") : (px, "middle");
            string text = xNames is null ? Label(logX ? Math.Pow(10, t) : t) : xNames[(int)t - 1];
            double wide = 9.6 * text.Length, start = anchor == "end" ? tx - wide : tx - wide / 2;
            if (xNames is null && ((long)Math.Round(t / apart) % every != 0 || start < labelled + 4)) continue;
            labelled = start + wide;
            sb.Append($"<text x=\"{F(tx)}\" y=\"{F(top + ph + 18)}\" class=\"plot-tick\" text-anchor=\"{anchor}\">{System.Net.WebUtility.HtmlEncode(text)}</text>");
        }
        foreach (double t in yTicks)
        {
            double py = SY(t);
            sb.Append($"<line x1=\"{left}\" y1=\"{F(py)}\" x2=\"{F(left + pw)}\" y2=\"{F(py)}\" class=\"plot-grid\"/>");
            sb.Append($"<text x=\"{left - 6}\" y=\"{F(py + 4)}\" class=\"plot-tick\" text-anchor=\"end\">{YTick(t)}</text>");
        }
        if (!logX && xMin < 0 && xMax > 0) sb.Append($"<line x1=\"{F(SX(0))}\" y1=\"{top}\" x2=\"{F(SX(0))}\" y2=\"{F(top + ph)}\" class=\"plot-axis\"/>");
        if (yMin < 0 && yMax > 0) sb.Append($"<line x1=\"{left}\" y1=\"{F(SY(0))}\" x2=\"{F(left + pw)}\" y2=\"{F(SY(0))}\" class=\"plot-axis\"/>");

        sb.Append($"<clipPath id=\"plot-clip-{id}\"><rect x=\"{left}\" y=\"{top}\" width=\"{F(pw)}\" height=\"{F(ph)}\"/></clipPath><g clip-path=\"url(#plot-clip-{id})\">");
        double jump = (yMax - yMin) * 1.5;
        for (int s = 0; s < series.Count; s++)
        {
            var d = new StringBuilder();
            bool pen = false;
            double prev = double.NaN;
            foreach (var (x, y) in series[s])
            {
                if (!double.IsFinite(y) || (pen && Math.Abs(y - prev) > jump)) { pen = false; }
                if (!double.IsFinite(y)) { prev = double.NaN; continue; }
                d.Append(pen ? 'L' : 'M').Append(F(SX(x))).Append(' ').Append(F(Math.Clamp(SY(y), -1e5, 1e5)));
                pen = true;
                prev = y;
            }
            sb.Append($"<path d=\"{d}\" fill=\"none\" style=\"stroke:{Colors[s % Colors.Length]}\" stroke-width=\"2\" stroke-linejoin=\"round\"/>");
        }
        overlay?.Invoke(sb, SX, SY);
        sb.Append("</g>");
        if (yLabel is not null)
        {
            string at = F(top + ph / 2);
            sb.Append($"<text x=\"20\" y=\"{at}\" transform=\"rotate(-90 20 {at})\" class=\"plot-title axis-label\" text-anchor=\"middle\">{System.Net.WebUtility.HtmlEncode(yLabel)}</text>");
            sb.Append($"<text x=\"{F(left + pw / 2)}\" y=\"{F(top + ph + 38)}\" class=\"plot-title axis-label\" text-anchor=\"middle\">{System.Net.WebUtility.HtmlEncode(xLabel!)}</text>");
        }
        else if (title is not null) sb.Append($"<text x=\"{left}\" y=\"{top - 7}\" class=\"plot-title\">{System.Net.WebUtility.HtmlEncode(title)}</text>");

        // the legend sits below the axis, one row per curve, so that it never covers a curve
        if (curves.Count > 1)
            for (int s = 0; s < curves.Count; s++)
            {
                double ly = height + 14 + s * LegendRow;
                var label = curves[s].Label;
                var shown = label.Length > LegendLength ? label[..(LegendLength - 1)] + "\u2026" : label;
                sb.Append($"<line x1=\"{left + 10}\" y1=\"{F(ly - 4)}\" x2=\"{left + 28}\" y2=\"{F(ly - 4)}\" style=\"stroke:{Colors[s % Colors.Length]}\" stroke-width=\"2\"/>");
                sb.Append($"<text x=\"{left + 34}\" y=\"{F(ly)}\" class=\"plot-legend\"><title>{System.Net.WebUtility.HtmlEncode(label)}</title>{System.Net.WebUtility.HtmlEncode(shown)}</text>");
            }
        sb.Append("</svg>");
        return sb.ToString();
    }

    /// <summary>The labels of the two axes in a title such as "gain (dB) over frequency (Hz)".</summary>
    private static (string? Y, string? X) AxisLabels(string? title)
    {
        int over = title?.IndexOf(" over ", StringComparison.Ordinal) ?? -1;
        return over > 0 ? (title![..over], title[(over + 6)..]) : (null, null);
    }

    // exponents of 1, 2 and 5 times a power of ten, for a logarithmic y axis
    private static List<double> LogTicks(double min, double max)
    {
        var ticks = new List<double>();
        for (double decade = Math.Floor(min); decade <= max; decade++)
            foreach (double step in new[] { 1.0, 2, 5 })
                if (decade + Math.Log10(step) is var t && t >= min && t <= max) ticks.Add(t);
        return ticks;
    }

    /// <summary>"Nice" tick positions (1, 2, 5 times a power of ten) inside [min, max].</summary>
    public static IReadOnlyList<double> Ticks(double min, double max, int target)
    {
        double span = max - min;
        double raw = span / Math.Max(1, target);
        double mag = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        double norm = raw / mag;
        double step = (norm < 1.5 ? 1 : norm < 3.5 ? 2 : norm < 7.5 ? 5 : 10) * mag;
        var ticks = new List<double>();
        for (double t = Math.Ceiling(min / step) * step; t <= max + step * 1e-9; t += step)
            ticks.Add(Math.Abs(t) < step * 1e-9 ? 0 : t);
        return ticks;
    }

    private static string Label(double v)
    {
        string s = Math.Abs(v) >= 1e6 || (Math.Abs(v) < 1e-3 && v != 0)
            ? v.ToString("0.##e0", CultureInfo.InvariantCulture)
            : v.ToString("0.####", CultureInfo.InvariantCulture);
        return s.Replace("-", "−");
    }
}
