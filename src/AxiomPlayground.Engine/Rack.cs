using AxiomSharp.Audio;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;

namespace AxiomPlayground.Engine;

/// <summary>The sound a rack plays in a loop: a WAV file (base64) at the rate its filters are designed for.</summary>
public sealed record RackSource(string Wav, int SampleRate, IReadOnlyList<string> Notes);

/// <summary>
/// The finished coefficients of a chain: second-order sections <c>[b0, b1, b2, a1, a2]</c> in cascade, one overall factor
/// and delays <c>[samples, feedback, mix]</c>. The page runs these numbers; it designs nothing.
/// </summary>
public sealed record RackChain(IReadOnlyList<double[]> Sections, double Gain, IReadOnlyList<double[]> Delays);

/// <summary>
/// One stage of a rack: a <see cref="DigitalFilter"/> up to second order, an <see cref="EqualizerBand"/>, exact
/// <see cref="FilterSections"/>, a gain or a delay.
/// </summary>
public sealed class RackStage
{
    private readonly object _stage;

    private RackStage(object stage) => _stage = stage;

    public static implicit operator RackStage(DigitalFilter filter) => new(filter);
    public static implicit operator RackStage(EqualizerBand band) => new(band);
    public static implicit operator RackStage(FilterSections sections) => new(sections);

    internal static RackStage Amplify(double decibels) => double.IsFinite(decibels) && decibels is >= -120 and <= 40
        ? new(new GainValue(Math.Pow(10, decibels / 20)))
        : throw new PlainMessageException("A gain lies between -120 and 40 dB.");

    internal static RackStage Echo(double seconds, double feedback, double mix)
    {
        if (!(seconds > 0 && seconds <= 2)) throw new PlainMessageException("A delay takes more than 0 and at most 2 seconds.");
        if (!(Math.Abs(feedback) < 1)) throw new PlainMessageException("The feedback of a delay has to stay between -1 and 1, or it grows forever.");
        if (!(mix is >= 0 and <= 1)) throw new PlainMessageException("The mix of a delay lies between 0 and 1.");
        return new(new EchoValue(seconds, feedback, mix));
    }

    private sealed record GainValue(double Factor);
    private sealed record EchoValue(double Seconds, double Feedback, double Mix);

    /// <summary>The coefficients of the stages at a sample rate, computed by the library.</summary>
    internal static RackChain Chain(IReadOnlyList<RackStage> stages, int sampleRate)
    {
        ArgumentNullException.ThrowIfNull(stages);
        var sections = new List<double[]>();
        var delays = new List<double[]>();
        double gain = 1;
        void Add(DigitalFilter filter)
        {
            if (filter.Order > 2)
                throw new PlainMessageException($"A filter of order {filter.Order} is not stable enough in one piece: use its sections, for example Butterworth or ChebyshevI.Sections.");
            var c = BiquadCoefficients.From(filter);
            if (!c.IsStable) throw new PlainMessageException("This filter is unstable and is not played.");
            sections.Add([c.B0, c.B1, c.B2, c.A1, c.A2]);
        }
        foreach (var stage in stages)
        {
            switch (stage?._stage)
            {
                case DigitalFilter filter: Add(filter); break;
                case EqualizerBand band: Add(band.Digital(sampleRate, 17)); break;
                case FilterSections exact:
                    for (int i = 0; i < exact.Sections.Count; i++)
                        Add(new FilterSections(i == 0 ? exact.Gain : AxiomSharp.Core.Expressions.Expression.Constant(1), [exact.Sections[i]]).ToFilter(17));
                    break;
                case GainValue g: gain *= g.Factor; break;
                case EchoValue echo:
                    delays.Add([Math.Max(1, Math.Round(echo.Seconds * sampleRate)), echo.Feedback, echo.Mix]);
                    break;
                default: throw new PlainMessageException("A rack stage is missing.");
            }
            if (sections.Count > 24 || delays.Count > 2) throw new PlainMessageException("A rack takes at most 24 sections and 2 delays.");
        }
        return new RackChain(sections, gain, delays);
    }

    /// <summary>The magnitude of a chain at a frequency in radians per sample.</summary>
    internal static double Magnitude(RackChain chain, double omega)
    {
        System.Numerics.Complex z = System.Numerics.Complex.FromPolarCoordinates(1, -omega), h = chain.Gain;
        foreach (var s in chain.Sections) h *= (s[0] + z * (s[1] + z * s[2])) / (1 + z * (s[3] + z * s[4]));
        foreach (var d in chain.Delays)
        {
            var late = System.Numerics.Complex.FromPolarCoordinates(1, -omega * d[0]);
            h *= 1 - d[2] + d[2] * late / (1 - d[1] * late);
        }
        return h.Magnitude;
    }

    /// <summary>The response of the whole chain over frequency.</summary>
    internal static Picture Picture(RackChain chain, int sampleRate)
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
}
