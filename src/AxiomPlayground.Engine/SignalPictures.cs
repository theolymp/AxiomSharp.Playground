using System.Globalization;
using System.Text;
using AxiomSharp.SignalProcessing;

namespace AxiomPlayground.Engine;

/// <summary>Pictures of signals and filters, drawn with <see cref="SvgPlot"/> and reduced to the pixel width.</summary>
internal static class SignalPictures
{
    private const int Columns = 560;
    private const double Range = 60;

    /// <summary>Size of the image of a spectrogram; smaller for the thumbnails of the gallery.</summary>
    internal static readonly AsyncLocal<(int Columns, int Rows)?> SpectrogramSize = new();

    public static void RequireFinite(ReadOnlySpan<double> x)
    {
        foreach (double v in x)
            if (!double.IsFinite(v)) throw new PlainMessageException("The signal holds NaN or infinite samples and cannot be drawn or measured.");
    }

    // sound starts at 20 Hz; a signal sampled more slowly shows all its frequencies
    private static double Floor(double highest) => highest >= 2000 ? 20 : 0;

    private static string PerUnit(string unit) => unit == "s" ? "Hz" : $"1/{unit}";

    public static Picture Spectrum(IReadOnlyList<(string Label, PowerSpectrum Spectrum)> spectra, IReadOnlyList<(double Frequency, string Name)> peaks,
        string unit = "s")
    {
        if (spectra.Count == 0 || spectra.Any(s => s.Spectrum.Frequency.Length < 2))
            throw new PlainMessageException("The signal is too short for a spectrum.");
        foreach (var (_, spectrum) in spectra)
        {
            RequireFinite(spectrum.Frequency.AsSpan());
            RequireFinite(spectrum.Power.AsSpan());
        }
        double max = spectra.Max(s => s.Spectrum.Power.Max());
        if (!(max > 0)) max = 1; // silence: every bin lies at the floor
        double hi = spectra.Max(s => s.Spectrum.Frequency[^1]);
        double lo = Math.Min(hi / 10, Math.Max(Floor(hi), spectra.Min(s => s.Spectrum.Frequency[1])));
        double a = Math.Log10(lo), b = Math.Log10(hi), half = (b - a) / Columns / 2;
        double Db(double power) => Math.Max(-120, 10 * Math.Log10(power / max));

        // a column shows the strongest of its bins, so that no peak gets lost; between sparse bins it interpolates
        Curve Columnwise((string Label, PowerSpectrum Spectrum) s) => new(s.Label, x =>
        {
            var (f, p) = (s.Spectrum.Frequency, s.Spectrum.Power);
            int first = f.AsSpan().BinarySearch(Math.Pow(10, x - half));
            if (first < 0) first = ~first;
            double end = Math.Pow(10, x + half), best = -1;
            for (int i = first; i < f.Length && f[i] <= end; i++) best = Math.Max(best, p[i]);
            if (best >= 0) return Db(best);
            if (first == 0 || first >= f.Length) return Db(p[Math.Min(first, f.Length - 1)]);
            double share = (Math.Pow(10, x) - f[first - 1]) / (f[first] - f[first - 1]);
            return Db(p[first - 1]) + share * (Db(p[first]) - Db(p[first - 1]));
        });

        var curves = spectra.Select(Columnwise).ToList();
        return new(SvgPlot.Render(curves, a, b, height: 300, samples: Columns, logX: true, yRange: (-120, peaks.Count > 1 ? 48 : 12), // headroom for the names of crowded peaks
            yTickStep: 20, title: $"dB over frequency ({PerUnit(unit)})",
            overlay: (svg, sx, sy) =>
            {
                // a name that would run into its left neighbour moves up a row; one that finds no room in three is left out
                double[] taken = [double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity];
                foreach (var (frequency, name) in peaks.OrderBy(p => p.Frequency))
                {
                    double x = sx(Math.Log10(frequency)), half = 4.8 * name.Length;
                    int row = Array.FindIndex(taken, right => x - half >= right + 4);
                    if (row < 0) continue;
                    taken[row] = x + half;
                    svg.Append($"<text x=\"{F(x)}\" y=\"{F(sy(3) - 23 * row)}\" class=\"plot-title\" text-anchor=\"middle\">{Encode(name)}</text>");
                }
            }));
    }

