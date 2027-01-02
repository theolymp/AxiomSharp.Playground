using AxiomSharp.Logic;
using AxiomSharp.Languages;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Colors;
using System.Text.RegularExpressions;
using System.Runtime.CompilerServices;
using AxiomSharp.Audio;
using AxiomSharp.Control;
using AxiomSharp.Core.Expressions;
using AxiomSharp.GraphTheory;
using AxiomSharp.SignalProcessing;

namespace AxiomPlayground.Engine;

/// <summary>Names every notebook cell can use without a declaration (imported with <c>using static</c>).</summary>
public static partial class NotebookHelpers
{
    /// <summary>The variable $x$, predefined in every cell.</summary>
    public static readonly VariableExpression x = Expression.Variable("x");
    /// <summary>The variable $y$, predefined in every cell.</summary>
    public static readonly VariableExpression y = Expression.Variable("y");
    /// <summary>The variable $z$, predefined in every cell.</summary>
    public static readonly VariableExpression z = Expression.Variable("z");
    /// <summary>The variable $t$, predefined in every cell.</summary>
    public static readonly VariableExpression t = Expression.Variable("t");
    /// <summary>The variable $n$, predefined in every cell.</summary>
    public static readonly VariableExpression n = Expression.Variable("n");

    /// <summary>
    /// Reads plain math text, as typed into the formula line, and returns the expression: <c>P("x^2 sin x")</c>. In code,
    /// operators and functions such as <c>x * x * Sin(x)</c> say the same without a string.
    /// </summary>
    /// <param name="text">The formula, for example <c>e^x cos x</c>.</param>
    /// <returns>The parsed expression.</returns>
    public static Expression P(string text) => FormulaParsers.Default.Parse(text);

    /// <summary>
    /// Bode plot (magnitude in dB, phase in degrees) over a logarithmic frequency axis; without a range it reaches one
    /// decade beyond the corner frequencies: <c>BodePlot(TransferFunction.From(1 / (s + 1), s))</c>.
    /// </summary>
    public static Picture BodePlot(TransferFunction g, double? from = null, double? to = null) => Plots.Bode(g, from, to);

    /// <summary>Unit step response from 0 to <paramref name="until"/>, from the exact inverse Laplace transform.</summary>
    public static Picture StepPlot(TransferFunction g, double until = 10) => Plots.StepResponse(g, until);

    /// <summary>
    /// Unit step response of a sampled system, run as its difference equation in floating point; fast enough to follow a
    /// knob: <c>StepPlot(g.Tustin(new Rational(1, 50)), 8)</c>.
    /// </summary>
    public static Picture StepPlot(DiscreteTransferFunction g, double until = 10)
    {
        ArgumentNullException.ThrowIfNull(g);
        double period = g.SampleTime.ToDouble(), count = Math.Floor(until / period) + 1;
        if (!(until > 0 && count <= 5000)) throw new PlainMessageException("Between 1 and 5000 samples can be drawn.");
        if (!g.IsProper) throw new PlainMessageException("The system needs a numerator of no higher degree than its denominator.");
        // coefficients by powers of z^-1
        var leading = g.Denominator.Degree;
        double[] a = [.. Enumerable.Range(0, leading + 1).Select(k => (g.Denominator[leading - k] / g.Denominator[leading]).ToDouble())];
        double[] b = [.. Enumerable.Range(0, leading + 1).Select(k => (g.Numerator[leading - k] / g.Denominator[leading]).ToDouble())];
        var y = new double[(int)count];
        for (int n = 0; n < y.Length; n++)
            for (int k = 0; k <= leading && k <= n; k++)
                y[n] += b[k] - (k > 0 ? a[k] * y[n - k] : 0);
        double At(double t)
        {
            double at = Math.Clamp(t / period, 0, y.Length - 1);
            int i = Math.Min((int)at, y.Length - 2);
            return i < 0 ? y[0] : y[i] + (at - i) * (y[i + 1] - y[i]);
        }
        return new Picture(SvgPlot.Render([new Curve("y", At)], 0, until, height: 300, title: "step response y(t)"));
    }

    /// <summary>
    /// Slope field of <c>y' = f(x, y)</c> with numerical solution curves through the given points:
    /// <c>SlopeField(x - y, [(0, 1), (0, -2)])</c>.
    /// </summary>
    public static Picture SlopeField(Expression slope, IReadOnlyList<(double X, double Y)>? through = null,
        double xMin = -3, double xMax = 3, double yMin = -3, double yMax = 3)
        => Plots.SlopeField(slope, through ?? [], xMin, xMax, yMin, yMax);

