using System.Numerics;
using AxiomSharp.Audio;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;

namespace AxiomPlayground.Engine;

public static partial class NotebookHelpers
{
    /// <summary>
    /// The effects of a rack, each with a small preset: <c>Rack(piano, gain, v => [Fx.Chorus(), Fx.Reverb(1.5)])</c>.
    /// Times are in seconds, rates in hertz and levels in decibels unless said otherwise.
    /// </summary>
    public static class Fx
    {
        /// <summary>The volume swings between 1 and 1 - <paramref name="depth"/>.</summary>
        public static RackStage Tremolo(double rate = 5, double depth = 0.6, bool triangle = false)
            => RackEffects.Tremolo(rate, depth, triangle);

        /// <summary>Places the sound between left (-1) and right (1) at equal power.</summary>
        public static RackStage Pan(double position = -0.5) => RackEffects.Pan(position);

        /// <summary>Stereo width: 0 is mono, 1 unchanged, above 1 wider.</summary>
        public static RackStage Width(double width = 1.5) => RackEffects.Width(width);

        /// <summary>Amplifies by <paramref name="drive"/> and cuts off at <paramref name="level"/> (full scale is 1).</summary>
        public static RackStage HardClip(double level = 0.3, double drive = 2, int oversampling = 4)
            => RackEffects.Drive(ShaperKind.HardClip, level, drive, oversampling, []);

        /// <summary>Amplifies and bends the peaks with x - x^3/3.</summary>
        public static RackStage SoftClip(double drive = 4, int oversampling = 4)
            => RackEffects.Drive(ShaperKind.SoftClip, 1, drive, oversampling, []);

        /// <summary>A polynomial as the curve of the distortion; the coefficients start with the constant one.</summary>
        public static RackStage Polynomial(double[] coefficients, double drive = 1, int oversampling = 4)
            => RackEffects.Drive(ShaperKind.Polynomial, 1, drive, oversampling, coefficients);

        /// <summary>Fewer bits and every <paramref name="reduction"/>-th sample only.</summary>
        public static RackStage Crush(double bits = 8, double reduction = 4, bool dither = false, bool shaping = false, bool antiAlias = false)
            => RackEffects.Crush(bits, reduction, dither, shaping, antiAlias);

        /// <summary>
        /// A room in stereo: low tones fall by 60 dB in <paramref name="seconds"/>, the highest ones in
        /// <paramref name="highSeconds"/> (a third of it unless said otherwise); <paramref name="mix"/> is the share of the room.
        /// </summary>
        public static RackStage Reverb(double seconds = 1.2, double mix = 0.25, double? highSeconds = null, double preDelay = 0.01)
            => RackEffects.Room(seconds, mix, highSeconds, preDelay);

        /// <summary>
        /// The bare mathematics of a reverberator, one per channel and without damping: eight feedback delays that fall by
        /// 60 dB in <paramref name="seconds"/>, their lengths in samples free to choose.
        /// </summary>
        public static RackStage DelayNetwork(double seconds = 1.2, double mix = 0.25, int[]? delays = null)
            => RackEffects.DelayNetwork(seconds, mix, delays);

        /// <summary>Three voices around 20 ms, mixed with the input.</summary>
        public static RackStage Chorus(double rate = 1, double mix = 0.5, double sweep = 0.003)
            => RackEffects.Modulated("chorus", 0.02, sweep, rate, mix, 0, 3, LfoShape.Sine);

        /// <summary>Pitch wobble: only the moving delay.</summary>
        public static RackStage Vibrato(double rate = 5, double sweep = 0.002)
            => RackEffects.Modulated("vibrato", 0.005, sweep, rate, 1, 0, 1, LfoShape.Sine);

        /// <summary>A short delay with feedback: a comb whose notches move.</summary>
        public static RackStage Flanger(double rate = 0.3, double feedback = 0.5)
            => RackEffects.Modulated("flanger", 0.003, 0.002, rate, 0.5, feedback, 1, LfoShape.Triangle);

