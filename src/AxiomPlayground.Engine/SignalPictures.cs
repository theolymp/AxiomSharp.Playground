using System.Globalization;
using System.Text;
using AxiomSharp.SignalProcessing;

namespace AxiomPlayground.Engine;

/// <summary>Pictures of signals and filters, drawn with <see cref="SvgPlot"/> and reduced to the pixel width.</summary>
internal static class SignalPictures
{
    private const int Columns = 560, TimeCells = 100, FrequencyCells = 40, Shades = 8;

    public static void RequireFinite(ReadOnlySpan<double> x)
    {
        foreach (double v in x)
            if (!double.IsFinite(v)) throw new PlainMessageException("The signal holds NaN or infinite samples and cannot be drawn or measured.");
    }

    public static Picture Spectrum(IReadOnlyList<(string Label, PowerSpectrum Spectrum)> spectra, IReadOnlyList<(double Frequency, string Name)> peaks)
    {
        if (spectra.Count == 0 || spectra.Any(s => s.Spectrum.Frequency.Length < 2))
            throw new PlainMessageException("The signal is too short for a spectrum.");
        foreach (var (_, spectrum) in spectra)
        {
            RequireFinite(spectrum.Frequency);
            RequireFinite(spectrum.Power);
        }
        double max = spectra.Max(s => s.Spectrum.Power.Max());
        if (!(max > 0)) max = 1; // silence: every bin lies at the floor
        double hi = spectra.Max(s => s.Spectrum.Frequency[^1]);
        double lo = Math.Min(hi / 10, Math.Max(20, spectra.Min(s => s.Spectrum.Frequency[1])));
        double a = Math.Log10(lo), b = Math.Log10(hi), half = (b - a) / Columns / 2;
        double Db(double power) => Math.Max(-120, 10 * Math.Log10(power / max));

        // a column shows the strongest of its bins, so that no peak gets lost; between sparse bins it interpolates
        Curve Columnwise((string Label, PowerSpectrum Spectrum) s) => new(s.Label, x =>
        {
            var (f, p) = (s.Spectrum.Frequency, s.Spectrum.Power);
            int first = Array.BinarySearch(f, Math.Pow(10, x - half));
            if (first < 0) first = ~first;
            double end = Math.Pow(10, x + half), best = -1;
            for (int i = first; i < f.Length && f[i] <= end; i++) best = Math.Max(best, p[i]);
            if (best >= 0) return Db(best);
            if (first == 0 || first >= f.Length) return Db(p[Math.Min(first, f.Length - 1)]);
            double share = (Math.Pow(10, x) - f[first - 1]) / (f[first] - f[first - 1]);
            return Db(p[first - 1]) + share * (Db(p[first]) - Db(p[first - 1]));
        });

        var curves = spectra.Select(Columnwise).ToList();
        return new(SvgPlot.Render(curves, a, b, height: 300, samples: Columns, logX: true, yRange: (-120, 12),
            yTickStep: 20, title: "dB over frequency (Hz)",
            overlay: (svg, sx, sy) =>
            {
                foreach (var (frequency, name) in peaks)
                    svg.Append($"<text x=\"{F(sx(Math.Log10(frequency)))}\" y=\"{F(sy(3))}\" class=\"plot-title\" text-anchor=\"middle\">{Encode(name)}</text>");
            }));
    }

    public static Picture Waveform(double sampleRate, IReadOnlyList<(string Label, double[] Samples)> signals)
    {
        if (!(sampleRate > 0) || !double.IsFinite(sampleRate)) throw new PlainMessageException("The sample rate must be a positive number.");
        if (signals.Count == 0 || signals.Any(s => s.Samples.Length == 0)) throw new PlainMessageException("The signal is empty; there is nothing to draw.");
        foreach (var (_, samples) in signals) RequireFinite(samples);
        int n = signals.Max(s => s.Samples.Length);
        bool dense = n > 2 * Columns;
        int steps = dense ? 2 * Columns - 1 : Math.Max(1, n - 1);
        double end = Math.Max(1, n - 1) / sampleRate, peak = signals.Max(s => s.Samples.Max(Math.Abs));
        if (!(peak > 0)) peak = 1;

        // long signals: minimum and maximum of every column, which is what the eye would see of all samples
        Curve Sampled((string Label, double[] Samples) s) => new(s.Label, time =>
        {
            int i = (int)Math.Round(time / end * steps);
            if (!dense) return i < s.Samples.Length ? s.Samples[i] : double.NaN;
            int from = (int)((long)(i / 2) * n / Columns), to = Math.Min(s.Samples.Length, (int)((long)(i / 2 + 1) * n / Columns));
            if (from >= to) return double.NaN;
            var block = s.Samples.AsSpan(from, to - from);
            double value = block[0];
            foreach (double v in block) value = i % 2 == 0 ? Math.Min(value, v) : Math.Max(value, v);
            return value;
        });

        return new(SvgPlot.Render(signals.Select(Sampled).ToList(), 0, end, height: 260, samples: steps,
            yRange: (-1.1 * peak, 1.1 * peak), title: "amplitude over time (s)"));
    }