    /// <summary>Phase portrait of <c>x' = dx(x, y)</c>, <c>y' = dy(x, y)</c> with trajectories from the given points.</summary>
    public static Picture PhasePlot(Expression dx, Expression dy, IReadOnlyList<(double X, double Y)>? from = null,
        double xMin = -3, double xMax = 3, double yMin = -3, double yMax = 3)
        => Plots.Phase(dx, dy, from ?? [], xMin, xMax, yMin, yMax);

    /// <summary>Drawing of a graph; edges in <paramref name="highlight"/> (a spanning tree, a path) are emphasised.</summary>
    public static Picture GraphPlot<T>(Graph<T> graph, IEnumerable<Graph<T>.Edge<T>>? highlight = null) where T : IEquatable<T>
        => GraphDrawing.Draw(graph, highlight);

    /// <summary>The state diagram of a finite automaton, in the colours of the page.</summary>
    public static Picture StateDiagram<T>(FiniteAutomaton<T> machine) where T : notnull => Themed(machine.ToSvg());

    /// <summary>
    /// The state diagram of a Mealy or Moore machine; after <paramref name="step"/> inputs of a <paramref name="run"/> the
    /// state reached and the arrow taken to it are marked.
    /// </summary>
    public static Picture StateDiagram<TState, TInput, TOutput>(StateMachine<TState, TInput, TOutput> machine,
        MachineRun<TState, TOutput>? run = null, int step = 0) where TState : notnull where TInput : notnull where TOutput : notnull
    {
        var svg = machine.ToSvg();
        if (run is not null)
        {
            if (step < 0 || step >= run.States.Length)
                throw new PlainMessageException($"The run has the steps 0 to {run.States.Length - 1}.");
            int now = machine.States.IndexOf(run.States[step]);
            int circle = 0;
            svg = Regex.Replace(svg, "<circle [^>]*?fill=\"none\"", m => circle++ == now
                ? m.Value + " style=\"fill:#f59e0b;fill-opacity:0.45\""
                : m.Value);
            if (step > 0)
            {
                int before = machine.States.IndexOf(run.States[step - 1]);
                svg = svg.Replace($"data-from=\"{before}\" data-to=\"{now}\"",
                    $"data-from=\"{before}\" data-to=\"{now}\" style=\"stroke:#d97706;stroke-width:3\"");
            }
        }
        return Themed(svg);
    }

    /// <summary>The derivation tree of a parsed word, root on top, in the colours of the page.</summary>
    public static Picture TreePlot<T>(ParseTree<T> tree) where T : notnull => Themed(tree.ToSvg());

    /// <summary>A drawing the library returns as SVG text, such as <c>Drawing(stress.ToSvg())</c>, in the colours of the page.</summary>
    public static Picture Drawing(string svg) => Themed(svg);

    // a chart of at least 600 units with its own font size: on a phone it scrolls sideways instead of shrinking its text
    private static string Kind(string svg)
        => Regex.IsMatch(svg, "^<svg [^>]*viewBox=\"0 0 [6-9][0-9]{2}[. ][^>]*font-size=\"13\" fill=\"currentColor\">")
            ? "graph-svg wide-chart" : "graph-svg";

    internal static Picture Themed(string svg)
        // a text without a colour of its own takes the colour of the page (a second fill attribute would hide its own one),
        // except in a drawing that brings its own white ground, such as a plot of the library
        => new((Regex.IsMatch(svg, "<rect width=\"[0-9.]+\" height=\"[0-9.]+\" fill=\"#ffffff\"/>")
                ? svg : Regex.Replace(svg, "<text (?![^>]*\\sfill=)", "<text fill=\"currentColor\" ")).Replace("<svg ", $"<svg class=\"{Kind(svg)}\" ").Replace("stroke=\"black\"", "stroke=\"currentColor\"")
            .Replace("<path d=\"M0 0L10 5L0 10z\"/>", "<path d=\"M0 0L10 5L0 10z\" fill=\"currentColor\"/>"));

    /// <summary>Values of the top-level variables of the running cell, collected by the code the runner appends to the cell.</summary>
    /// <summary>Power spectra in dB below the strongest bin, over a logarithmic frequency axis.</summary>
    public static Picture SpectrumPlot(params (string Label, PowerSpectrum Spectrum)[] spectra) => SignalPictures.Spectrum(spectra, []);