    public static Picture Waveform(double sampleRate, IReadOnlyList<(string Label, double[] Samples)> signals, string unit = "s")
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
            yRange: (-1.1 * peak, 1.1 * peak), title: $"amplitude over time ({unit})"));
    }

    /// <summary>
    /// The window for a signal of <paramref name="length"/> samples: the power of two nearest to 32 ms, at most a quarter
    /// of the signal, and between 64 and 4096 samples.
    /// </summary>
    internal static int SpectrogramWindow(int length, double sampleRate)
    {
        int window = 1 << Math.Clamp((int)Math.Round(Math.Log2(Math.Max(1, 0.032 * sampleRate))), 6, 12);
        while (window > 64 && window > length / 4) window /= 2;
        return Math.Max(8, Math.Min(window, length));
    }

    /// <summary>
    /// Level over time and frequency as an image: overlapping Hann windows, padded with zeros to at least twice their
    /// length, one column per pixel; 60 dB below the strongest value and a colour bar.
    /// </summary>
    public static Picture Spectrogram(ReadOnlySpan<double> x, double sampleRate, int window = 0, bool logFrequency = false, string unit = "s")
        => Spectrogram(x, sampleRate, window, logFrequency, unit, 0);

    // upTo: the highest frequency of the axis; 0 draws up to half the sample rate, or less when all that sounds is far below
    private static Picture Spectrogram(ReadOnlySpan<double> x, double sampleRate, int window, bool logFrequency, string unit, double upTo)
    {
        if (!(sampleRate > 0) || !double.IsFinite(sampleRate)) throw new PlainMessageException("The sample rate must be a positive number.");
        if (window == 0) window = SpectrogramWindow(x.Length, sampleRate);
        if (window < 8 || x.Length < window) throw new PlainMessageException("The signal must be at least one window long.");
        if (window > 1 << 16) throw new PlainMessageException("A window of at most 65536 samples can be drawn.");
        RequireFinite(x);

        var (columns, rows) = SpectrogramSize.Value ?? (720, 300);
        columns = Math.Min(columns, x.Length);
        int size = (int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)Math.Max(2 * window, 1024));
        size = Math.Max(Math.Min(size, 8192), (int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)window));
        var hann = new double[window];
        for (int i = 0; i < window; i++) hann[i] = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / window);

        double duration = x.Length / sampleRate, nyquist = sampleRate / 2, resolution = sampleRate / size;
        double lowest = Math.Max(Floor(nyquist), sampleRate / window);
        logFrequency &= lowest < nyquist / 2;
        double highest = upTo > 0 ? upTo : nyquist;
        double bottom = logFrequency ? Math.Log10(lowest) : 0, top = logFrequency ? Math.Log10(highest) : highest;
        double Hertz(double row) => logFrequency ? Math.Pow(10, top - (top - bottom) * row / rows) : top - top * row / rows;

        // a column of a long signal looks at up to three windows of its stretch and keeps the strongest values
        double stretch = (double)x.Length / columns;
        int looks = Math.Clamp((int)(stretch / window) + 1, 1, 3);
        var power = new double[columns * rows];
        var plan = new PairFft(size);
        double[] first = new double[size / 2 + 1], second = new double[size / 2 + 1];
        double[] one = new double[size], two = new double[size];
        var bins = new double[size / 2 + 1];
        double max = 0;
        // the window sits on the middle of its stretch; beyond the ends of the signal there are zeros
        void Cut(double[] block, ReadOnlySpan<double> signal, int place)
        {
            int start = (int)Math.Floor((place / looks + (place % looks + 0.5) / looks) * stretch) - window / 2;
            Array.Clear(block);
            for (int i = Math.Max(0, -start); i < window && start + i < signal.Length; i++) block[i] = signal[start + i] * hann[i];
        }
        // the looks of all columns, two per transform
        for (int place = 0, c = 0; c < columns;)
        {
            NotebookHelpers.CheckBudget();
            bool pair = place + 1 < columns * looks;
            Cut(one, x, place);
            if (pair) Cut(two, x, place + 1);
            plan.Power(one, pair ? two : [], first, pair ? second : []);
            foreach (var look in pair ? new[] { first, second } : [first])
            {
                for (int k = 0; k < bins.Length; k++) bins[k] = place % looks == 0 ? look[k] : Math.Max(bins[k], look[k]);
                if (++place % looks != 0) continue;
                Column(c++);
            }
        }

        void Column(int c)
        {
            for (int r = 0; r < rows; r++)
            {
                // the strongest bin of the pixel; where bins are farther apart than pixels, the value between them
                double from = Hertz(r + 1) / resolution, to = Hertz(r) / resolution, value = -1;
                for (int k = (int)Math.Ceiling(from); k <= to && k < bins.Length; k++) value = Math.Max(value, bins[k]);
                if (value < 0)
                {
                    double middle = Math.Clamp((from + to) / 2, 0, bins.Length - 1);
                    int k = Math.Min((int)middle, bins.Length - 2);
                    value = bins[k] + (middle - k) * (bins[k + 1] - bins[k]);
                }
                power[r * columns + c] = value;
                max = Math.Max(max, value);
            }
        }

        var pixels = new byte[columns * rows];
        for (int i = 0; i < pixels.Length; i++)
        {
            double level = max > 0 ? 1 + 10 * Math.Log10(power[i] / max) / Range : 0;
            pixels[i] = level > 0 ? (byte)Math.Round(255 * Math.Min(1, level)) : (byte)0;
        }
        if (upTo == 0 && !logFrequency)
        {
            // the first pixel that shows anything lies in the highest row
            int sounding = Array.FindIndex(pixels, p => p > 0);
            double reach = sounding < 0 ? nyquist : Hertz(sounding / columns);
            if (reach < nyquist / 4) return Spectrogram(x, sampleRate, window, false, unit, 1.5 * reach);
        }
        var data = Png.Compress(pixels, columns, rows);
        var bar = Png.Compress([.. Enumerable.Range(0, 256).Select(i => (byte)(255 - i))], 1, 256);

        string svg = SvgPlot.Render([], 0, duration, width: 760, height: 360, yRange: (bottom, top), logY: logFrequency,
            title: $"frequency ({PerUnit(unit)}) over time ({unit})", right: 70,
            overlay: (sb, sx, sy) => Images(sb, data, columns, rows, sx(0), sy(top), sx(duration) - sx(0), sy(bottom) - sy(top)));
        var scale = new StringBuilder();
        double barTop = 26, barHeight = 280;
        Images(scale, bar, 1, 256, 706, barTop, 12, barHeight);
        scale.Append($"<rect x=\"706\" y=\"{F(barTop)}\" width=\"12\" height=\"{F(barHeight)}\" fill=\"none\" class=\"plot-grid\"/>");
        scale.Append("<text x=\"712\" y=\"16\" class=\"plot-tick\" text-anchor=\"middle\">dB</text>");
        for (int db = 0; db <= Range; db += 20)
            scale.Append($"<text x=\"723\" y=\"{F(barTop + barHeight * db / Range + 4)}\" class=\"plot-tick\">{(db == 0 ? "0" : "−" + db.ToString(CultureInfo.InvariantCulture))}</text>");
        int end = svg.LastIndexOf("</svg>", StringComparison.Ordinal);
        return new(svg[..end].Replace("class=\"plot-svg\"", "class=\"plot-svg plot-wide spectrogram\"") + scale + "</svg>");
    }

    // the same pixels with the palette of each theme; the stylesheet shows one of the two
    private static void Images(StringBuilder sb, byte[] data, int columns, int rows, double x, double y, double width, double height)
    {
        foreach (var (theme, palette) in new[] { ("light", ColorScale.Light), ("dark", ColorScale.Dark) })
            sb.Append($"<image class=\"spectro-{theme}\" x=\"{F(x)}\" y=\"{F(y)}\" width=\"{F(width)}\" height=\"{F(height)}\" preserveAspectRatio=\"none\" href=\"{Png.DataUri(data, columns, rows, palette)}\"/>");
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

    public static Picture Points(string title, IReadOnlyList<(string Label, (double X, double Y)[] Points)> series)
    {
        var all = series.SelectMany(s => s.Points).ToList();
        if (all.Count == 0) throw new PlainMessageException("There is nothing to draw.");
        var (left, right) = (all.Min(p => p.X), all.Max(p => p.X));
        var (low, high) = (all.Min(p => p.Y), all.Max(p => p.Y));
        double wide = right > left ? 0.03 * (right - left) : 1, tall = high > low ? 0.08 * (high - low) : 1;
        var legend = series.Select(s => new Curve(s.Label, _ => double.NaN)).ToList();
        return new(SvgPlot.Render(legend, left - wide, right + wide, height: 300, samples: 1, yRange: (low - tall, high + tall), title: title,
            overlay: (svg, sx, sy) =>
            {
                for (int k = 0; k < series.Count; k++)
                {
                    // a long column shows every point that adds a pixel
                    var d = new StringBuilder();
                    foreach (var (x, y) in series[k].Points.Select(p => (Math.Round(sx(p.X)), Math.Round(sy(p.Y)))).Distinct())
                        d.Append($"M{F(x)} {F(y)}h0");
                    svg.Append($"<path d=\"{d}\" style=\"stroke:{SvgPlot.Colors[k % SvgPlot.Colors.Length]}\" stroke-width=\"5\" stroke-linecap=\"round\"/>");
                }
            }));
    }

    public static Picture Stems(string title, IReadOnlyList<(string Label, (double X, double Y)[] Points)> series, string[]? names = null)
    {
        var all = series.SelectMany(s => s.Points).ToList();
        if (all.Count == 0) throw new ArgumentException("There is nothing to draw.");
        if (all.Any(p => !double.IsFinite(p.X) || !double.IsFinite(p.Y))) throw new PlainMessageException("The points must be finite numbers.");
        // the x axis starts at 0 unless that would leave most of the picture empty; the stems always stand on y = 0
        double first = all.Min(p => p.X), last = all.Max(p => p.X), width = last - first;
        double from = width > 0 && first > width ? first - width * 0.05 : Math.Min(0, first), to = last + (last - from) * 0.05;
        if (!(to > from)) to = from + 1;
        if (from == first) from -= (to - from) * 0.03;   // a stem on the frame would be cut in half
        if (names is not null) (from, to) = (Math.Min(0.5, first - 0.5), Math.Max(names.Length + 0.5, last + 0.3));
        double bottom = Math.Min(0, all.Min(p => p.Y)) * 1.15, top = Math.Max(0, all.Max(p => p.Y)) * 1.15;
        if (!(top > bottom)) top = 1;

        // empty curves give the legend and the colours, the lines themselves are drawn on top
        var legend = series.Select(s => new Curve(s.Label, _ => double.NaN)).ToList();
        return new(SvgPlot.Render(legend, from, to, height: 260, samples: 1, yRange: (bottom, top), title: title, xNames: names,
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