    public static Picture Spectrogram(double[] x, double sampleRate, int window)
    {
        if (window < 8 || x.Length < window) throw new PlainMessageException("The signal must be at least one window long.");
        if (!(sampleRate > 0) || !double.IsFinite(sampleRate)) throw new PlainMessageException("The sample rate must be a positive number.");
        RequireFinite(x);
        int columns = Math.Min(TimeCells, x.Length - window + 1), rows = Math.Min(FrequencyCells, window / 2);
        var cells = new double[columns, rows];
        double max = double.Epsilon;
        for (int c = 0; c < columns; c++)
        {
            NotebookHelpers.CheckBudget();
            int start = (int)((long)c * (x.Length - window) / Math.Max(1, columns - 1));
            var power = SpectralEstimation.Periodogram(x.AsSpan(start, window), sampleRate, WindowType.Hann).Power;
            for (int i = 0; i < power.Length; i++)
            {
                int r = Math.Min(rows - 1, i * rows / power.Length);
                cells[c, r] = Math.Max(cells[c, r], power[i]);
                max = Math.Max(max, power[i]);
            }
        }

        double duration = x.Length / sampleRate, nyquist = sampleRate / 2;
        return new(SvgPlot.Render([], 0, duration, height: 320, yRange: (0, nyquist), title: "frequency (Hz) over time (s), 60 dB",
            overlay: (svg, sx, sy) =>
            {
                // one path per shade keeps the drawing small
                var paths = Enumerable.Range(0, Shades).Select(_ => new StringBuilder()).ToArray();
                double width = sx(duration / columns) - sx(0), height = sy(0) - sy(nyquist / rows);
                for (int c = 0; c < columns; c++)
                    for (int r = 0; r < rows; r++)
                    {
                        double level = 1 + 10 * Math.Log10(cells[c, r] / max) / 60;
                        if (!(level > 0)) continue;
                        int shade = Math.Min(Shades - 1, (int)(level * Shades));
                        paths[shade].Append($"M{F(sx(duration * c / columns))} {F(sy(nyquist * (r + 1) / rows))}h{F(width)}v{F(height)}h-{F(width)}z");
                    }
                for (int s = 0; s < Shades; s++)
                    if (paths[s].Length > 0)
                        svg.Append($"<path d=\"{paths[s]}\" style=\"fill:{SvgPlot.Colors[0]}\" fill-opacity=\"{F((s + 1.0) / Shades)}\"/>");
            }));
    }