    /// <summary>One power spectrum with names written at chosen frequencies.</summary>
    public static Picture SpectrumPlot(PowerSpectrum spectrum, params (double Frequency, string Name)[] peaks)
        => SignalPictures.Spectrum([("spectrum", spectrum)], peaks);

    /// <summary>The spectrum of any evenly sampled signal: <c>SpectrumPlot(x, 100)</c> for 100 samples a second, <c>unit: "day"</c>
    /// for samples a day.</summary>
    public static Picture SpectrumPlot(IEnumerable<double> x, double sampleRate, string unit = "s", params (double Frequency, string Name)[] peaks)
    {
        ArgumentNullException.ThrowIfNull(x);
        return SignalPictures.Spectrum([("spectrum", SpectrumOf(x as double[] ?? [.. x], sampleRate))], peaks, unit);
    }

    /// <summary>The spectrum of an exact sequence.</summary>
    public static Picture SpectrumPlot(Sequence x, double sampleRate = 1, string unit = "s", params (double Frequency, string Name)[] peaks)
    {
        ArgumentNullException.ThrowIfNull(x);
        return SignalPictures.Spectrum([("spectrum", SpectrumOf(x.ToDoubles(), sampleRate))], peaks, unit);
    }

    /// <summary>The spectrum of a sound, mixed to one channel: <c>SpectrumPlot(audio)</c>.</summary>
    public static Picture SpectrumPlot(AudioBuffer<double> audio, params (double Frequency, string Name)[] peaks)
        => SignalPictures.Spectrum([("spectrum", SpectrumOf(audio, -1))], peaks);

    /// <summary>The spectrum of one channel of a sound, counted from 0.</summary>
    public static Picture SpectrumPlot(AudioBuffer<double> audio, int channel, params (double Frequency, string Name)[] peaks)
        => SignalPictures.Spectrum([("spectrum", SpectrumOf(audio, channel))], peaks);

    /// <summary>The spectra of several sounds: <c>SpectrumPlot(("before", audio), ("after", filtered))</c>.</summary>
    public static Picture SpectrumPlot(params (string Label, AudioBuffer<double> Audio)[] sounds)
        => SignalPictures.Spectrum([.. sounds.Select(s => (s.Label, SpectrumOf(s.Audio, -1)))], []);

    /// <summary>Sampled signals over time in seconds.</summary>
    public static Picture WaveformPlot(double sampleRate, params (string Label, IEnumerable<double> Samples)[] signals)
        => SignalPictures.Waveform(sampleRate, [.. signals.Select(s => (s.Label, s.Samples.ToArray()))]);

    /// <summary>One sampled signal over time: <c>WaveformPlot(x, 100)</c> for 100 samples a second.</summary>
    public static Picture WaveformPlot(IEnumerable<double> x, double sampleRate, string unit = "s")
    {
        ArgumentNullException.ThrowIfNull(x);
        return SignalPictures.Waveform(sampleRate, [("signal", x as double[] ?? [.. x])], unit);
    }

    /// <summary>A sound over time: all channels, or the one given, counted from 0. <c>WaveformPlot(audio)</c></summary>
    public static Picture WaveformPlot(AudioBuffer<double> audio, int channel = -1)
    {
        ArgumentNullException.ThrowIfNull(audio);
        var shown = channel < 0 ? Enumerable.Range(0, audio.Channels) : [channel];
        return SignalPictures.Waveform(audio.SampleRate.ToDouble(),
            [.. shown.Select(c => (audio.Channels == 1 ? "sound" : $"channel {c}", Samples(audio, c)))]);
    }

    /// <summary>Several sounds of the same rate over time, each mixed to one channel.</summary>
    public static Picture WaveformPlot(params (string Label, AudioBuffer<double> Audio)[] sounds)
    {
        if (sounds.Length == 0) throw new PlainMessageException("The signal is empty; there is nothing to draw.");
        if (sounds.Any(s => s.Audio.SampleRate != sounds[0].Audio.SampleRate))
            throw new PlainMessageException("The sounds must have the same sample rate to share one time axis.");
        return SignalPictures.Waveform(sounds[0].Audio.SampleRate.ToDouble(), [.. sounds.Select(s => (s.Label, Samples(s.Audio, -1)))]);
    }

