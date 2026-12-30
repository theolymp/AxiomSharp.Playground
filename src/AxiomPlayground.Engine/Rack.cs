using AxiomSharp.Audio;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;

namespace AxiomPlayground.Engine;

/// <summary>
/// The sound a rack plays in a loop: a WAV file (base64) at the rate its stages are designed for, the name of the source
/// and the racks of other cells the sound passes through first.
/// </summary>
public sealed record RackSource(string Wav, int SampleRate, IReadOnlyList<string> Notes, string Name = "source",
    string Id = "", IReadOnlyList<RackLink>? Links = null);

/// <summary>The stages of an earlier cell, as they were when this cell ran; the page follows the cell from then on.</summary>
public sealed record RackLink(string Id, RackChain Chain);

/// <summary>The finished numbers of one stage. The page runs them; it designs nothing.</summary>
public sealed record RackOp(string Kind, string Name, double[] P, double[]? Data = null);

/// <summary>The stages of a rack in the order the sound passes them.</summary>
public sealed record RackChain(IReadOnlyList<RackOp> Stages);

/// <summary>A stage at a sample rate: the numbers for the page and the same processing done by the library.</summary>
internal sealed record RackPiece(RackOp Op, Func<double[][], double[][]> Run, int Latency = 0, bool Linear = false);

/// <summary>
/// One stage of a rack: a <see cref="DigitalFilter"/> up to second order, an <see cref="EqualizerBand"/>, exact
/// <see cref="FilterSections"/>, a gain, a delay or one of the effects of <c>Fx</c>.
/// </summary>
public sealed class RackStage
{
    private const int MaxStages = 16, MaxSections = 24;
    private readonly Func<int, RackPiece> _piece;

    internal RackStage(Func<int, RackPiece> piece) => _piece = piece;

    public static implicit operator RackStage(DigitalFilter filter) => new(_ => Sections("filter", [filter]));
    public static implicit operator RackStage(EqualizerBand band) => new(rate => Sections("equaliser", [band.Digital(rate, 17)]));
    public static implicit operator RackStage(FilterSections exact) => new(_ => Sections("filter",
        [.. exact.Sections.Select((s, i) => new FilterSections(i == 0 ? exact.Gain : AxiomSharp.Core.Expressions.Expression.Constant(1), [s]).ToFilter(17))]));

    private static RackPiece Sections(string name, IReadOnlyList<DigitalFilter> filters)
    {
        var sections = filters.Select(filter =>
        {
            if (filter.Order > 2)
                throw new PlainMessageException($"A filter of order {filter.Order} is not stable enough in one piece: use its sections, for example Butterworth or ChebyshevI.Sections.");
            var c = BiquadCoefficients.From(filter);
            return c.IsStable ? c : throw new PlainMessageException("This filter is unstable and is not played.");
        }).ToArray();
        return new(new RackOp("sos", name, [], [.. sections.SelectMany(c => new[] { c.B0, c.B1, c.B2, c.A1, c.A2 })]),
            channels => [.. channels.Select(x =>
            {
                var y = (double[])x.Clone();
                new BiquadCascade<double>(sections).Process(y);
                return y;
            })], Linear: true);
    }

    internal static RackStage Amplify(double decibels) => double.IsFinite(decibels) && decibels is >= -120 and <= 40
        ? new(_ =>
        {
            double factor = Math.Pow(10, decibels / 20);
            return new(new RackOp("gain", "gain", [factor]), channels => [.. channels.Select(x => x.Select(v => factor * v).ToArray())], Linear: true);
        })
        : throw new PlainMessageException("A gain lies between -120 and 40 dB.");

    internal static RackStage Echo(double seconds, double feedback, double mix)
    {
        if (!(seconds > 0 && seconds <= 2)) throw new PlainMessageException("A delay takes more than 0 and at most 2 seconds.");
        if (!(Math.Abs(feedback) <= 0.999999)) throw new PlainMessageException("The feedback of a delay has to stay between -1 and 1, or it grows forever.");
        if (!(mix is >= 0 and <= 1)) throw new PlainMessageException("The mix of a delay lies between 0 and 1.");
        return new(rate =>
        {
            int samples = (int)Math.Max(1, Math.Round(seconds * rate));
            var piece = RackEffects.Mono(new RackOp("delay", "delay", [samples, feedback, mix]),
                () => new DelayEffect<double>(rate, new Rational(samples, rate), RackEffects.Q(feedback), RackEffects.Q(mix)));
            return piece with { Linear = true };
        });
    }