        /// <summary>Echoes that jump between left and right.</summary>
        public static RackStage PingPong(double seconds = 0.3, double feedback = 0.45, double mix = 0.4)
            => RackEffects.PingPong(seconds, feedback, mix);

        /// <summary>Above the threshold, <paramref name="ratio"/> dB more at the input give 1 dB more at the output.</summary>
        public static RackStage Compressor(double threshold = -18, double ratio = 4, double knee = 6, double makeup = 0,
            double attack = 0.005, double release = 0.1)
            => RackEffects.Compressor(threshold, ratio, knee, makeup, attack, release);

        /// <summary>Nothing passes above the ceiling; the gain falls before a peak arrives.</summary>
        public static RackStage Limiter(double ceiling = -1, double lookAhead = 0.002, double release = 0.05)
            => RackEffects.Limiter(ceiling, lookAhead, release);
    }
}

/// <summary>The stages behind <c>Fx</c>: the numbers of each effect and the library effect that does the same.</summary>
internal static class RackEffects
{
    internal static Rational Q(double value) => double.IsFinite(value) && Math.Abs(value) < 1e9
        ? new Rational((BigInteger)Math.Round(value * 1e9), 1_000_000_000)
        : throw new PlainMessageException("An effect needs finite numbers.");

    // an effect with one channel runs once per channel
    internal static RackPiece Mono(RackOp op, Func<AudioEffect<double>> make)
    {
        var first = make(); // the library checks the settings when the stage is built
        return new(op, channels => [.. channels.Select(c => make().Render(c))], first.Latency);
    }

    // an effect on both channels at once; a mono signal is doubled for it
    private static RackPiece Both(RackOp op, Func<AudioEffect<double>> make)
    {
        var first = make();
        return new(op, channels =>
        {
            var (left, right) = (channels[0], channels[^1]);
            var interleaved = new double[2 * left.Length];
            for (int i = 0; i < left.Length; i++) (interleaved[2 * i], interleaved[2 * i + 1]) = (left[i], right[i]);
            return Split(make().Render(interleaved));
        }, first.Latency);
    }

    private static double[][] Split(double[] interleaved)
    {
        double[] left = new double[interleaved.Length / 2], right = new double[interleaved.Length / 2];
        for (int i = 0; i < left.Length; i++) (left[i], right[i]) = (interleaved[2 * i], interleaved[2 * i + 1]);
        return [left, right];
    }

    // the step of the library's oscillator, a fraction of a turn in 64 bits, as two halves
    private static (double High, double Low) Step(double rate, int sampleRate)
    {
        var step = Rational.Floor(Q(rate) / sampleRate * Rational.Pow(2, 64) + new Rational(1, 2)).Numerator;
        return ((double)(step >> 32), (double)(step & uint.MaxValue));
    }

    internal static RackStage Tremolo(double rate, double depth, bool triangle) => new(fs =>
    {
        var shape = triangle ? LfoShape.Triangle : LfoShape.Sine;
        AudioEffect<double> Make() => new Tremolo<double>(fs, Q(rate), Q(depth), shape);
        Make();
        var (high, low) = Step(rate, fs);
        return Mono(new RackOp("tremolo", "tremolo", [high, low, Q(depth).ToDouble(), triangle ? 1 : 0]), Make);
    });

    internal static RackStage Pan(double position) => new(fs =>
    {
        AudioEffect<double> Make() => new Panner<double>(fs, Q(position));
        Make();
        return new RackPiece(new RackOp("pan", "panner", [Q(position).ToDouble()]), channels =>
            Split(Make().Render(channels.Length == 1 ? channels[0] : [.. channels[0].Zip(channels[1], (l, r) => (l + r) / 2)])));
    });

    internal static RackStage Width(double width) => new(fs =>
        Both(new RackOp("width", "width", [Q(width).ToDouble()]), () => new StereoWidth<double>(fs, Q(width))));