    /// <summary>
    /// Level over time and frequency of any evenly sampled signal: vibration, temperature, a measured series or a sound.
    /// <c>SpectrogramPlot(x, 100)</c> takes 100 samples a second; with <c>unit: "day"</c> the rate counts samples a day and
    /// the axes read days. The Hann window is chosen from length and rate unless <paramref name="window"/> gives its number
    /// of samples; 60 dB of range. The linear axis ends early when nothing happens above a quarter of it.
    /// </summary>
    public static Picture SpectrogramPlot(IEnumerable<double> x, double sampleRate, int window = 0, bool logFrequency = false, string unit = "s")
    {
        ArgumentNullException.ThrowIfNull(x);
        return SignalPictures.Spectrogram(x as double[] ?? [.. x], sampleRate, window, logFrequency, unit);
    }

    /// <summary>Level over time and frequency of an exact sequence.</summary>
    public static Picture SpectrogramPlot(Sequence x, double sampleRate = 1, int window = 0, bool logFrequency = false, string unit = "s")
    {
        ArgumentNullException.ThrowIfNull(x);
        return SignalPictures.Spectrogram(x.ToDoubles(), sampleRate, window, logFrequency, unit);
    }

    /// <summary>Level over time and frequency of a function of time, sampled from 0 to <paramref name="until"/>:
    /// <c>SpectrogramPlot(t => Math.Sin(t * t), 20, 50)</c>.</summary>
    public static Picture SpectrogramPlot(Func<double, double> f, double until, double sampleRate, int window = 0,
        bool logFrequency = false, string unit = "s")
    {
        ArgumentNullException.ThrowIfNull(f);
        return SignalPictures.Spectrogram(Sample(f, until, sampleRate), sampleRate, window, logFrequency, unit);
    }

    /// <summary>Level over time and frequency of a sound, mixed to one channel: <c>SpectrogramPlot(audio)</c>.</summary>
    public static Picture SpectrogramPlot(AudioBuffer<double> audio, int window = 0, int channel = -1, bool logFrequency = false)
    {
        ArgumentNullException.ThrowIfNull(audio);
        return SignalPictures.Spectrogram(Samples(audio, channel), audio.SampleRate.ToDouble(), window, logFrequency);
    }

    private static double[] Sample(Func<double, double> f, double until, double sampleRate)
    {
        double count = Math.Round(until * sampleRate);
        if (!(sampleRate > 0) || !(count >= 1)) throw new PlainMessageException("The length and the sample rate must be positive numbers.");
        if (count > MaxSampled) throw new PlainMessageException($"That is {count:0} samples; at most {MaxSampled} are drawn.");
        var x = new double[(int)count];
        for (int i = 0; i < x.Length; i++)
        {
            if (i % 4096 == 0) CheckBudget();
            x[i] = f(i / sampleRate);
        }
        return x;
    }

    private const int MaxSampled = 1 << 22;

    // one channel as an array, or the mean of all for a negative channel
    private static double[] Samples(AudioBuffer<double> audio, int channel)
    {
        ArgumentNullException.ThrowIfNull(audio);
        if (channel >= audio.Channels)
            throw new PlainMessageException($"There is no channel {channel}: the sound has {audio.Channels}, counted from 0.");
        if (channel >= 0) return audio[channel].ToArray();
        var mono = new double[audio.Frames];
        for (int c = 0; c < audio.Channels; c++)
        {
            var samples = audio[c];
            for (int i = 0; i < mono.Length; i++) mono[i] += samples[i] / audio.Channels;
        }
        return mono;
    }

    private static PowerSpectrum SpectrumOf(AudioBuffer<double> audio, int channel)
    {
        ArgumentNullException.ThrowIfNull(audio);
        return SpectrumOf(Samples(audio, channel), audio.SampleRate.ToDouble());
    }

    private static PowerSpectrum SpectrumOf(double[] x, double rate)
    {
        if (!(rate > 0) || !double.IsFinite(rate)) throw new PlainMessageException("The sample rate must be a positive number.");
        SignalPictures.RequireFinite(x);
        if (x.Length < 4) throw new PlainMessageException("The signal is too short for a spectrum.");
        CheckBudget();
        // a short sound as a whole, a long one as the average over overlapping segments
        return x.Length <= 16384
            ? SpectralEstimation.Periodogram(x, rate, WindowType.Hann)
            : PairFft.Welch(x, 8192, rate);
    }

    /// <summary>Poles (crosses) and zeros (circles) of a digital filter with the unit circle.</summary>
    public static Picture PoleZeroPlot(DigitalFilter filter) => SignalPictures.PoleZero(filter);