    /// <summary>The pieces of the stages at a sample rate; the library checks and computes their numbers.</summary>
    internal static IReadOnlyList<RackPiece> Compile(IReadOnlyList<RackStage> stages, int sampleRate)
    {
        ArgumentNullException.ThrowIfNull(stages);
        if (stages.Count > MaxStages) throw new PlainMessageException($"A rack takes at most {MaxStages} stages.");
        var pieces = new List<RackPiece>();
        foreach (var stage in stages)
        {
            if (stage is null) throw new PlainMessageException("A rack stage is missing.");
            try { pieces.Add(stage._piece(sampleRate)); }
            catch (ArgumentException ex) { throw new PlainMessageException(ex.Message); }
        }
        if (pieces.Sum(p => p.Op.Kind == "sos" ? p.Op.Data!.Length / 5 : 0) > MaxSections)
            throw new PlainMessageException($"A rack takes at most {MaxSections} filter sections.");
        return pieces;
    }

    internal static RackChain Chain(IReadOnlyList<RackPiece> pieces) => new([.. pieces.Select(p => p.Op)]);

    /// <summary>The stages applied one after the other, with their tails, as the library renders them.</summary>
    internal static double[][] Render(IReadOnlyList<RackPiece> pieces, double[][] channels)
    {
        foreach (var piece in pieces)
        {
            NotebookHelpers.CheckBudget();
            channels = piece.Run(channels);
        }
        return channels;
    }

    /// <summary>The magnitude of a chain of filters, gains and delays at a frequency in radians per sample.</summary>
    internal static double Magnitude(RackChain chain, double omega)
    {
        System.Numerics.Complex z = System.Numerics.Complex.FromPolarCoordinates(1, -omega), h = 1;
        foreach (var op in chain.Stages)
        {
            if (op.Kind == "gain") h *= op.P[0];
            else if (op.Kind == "sos")
                for (var i = 0; i < op.Data!.Length; i += 5)
                    h *= (op.Data[i] + z * (op.Data[i + 1] + z * op.Data[i + 2])) / (1 + z * (op.Data[i + 3] + z * op.Data[i + 4]));
            else if (op.Kind == "delay")
            {
                var late = System.Numerics.Complex.FromPolarCoordinates(1, -omega * op.P[0]);
                h *= 1 - op.P[2] + op.P[2] * late / (1 - op.P[1] * late);
            }
        }
        return h.Magnitude;
    }

    /// <summary>
    /// What the chain does: the response over frequency where it has one (filters, gains, delays), otherwise the first
    /// half second of the source before and after.
    /// </summary>
    internal static Picture Picture(IReadOnlyList<RackPiece> pieces, double[][] signal, int sampleRate)
        => pieces.All(p => p.Linear) ? Response(Chain(pieces), sampleRate) : Waves(pieces, signal, sampleRate);

    private static Picture Response(RackChain chain, int sampleRate)
    {
        const int columns = 560;
        double from = Math.Log10(20), to = Math.Log10(sampleRate / 2.0);
        double Decibels(double e) => Math.Max(-90, 20 * Math.Log10(Magnitude(chain, 2 * Math.PI * Math.Pow(10, e) / sampleRate)));
        var heights = Enumerable.Range(0, columns + 1).Select(i => Decibels(from + (to - from) * i / columns)).ToArray();
        // the range holds still while a knob moves, so that the curve moves and not the axis
        double low = heights.Min() < -24 ? -60 : -24, high = Math.Max(24, Math.Ceiling(heights.Max() / 12) * 12);
        return new Picture(SvgPlot.Render([new Curve("chain", Decibels)], from, to, height: 260, samples: columns, logX: true,
            yRange: (low, high), title: "response of the chain (dB) over frequency (Hz)"));
    }

    private static Picture Waves(IReadOnlyList<RackPiece> pieces, double[][] signal, int sampleRate)
    {
        const int columns = 280;
        int frames = Math.Min(signal[0].Length, sampleRate / 2);
        double[][] head = [.. signal.Select(c => c.Take(frames).ToArray())];
        var result = Render(pieces, head);
        // the loudest sample of each column, above and below, so that short peaks stay visible
        Curve Envelope(string name, double[] x, bool upper) => new(name, seconds =>
        {
            int first = Math.Clamp((int)(seconds * sampleRate), 0, frames - 1), count = Math.Max(1, frames / columns);
            var part = x.Skip(first).Take(count);
            return upper ? part.DefaultIfEmpty().Max() : part.DefaultIfEmpty().Min();
        });
        // the whole height: a range without outliers would cut off the peaks that a compressor or limiter is about
        double peak = head[0].Concat(result[0]).Where(double.IsFinite).Select(Math.Abs).DefaultIfEmpty().Max();
        peak = peak > 0 ? 1.05 * peak : 1;
        return new Picture(SvgPlot.Render(
            [Envelope("source", head[0], true), Envelope("result", result[0], true), Envelope("source (lower)", head[0], false), Envelope("result (lower)", result[0], false)],
            0, (double)frames / sampleRate, height: 260, samples: columns, yRange: (-peak, peak), title: "source and result over time (s)"));
    }
}