    internal static RackStage PingPong(double seconds, double feedback, double mix) => new(fs =>
    {
        if (!(seconds > 0 && seconds <= 2)) throw new PlainMessageException("A delay takes more than 0 and at most 2 seconds.");
        int samples = (int)Math.Max(1, Math.Round(seconds * fs));
        return Both(new RackOp("pingpong", "ping-pong", [samples, Q(feedback).ToDouble(), Q(mix).ToDouble()]),
            () => new PingPongDelay<double>(fs, new Rational(samples, fs), Q(feedback), Q(mix)));
    });

    internal static RackStage Drive(ShaperKind kind, double level, double gain, int oversampling, double[] coefficients) => new(fs =>
    {
        ArgumentNullException.ThrowIfNull(coefficients);
        AudioEffect<double> Make() => kind switch
        {
            ShaperKind.HardClip => Drive<double>.HardClip(fs, Q(level), Q(gain), oversampling),
            ShaperKind.SoftClip => Drive<double>.SoftClip(fs, Q(gain), oversampling),
            _ => Drive<double>.Polynomial(fs, coefficients.Select(Q).ToArray(), Q(gain), oversampling),
        };
        Make();
        double[] c = kind == ShaperKind.SoftClip ? [0, 1, 0, -1.0 / 3] : [.. coefficients.Select(v => Q(v).ToDouble())];
        return Mono(new RackOp("drive", "drive", [(int)kind, Q(gain).ToDouble(), Q(level).ToDouble(), oversampling], c), Make);
    });

    internal static RackStage Crush(double bits, double reduction, bool dither, bool shaping, bool antiAlias) => new(fs =>
    {
        // two decimals keep the pattern of held samples short
        var every = new Rational((BigInteger)Math.Round(Q(reduction).ToDouble() * 100), 100);
        Rational[] feedback = shaping ? [Rational.One] : [];
        var kind = dither ? DitherKind.Triangular : DitherKind.None;
        AudioEffect<double> Make() => new Bitcrusher<double>(fs, Q(bits), every, kind, 1, feedback, antiAlias);
        Make();
        double half = Math.Pow(2, Q(bits).ToDouble() - 1);
        double[] filter = [];
        if (antiAlias && every > 1)
        {
            var s = BiquadCoefficients.From(Butterworth.LowPassAt(2, new Rational(9, 20) / every));
            filter = [s.B0, s.B1, s.B2, s.A1, s.A2];
        }
        return Mono(new RackOp("crush", "bitcrusher",
            [1 / half, Math.Floor(half), (double)every.Numerator, (double)every.Denominator, (int)kind, shaping ? 1 : 0], filter), Make);
    });

    // one network for the mean of both channels; each channel keeps its own dry sound
    internal static RackStage Room(double seconds, double mix, double? highSeconds, double preDelay) => new(fs =>
    {
        var (decay, high, before, wet) = (Q(seconds), highSeconds is { } h ? Q(h) : Q(seconds) / 3, Q(preDelay), Q(mix));
        RoomReverb<double> Make() => new(fs, decay, high, before);
        var room = Make();
        room.Mix(wet); // the library checks the share
        // the loop filter of each line, b = g (1 - p) and the pole p, computed as the library does
        double[] b = new double[room.Delays.Count], p = new double[room.Delays.Count];
        for (int i = 0; i < b.Length; i++)
        {
            var (low, top) = (-3 * new Rational(room.Delays[i]) / (fs * decay), -3 * new Rational(room.Delays[i]) / (fs * high));
            double ratio = Math.Pow(10, (top - low).ToDouble());
            p[i] = (1 - ratio) / (1 + ratio);
            b[i] = Math.Pow(10, low.ToDouble()) * (1 - p[i]);
        }
        var frames = (double)Rational.Floor(before * fs + new Rational(1, 2)).Numerator;
        var op = new RackOp("room", "reverb", [wet.ToDouble(), frames],
            [.. room.Delays.Select(d => (double)d), .. room.AllPassDelays.Select(d => (double)d), .. b, .. p]);
        double share = wet.ToDouble();
        return new RackPiece(op, channels =>
        {
            var (left, right) = (channels[0], channels[^1]);
            var sound = Make().Render(channels.Length == 1 ? left : [.. left.Zip(right, (l, r) => (l + r) / 2)]);
            double[][] result = [new double[sound.Length / 2], new double[sound.Length / 2]];
            for (int c = 0; c < 2; c++)
            {
                var dry = c == 0 ? left : right;
                for (int i = 0; i < result[c].Length; i++)
                    result[c][i] = (1 - share) * (i < dry.Length ? dry[i] : 0) + share * sound[2 * i + c];
            }
            return result;
        });
    });