    /// <summary>Magnitude responses in dB of digital filters run at <paramref name="sampleRate"/>.</summary>
    public static Picture ResponsePlot(double sampleRate, params (string Label, DigitalFilter Filter)[] filters)
        => SignalPictures.Response(sampleRate, filters);

    /// <summary>Curves over a linear axis.</summary>
    public static Picture LinePlot(string title, double from, double to, params (string Label, Func<double, double> Function)[] curves)
        => SignalPictures.Lines(title, from, to, false, curves);

    /// <summary>Curves over a logarithmic axis; the functions take the frequency itself.</summary>
    public static Picture LogPlot(string title, double from, double to, params (string Label, Func<double, double> Function)[] curves)
        => SignalPictures.Lines(title, from, to, true, curves);

    /// <summary>Vertical lines at points (x, height), one colour per series.</summary>
    public static Picture StemPlot(string title, params (string Label, (double X, double Y)[] Points)[] series)
        => SignalPictures.Stems(title, series);

    /// <summary>The same with names on the axis: the first name stands at x = 1, the second at x = 2, and so on.</summary>
    public static Picture StemPlot(string title, string[] names, params (string Label, (double X, double Y)[] Points)[] series)
        => SignalPictures.Stems(title, series, names);

    /// <summary>Filled fields with a label below each: colours to look at. Values outside sRGB are clipped for the screen.</summary>
    public static Picture Swatches(params (string Label, Srgb<double> Colour)[] fields) => ColourPictures.Swatches(fields);

    /// <summary>The same for exact colours.</summary>
    public static Picture Swatches(params (string Label, Srgb<Rational> Colour)[] fields)
        => ColourPictures.Swatches([.. fields.Select(f => (f.Label, new Srgb<double>(f.Colour.R.ToDouble(), f.Colour.G.ToDouble(), f.Colour.B.ToDouble())))]);

    /// <summary>One band per function, each running from t = 0 on the left to t = 1 on the right.</summary>
    public static Picture ColorStrips(params (string Label, Func<double, Srgb<double>> Colour)[] bands) => ColourPictures.Strips(bands);

    /// <summary>Several pictures, one below the other.</summary>
    public static Picture Stack(params Picture[] pictures) => new(string.Concat(pictures.Select(p => p.Svg)),
        Clips: pictures.Any(p => p.Clips is not null) ? [.. pictures.SelectMany(p => p.Clips ?? [])] : null,
        Notes: pictures.Any(p => p.Notes is not null) ? [.. pictures.SelectMany(p => p.Notes ?? [])] : null);

    /// <summary>The message of a cell that uses <c>audio</c> or <c>wav</c> with no sound cell above; the page offers sounds then.</summary>
    public const string NeedsSound = "This cell needs a sound: add one above it (Add, then Sound or data).";

    /// <summary>The same for <c>data</c>.</summary>
    public const string NeedsData = "This cell needs data: add a table above it (Add, then Sound or data).";

    /// <summary>The sound of the nearest file cell above; this member only speaks up when there is none.</summary>
    public static AudioBuffer<double> audio => throw new PlainMessageException(NeedsSound);

    /// <summary>The older name of <see cref="audio"/>.</summary>
    public static AudioBuffer<double> wav => throw new PlainMessageException(NeedsSound);

    /// <summary>The table of the nearest file cell above.</summary>
    public static Dataset data => throw new PlainMessageException(NeedsData);

    /// <summary>Points without lines, one colour per series: a long-run diagram, or a map over two parameters.</summary>
    public static Picture ScatterPlot(string title, params (string Label, (double X, double Y)[] Points)[] series)
        => SignalPictures.Points(title, series);

    /// <summary>
    /// The level curves f(x, y) = level over the window, with named points:
    /// <c>ContourPlot("height", (x, y) =&gt; x * x + y * y, [1, 4], -3, 3, -2, 2)</c>.
    /// </summary>
    public static Picture ContourPlot(string title, Func<double, double, double> f, double[] levels, double xMin, double xMax,
        double yMin, double yMax, params (string Name, double X, double Y)[] marks)
        => Plots.Contours(title, f, levels, xMin, xMax, yMin, yMax, marks);