    public static Picture PoleZero(DigitalFilter filter)
    {
        static (double X, double Y, int Count)[] Points(IEnumerable<AxiomSharp.Core.Solving.PolynomialRoot> roots)
            => [.. roots.Select(r => (r.Real.ToDouble(), r.Imaginary.ToDouble(), r.Multiplicity))];
        var poles = Points(filter.Poles);
        var zeros = Points(filter.Zeros);
        double reach = 1.15 * poles.Concat(zeros).Select(p => Math.Max(Math.Abs(p.X), Math.Abs(p.Y))).Append(1.1).Max();

        // width and height are chosen so that both axes have the same scale
        return new(SvgPlot.Render([], -reach, reach, width: 420, height: 412, yRange: (-reach, reach), title: "z plane: poles ×, zeros ○",
            overlay: (svg, sx, sy) =>
            {
                svg.Append($"<circle cx=\"{F(sx(0))}\" cy=\"{F(sy(0))}\" r=\"{F(sx(1) - sx(0))}\" class=\"field-mark\" fill=\"none\"/>");
                foreach (var (x, y, count) in zeros)
                {
                    svg.Append($"<circle cx=\"{F(sx(x))}\" cy=\"{F(sy(y))}\" r=\"6\" fill=\"none\" style=\"stroke:{SvgPlot.Colors[0]}\" stroke-width=\"2\"/>");
                    Multiplicity(x, y, count);
                }
                foreach (var (x, y, count) in poles)
                {
                    svg.Append($"<path d=\"M{F(sx(x) - 6)} {F(sy(y) - 6)}l12 12m0 -12l-12 12\" style=\"stroke:{SvgPlot.Colors[1]}\" stroke-width=\"2\"/>");
                    Multiplicity(x, y, count);
                }
                void Multiplicity(double x, double y, int count)
                {
                    if (count > 1) svg.Append($"<text x=\"{F(sx(x) + 8)}\" y=\"{F(sy(y) - 8)}\" class=\"plot-legend\">{count}</text>");
                }
            }));
    }

    public static Picture Response(double sampleRate, IReadOnlyList<(string Label, DigitalFilter Filter)> filters)
    {
        double a = Math.Log10(20), b = Math.Log10(sampleRate / 2);
        var levels = filters.Select(f => Enumerable.Range(0, Columns + 1).Select(i =>
        {
            double omega = 2 * Math.PI * Math.Pow(10, a + (b - a) * i / Columns) / sampleRate;
            return Math.Max(-200, 20 * Math.Log10(f.Filter.ResponseAt(omega).Magnitude));
        }).ToArray()).ToList();
        double top = levels.Max(l => l.Max()), bottom = Math.Max(-80, levels.Min(l => l.Min()));
        var curves = filters.Select((f, k) => new Curve(f.Label, x => levels[k][(int)Math.Round((x - a) / (b - a) * Columns)])).ToList();
        return new(SvgPlot.Render(curves, a, b, height: 300, samples: Columns, logX: true,
            yRange: (bottom - 3, top + 3), title: "gain (dB) over frequency (Hz)"));
    }

    public static Picture Lines(string title, double from, double to, bool log, IReadOnlyList<(string Label, Func<double, double> Function)> curves)
    {
        var drawn = curves.Select(c => new Curve(c.Label, log ? x => c.Function(Math.Pow(10, x)) : c.Function)).ToList();
        return new(SvgPlot.Render(drawn, log ? Math.Log10(from) : from, log ? Math.Log10(to) : to, height: 300,
            samples: Columns, logX: log, title: title));
    }

    public static Picture Stems(string title, IReadOnlyList<(string Label, (double X, double Y)[] Points)> series)
    {
        var all = series.SelectMany(s => s.Points).ToList();
        if (all.Count == 0) throw new ArgumentException("There is nothing to draw.");
        if (all.Any(p => !double.IsFinite(p.X) || !double.IsFinite(p.Y))) throw new PlainMessageException("The points must be finite numbers.");
        double from = Math.Min(0, all.Min(p => p.X)), to = all.Max(p => p.X) * 1.05, top = all.Max(p => p.Y) * 1.15;
        if (!(to > from)) to = from + 1;
        if (!(top > 0)) top = 1;

        // empty curves give the legend and the colours, the lines themselves are drawn on top
        var legend = series.Select(s => new Curve(s.Label, _ => double.NaN)).ToList();
        return new(SvgPlot.Render(legend, from, to, height: 260, samples: 1, yRange: (0, top), title: title,
            overlay: (svg, sx, sy) =>
            {
                for (int k = 0; k < series.Count; k++)
                    foreach (var (x, y) in series[k].Points)
                        svg.Append($"<line x1=\"{F(sx(x))}\" y1=\"{F(sy(0))}\" x2=\"{F(sx(x))}\" y2=\"{F(sy(y))}\" style=\"stroke:{SvgPlot.Colors[k % SvgPlot.Colors.Length]}\" stroke-width=\"3\"/>");
            }));
    }

    private static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
    private static string Encode(string text) => System.Net.WebUtility.HtmlEncode(text);
}