    internal static RackStage DelayNetwork(double seconds, double mix, int[]? delays) => new(fs =>
    {
        var room = new FdnReverb<double>(fs, Q(seconds), delays);
        var wet = Q(mix);
        AudioEffect<double> Make() => new FdnReverb<double>(fs, Q(seconds), delays).Mix(wet);
        Make();
        var gains = room.Delays.Select((d, _) => Math.Pow(10, (-3 * new Rational(d) / (fs * Q(seconds))).ToDouble()));
        return Mono(new RackOp("reverb", "reverb", [wet.ToDouble(), room.Delays.Count],
            [.. room.Delays.Select(d => (double)d), .. gains]), Make);
    });

    internal static RackStage Modulated(string name, double delay, double sweep, double rate, double mix, double feedback,
        int voices, LfoShape shape) => new(fs =>
    {
        AudioEffect<double> Make() => new ModulatedDelay<double>(fs, Q(delay), Q(sweep), Q(rate), Q(mix), Q(feedback), voices, shape);
        Make();
        var (high, low) = Step(rate, fs);
        return Mono(new RackOp("modulated", name,
            [(Q(delay) * fs).ToDouble(), (Q(sweep) * fs).ToDouble(), high, low, voices, Q(feedback).ToDouble(), Q(mix).ToDouble(),
                shape == LfoShape.Triangle ? 1 : 0]), Make);
    });

    internal static RackStage Compressor(double threshold, double ratio, double knee, double makeup, double attack, double release) => new(fs =>
    {
        var curve = DynamicsCurve.Compressor(Q(threshold), Q(ratio), Q(knee), Q(makeup));
        AudioEffect<double> Make(int channels) => new DynamicsProcessor<double>(fs, curve, Q(attack), Q(release), channels);
        Make(1);
        double Alpha(double seconds) => seconds == 0 ? 0 : Math.Exp(-1 / (Q(seconds).ToDouble() * fs));
        var op = new RackOp("compressor", "compressor",
            [Q(threshold).ToDouble(), Q(ratio).ToDouble(), Q(knee).ToDouble(), Q(makeup).ToDouble(), Alpha(attack), Alpha(release)]);
        // both channels get the gain of the louder one, so that the picture does not wander
        return new RackPiece(op, channels => channels.Length == 1 ? [Make(1).Render(channels[0])] : Both(op, () => Make(2)).Run(channels));
    });

    internal static RackStage Limiter(double ceiling, double lookAhead, double release) => new(fs =>
    {
        AudioEffect<double> Make(int channels) => new LookAheadLimiter<double>(fs, Q(ceiling), Q(lookAhead), Q(release), channels);
        var one = Make(1);
        var op = new RackOp("limiter", "limiter",
            [one.Latency, Math.Pow(10, Q(ceiling).ToDouble() / 20), release == 0 ? 0 : Math.Exp(-1 / (Q(release).ToDouble() * fs))]);
        return new RackPiece(op, channels => channels.Length == 1 ? [Make(1).Render(channels[0])] : Both(op, () => Make(2)).Run(channels), one.Latency);
    });
}