    /// <summary>Every column of a table over the first one, as points: <c>DataPlot(data)</c>.</summary>
    public static Picture DataPlot(Dataset table)
    {
        ArgumentNullException.ThrowIfNull(table);
        if (table.Columns.Count == 1) return SignalPictures.Points("values over row",
            [(table[0].Name, [.. table[0].Doubles.Select((v, i) => ((double)i, v))])]);
        return SignalPictures.Points($"{(table.Columns.Count == 2 ? table[1].Name : "values")} over {table[0].Name}",
            [.. table.Columns.Skip(1).Select(c => (c.Name, table[0].Doubles.Zip(c.Doubles).ToArray()))]);
    }

    /// <summary>Points of one column over another: <c>DataPlot(data["time"], data["height"])</c>.</summary>
    public static Picture DataPlot(Series x, Series y)
    {
        ArgumentNullException.ThrowIfNull(x);
        ArgumentNullException.ThrowIfNull(y);
        if (x.Count != y.Count) throw new PlainMessageException("Both columns must have the same number of rows.");
        return SignalPictures.Points($"{y.Name} over {x.Name}", [(y.Name, x.Doubles.Zip(y.Doubles).ToArray())]);
    }

    /// <summary>A player with the waveform; at most 10 s, 2 channels and 48 kHz, never normalised: <c>Listen(wav)</c>.</summary>
    public static Picture Listen(AudioBuffer<double> audio) => new("", Clips: [Sound.Clip("sound", audio)]);

    /// <summary>A player for one channel of samples: <c>Listen(samples, 8000)</c>.</summary>
    public static Picture Listen(IEnumerable<double> samples, int rate)
        => Listen(AudioBuffer<double>.Mono(rate, samples as double[] ?? [.. samples]));

    /// <summary>Several players below each other: <c>Compare(("before", a), ("after", b))</c>.</summary>
    public static Picture Compare(params (string Label, AudioBuffer<double> Audio)[] sounds)
        => sounds.Length is >= 1 and <= 4
            ? new("", Clips: [.. sounds.Select(s => Sound.Clip(s.Label, s.Audio))])
            : throw new PlainMessageException("Compare takes one to four sounds.");

    /// <summary>Level, RMS, loudness, spectrum and spectrogram on one card: <c>Analyze(wav)</c>.</summary>
    public static Picture Analyze(AudioBuffer<double> audio) => Sound.Analyze(audio);

    /// <summary>
    /// Magnitude of an analog equaliser band with sliders for its letters; the page redraws it from the formulas of the
    /// transfer function: <c>SliderResponse(EqualizerBand.LowPass(f, q), (f, 1000, 100, 10000), (q, 0.7, 0.3, 8))</c>.
    /// </summary>
    public static Picture SliderResponse(EqualizerBand band, params (VariableExpression Letter, double Value, double Min, double Max)[] sliders)
        => SliderPlots.Response(band, sliders);

    /// <summary>A fast floating-point function of an expression in one variable, for drawing: <c>Numeric(f, x)(0.5)</c>.</summary>
    public static Func<double, double> Numeric(Expression f, VariableExpression variable) => DoubleEvaluator.Compile(f, variable.Name);

    /// <summary>A rotary knob: <c>var f = Knob("cut-off", 20, 20000, 1000, unit: "Hz", log: true);</c></summary>
    public static PanelControl Knob(string name, double min, double max, double start, string? unit = null, bool log = false, double step = 0)
        => Range("knob", name, min, max, start, unit, log, step);

    /// <summary>A slider with the same arguments as <see cref="Knob(string, double, double, double, string?, bool, double)"/>.</summary>
    public static PanelControl Slider(string name, double min, double max, double start, string? unit = null, bool log = false, double step = 0)
        => Range("slider", name, min, max, start, unit, log, step);

    /// <summary>An on-off switch: <c>v.On(s)</c> reads it.</summary>
    public static PanelControl Switch(string name, bool start = false)
        => Set(new PanelControl("switch", name, start ? 1 : 0, start ? 1 : 0, 0, 1, false, null, null, 1));

    /// <summary>One of several words, the first one at the start: <c>v.Option(c)</c> reads it.</summary>
    public static PanelControl Choice(string name, params string[] options)
        => options.Length is >= 2 and <= 8
            ? Set(new PanelControl("choice", name, 0, 0, 0, options.Length - 1, false, null, options, 1))
            : throw new PlainMessageException("A choice takes two to eight options.");

    /// <summary>
    /// The values of an enumeration to choose from, shown as words: <c>var p = Choice&lt;SchedulingPolicy&gt;("policy");</c>;
    /// <c>v.Chosen&lt;SchedulingPolicy&gt;(p)</c> reads the value.
    /// </summary>
    public static PanelControl Choice<T>(string name) where T : struct, Enum
        => Choice(name, [.. Enum.GetNames<T>().Select(Words)]);

    // "RateMonotonic" as "rate monotonic", "D" and "JK" as they are
    private static string Words(string name)
        => Regex.Replace(name, "(?<=[a-z])[A-Z]", m => " " + m.Value.ToLowerInvariant()) is var split && split.Length > 2
            ? char.ToLowerInvariant(split[0]) + split[1..]
            : split;

    /// <summary>
    /// A result that is computed again while the controls move: <c>Live([a, b], v => v[a] * v[b])</c>. The result may be
    /// anything a cell can show.
    /// </summary>
    public static LiveCell Live(PanelControl[] controls, Func<ControlValues, object?> compute) => new(controls, compute);

    /// <summary>A live result with one control.</summary>
    public static LiveCell Live(PanelControl control, Func<ControlValues, object?> compute) => new([control], compute);

    /// <summary>A live result whose controls are those it reads, in the order it reads them: <c>Live(v => v[a] * v[b])</c>.</summary>
    public static LiveCell Live(Func<ControlValues, object?> compute) => new([], compute);

    /// <summary>A rack whose controls are those its stages read: <c>Rack(wav, v => [Gain(v[g])])</c>.</summary>
    public static LiveCell Rack(AudioBuffer<double> source, Func<ControlValues, RackStage[]> chain,
        [CallerArgumentExpression(nameof(source))] string name = "")
        => Rack(source, [], chain, name);

    /// <summary>A rack behind an earlier one, with the controls its stages read.</summary>
    public static LiveCell Rack(LiveCell source, Func<ControlValues, RackStage[]> chain) => Rack(source, [], chain);

    /// <summary>
    /// Plays a sound in a loop through filters that follow the controls:
    /// <c>Rack(wav, [f], v => [EqualizerBand.LowPass(v.Exact(f))])</c>. The library computes the coefficients, the page runs
    /// them.
    /// </summary>
    public static LiveCell Rack(AudioBuffer<double> source, PanelControl[] controls, Func<ControlValues, RackStage[]> chain,
        [CallerArgumentExpression(nameof(source))] string name = "")
    {
        ArgumentNullException.ThrowIfNull(chain);
        var clip = Sound.Clip("source", source);
        var rate = source.SampleRate.IsInteger && source.SampleRate <= Sound.PlayRate ? (int)source.SampleRate.Numerator : Sound.PlayRate;
        var signal = clip.Notes.Count == 0 ? source : source.Slice(0, (int)Math.Min(source.Frames, (double)(source.SampleRate * Sound.PlaySeconds).ToDouble()));
        if (signal.SampleRate != rate) signal = signal.Resample(rate);
        return LastRack = new LiveCell(controls, v => chain(v))
        {
            Signal = [.. Enumerable.Range(0, Math.Min(signal.Channels, 2)).Select(c => signal[c].ToArray())],
            Source = new RackSource(clip.Wav, rate, [.. clip.Notes.Where(n => n.StartsWith("Cut", StringComparison.Ordinal) || n.StartsWith("Resampled", StringComparison.Ordinal))],
                Regex.IsMatch(name, @"^[A-Za-z_]\w{0,30}$") ? name : "source", NextRackId()),
        };
    }

    /// <summary>A rack with one control.</summary>
    public static LiveCell Rack(AudioBuffer<double> source, PanelControl control, Func<ControlValues, RackStage[]> chain,
        [CallerArgumentExpression(nameof(source))] string name = "")
        => Rack(source, [control], chain, name);

    /// <summary>
    /// A rack behind an earlier one: it plays the source of <paramref name="source"/> through that rack's stages and then
    /// its own. Turning a control of the earlier rack changes what this one plays, without running it again.
    /// </summary>
    public static LiveCell Rack(LiveCell source, PanelControl[] controls, Func<ControlValues, RackStage[]> chain)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(chain);
        var before = source.Source ?? throw new PlainMessageException("Only a sound or an earlier rack can be played through a rack.");
        source.EnsureComputed();
        var links = new List<RackLink>(before.Links ?? []) { new(before.Id, RackStage.Chain(source.Pieces)) };
        if (links.Count > 8) throw new PlainMessageException("At most nine racks can be chained.");
        return LastRack = new LiveCell(controls, v => chain(v))
        {
            Signal = source.Signal,
            Upstream = source,
            Source = before with { Id = NextRackId(), Links = links },
        };
    }

    /// <summary>A rack with one control behind an earlier one.</summary>
    public static LiveCell Rack(LiveCell source, PanelControl control, Func<ControlValues, RackStage[]> chain)
        => Rack(source, [control], chain);

    /// <summary>
    /// The whole chain of a rack computed by the library, at the current values of its controls and of those of the racks
    /// before it; reverberation and echoes ring out at the end.
    /// </summary>
    public static AudioBuffer<double> Render(LiveCell rack)
    {
        ArgumentNullException.ThrowIfNull(rack);
        var source = rack.Source ?? throw new PlainMessageException("This is not a rack.");
        var channels = RackStage.Render(rack.Chained, rack.Signal);
        return channels.Length == 1 ? AudioBuffer<double>.Mono(source.SampleRate, channels[0])
            : AudioBuffer<double>.Stereo(source.SampleRate, channels[0], channels[1]);
    }

    /// <summary>Spectrogram and levels of the whole chain of a rack: <c>Analyze(eq)</c>.</summary>
    public static Picture Analyze(LiveCell rack) => Analyze(Render(rack));

    /// <summary>A player for the whole chain of a rack, with its WAV file to save.</summary>
    public static Picture Listen(LiveCell rack) => Listen(Render(rack));

    // the racks of a cell are told apart by their number in the cell
    private static string NextRackId() => $"{CellId}#{++RackCount}";

    internal static string CellId { get; set; } = "cell";
    internal static int RackCount { get; set; }
    internal static LiveCell? LastRack { get; set; }

    /// <summary>A rack stage that amplifies by so many decibels.</summary>
    public static RackStage Gain(double decibels) => RackStage.Amplify(decibels);

    /// <summary>A rack stage that adds the sound again, <paramref name="seconds"/> later, fed back into itself.</summary>
    public static RackStage Delay(double seconds, double feedback = 0, double mix = 0.5) => RackStage.Echo(seconds, feedback, mix);

    private static PanelControl Range(string kind, string name, double min, double max, double start, string? unit, bool log, double step)
    {
        if (!(double.IsFinite(min) && double.IsFinite(max) && min < max && start >= min && start <= max))
            throw new PlainMessageException($"The {kind} {name} needs a start value between its ends.");
        if (log && !(min > 0)) throw new PlainMessageException($"The {kind} {name} needs positive ends for a logarithmic scale.");
        if (!(step >= 0) || !double.IsFinite(step)) throw new PlainMessageException($"The {kind} {name} needs a step that is not negative.");
        if (step == 0)
        {
            // a round step of at most a 500th of the range
            double raw = (max - min) / 500, size = Math.Pow(10, Math.Floor(Math.Log10(raw)));
            step = raw / size >= 5 ? 5 * size : raw / size >= 2 ? 2 * size : size;
        }
        return Set(new PanelControl(kind, name, start, start, min, max, log, unit, null, step));
    }

    internal static PanelControl Set(PanelControl control)
        => control.IsField
            ? ControlTexts?.TryGetValue(control.Name, out var typed) == true ? control.Restore(typed) : control
            : ControlStates?.TryGetValue(control.Name, out var value) == true ? control.At(value) : control;

    /// <summary>The states of the number fields of the running cell, by name.</summary>
    internal static IReadOnlyDictionary<string, string>? ControlTexts { get; set; }

    /// <summary>Positions of the controls of the running cell, by name (from the page or a shared link).</summary>
    internal static IReadOnlyDictionary<string, double>? ControlStates { get; set; }

    public static readonly List<(string Name, object? Value)> Captured = [];

    /// <summary>The budget of the cell that is running asynchronously (null outside <see cref="NotebookRunner.RunAsync"/>).</summary>
    public static RunBudget? Budget { get; set; }

    /// <summary>Call inside long loops of a cell: throws when the time budget is used up or Stop was pressed.</summary>
    public static void CheckBudget() => Budget?.ThrowIfStopped();

    /// <summary>Variables inherited from the cells above the running cell.</summary>
    public static IReadOnlyDictionary<string, object?> Scope { get; set; } = new Dictionary<string, object?>();

    /// <summary>Called by the generated prelude of a cell to read an inherited variable; not meant for cell authors.</summary>
    public static object? __Get(string name) => Scope[name];

    /// <summary>Called by the generated code at the end of a cell; not meant for cell authors.</summary>
    public static void __Capture(string name, object? value) => Captured.Add((name, value));
}
