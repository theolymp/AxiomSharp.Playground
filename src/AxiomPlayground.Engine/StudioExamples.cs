namespace AxiomPlayground.Engine;

/// <summary>One card per effect, chains over several cells and the notebooks of the audio studio.</summary>
internal static class StudioExamples
{
    private const string Effects = "Sound effects", Studio = "Audio studio";
    private const string Next = "\n" + Example.NextCell + "\n";

    private static Example Effect(string title, string description, string file, string controls, string stages, string listen)
        => new(title, description, "nb",
            $"// {listen}\n// press Play, then turn the knobs\n{controls}\nRack({file}, [{Names(controls)}], v => [{stages}])",
            Effects, Drawn: true, File: file);

    // the variables the control lines declare
    private static string Names(string controls)
        => string.Join(", ", controls.Split('\n').Select(line => line.Split(' ')[1]));

    private static Example Notebook(string group, string title, string description, string? file, bool drawn, params string[] cells)
        => new(title, description, "nb", string.Join(Next, cells), group, drawn, file);

    public static IReadOnlyList<Example> All { get; } =
    [
        Effect("Echo", "A delay with feedback: each repeat comes back quieter.", "drum",
            """
            var time = Knob("time", 0.05, 0.8, 0.3, unit: "s");
            var again = Knob("feedback", 0, 0.9, 0.45);
            """, "Delay(v[time], v[again], 0.4)", "listen for the strokes coming back between the played ones"),
        Effect("Ping-pong echo", "Echoes that jump from one side to the other.", "drum",
            """
            var time = Knob("time", 0.05, 0.8, 0.28, unit: "s");
            var again = Knob("feedback", 0, 0.9, 0.55);
            """, "Fx.PingPong(v[time], v[again], 0.45)", "with headphones the repeats travel left, right, left"),
        Effect("Tremolo", "The volume swings up and down at a steady rate.", "piano",
            """
            var rate = Knob("rate", 0.5, 20, 5, unit: "Hz", log: true);
            var depth = Knob("depth", 0, 1, 0.7);
            """, "Fx.Tremolo(v[rate], v[depth])", "above about 15 Hz the swinging turns into roughness"),
        Effect("Panner", "Place a mono recording between the two loudspeakers at equal power.", "voice",
            """
            var position = Knob("position", -1, 1, -0.6);
            """, "Fx.Pan(v[position])", "the voice moves, but never gets quieter in the middle"),
        Effect("Stereo width", "Ping-pong echoes, then more or less difference between left and right.", "drum",
            """
            var width = Knob("width", 0, 3, 1.8);
            """, "Fx.PingPong(0.22, 0.4, 0.5), Fx.Width(v[width])", "at 0 the echoes sit in the middle, above 1 they spread out"),
        Effect("Hard clipping", "Everything above the level is cut off flat.", "piano",
            """
            var drive = Knob("drive", 1, 20, 6);
            var level = Knob("level", 0.05, 1, 0.3);
            """, "Fx.HardClip(v[level], v[drive]), Gain(-3)", "quiet notes stay clean, loud ones turn harsh"),
        Effect("Soft clipping", "The peaks are bent round instead of cut off.", "piano",
            """
            var drive = Knob("drive", 1, 20, 5, log: true);
            """, "Fx.SoftClip(v[drive]), Gain(-6)", "a warmer distortion than hard clipping, growing with the drive"),
        Effect("Polynomial waveshaper", "A curve x + a x^2 adds the second harmonic.", "bell",
            """
            var amount = Knob("a", 0, 1, 0.6);
            """, "Fx.Polynomial([0, 1, v[amount]]), Gain(-4)", "new tones an octave above the ones of the bell"),
        Effect("Reverb", "A room made of eight delay lines that feed each other.", "drum",
            """
            var seconds = Knob("decay", 0.2, 5, 1.6, unit: "s", log: true);
            var mix = Knob("mix", 0, 1, 0.3);
            """, "Fx.Reverb(v[seconds], v[mix])", "the tail after each stroke: how long it takes to fade"),
        Effect("Chorus", "Three slightly moving copies make one player sound like several.", "piano",
            """
            var rate = Knob("rate", 0.1, 5, 0.9, unit: "Hz", log: true);
            var mix = Knob("mix", 0, 1, 0.5);
            """, "Fx.Chorus(v[rate], v[mix])", "a shimmer on the held notes"),
        Effect("Vibrato", "A moving delay alone bends the pitch up and down.", "voice",
            """
            var rate = Knob("rate", 0.5, 12, 5, unit: "Hz");
            var sweep = Knob("sweep", 0.0002, 0.004, 0.002, unit: "s");
            """, "Fx.Vibrato(v[rate], v[sweep])", "the voice wavers; a larger sweep bends further"),
        Effect("Flanger", "A very short moving delay with feedback: notches that sweep through the sound.", "drum",
            """
            var rate = Knob("rate", 0.05, 3, 0.3, unit: "Hz", log: true);
            var again = Knob("feedback", 0, 0.9, 0.7);
            """, "Fx.Flanger(v[rate], v[again])", "the jet-like sweep; more feedback makes it ring"),
        Effect("Compressor on drums", "Loud strokes are turned down, so that the quiet ones come forward.", "drum",
            """
            var threshold = Knob("threshold", -40, 0, -24, unit: "dB");
            var makeup = Knob("makeup", 0, 18, 8, unit: "dB");
            """, "Fx.Compressor(v[threshold], 6, 6, v[makeup])", "lower the threshold and the loop gets denser"),
        Effect("Limiter", "Turn the piano up as far as you like: nothing passes the ceiling.", "piano",
            """
            var push = Knob("push", 0, 24, 12, unit: "dB");
            var ceiling = Knob("ceiling", -24, 0, -3, unit: "dB");
            """, "Gain(v[push]), Fx.Limiter(v[ceiling])", "louder, yet without the crackle of clipping"),

        Notebook(Effects, "A voice on an old radio", "Band limit, then distortion, over two cells: cell 2 plays what cell 1 sends it.", "voice", true,
            """
            // cell 1: keep only the middle of the voice
            var low = Knob("from", 100, 1500, 500, unit: "Hz", log: true);
            var band = Rack(voice, low, v => [EqualizerBand.HighPass(v.Exact(low)), EqualizerBand.LowPass(3000)]);
            """,
            """
            // cell 2: plays cell 1, then clips and adds hiss-like grain; switch single stages off in the row
            var grit = Knob("drive", 1, 20, 6);
            Rack(band, grit, v => [Fx.SoftClip(v[grit]), Fx.Crush(9, 3), Gain(-6)])
            """),
        Notebook(Effects, "Drum bus", "Compressor, room and limiter in three cells that play through each other.", "drum", true,
            """
            // cell 1: even out the strokes
            var threshold = Knob("threshold", -40, 0, -22, unit: "dB");
            var tight = Rack(drum, threshold, v => [Fx.Compressor(v[threshold], 4, 6, 6, 0.01, 0.1)]);
            """,
            """
            // cell 2: a small room around them
            var mix = Knob("room", 0, 1, 0.2);
            var room = Rack(tight, mix, v => [Fx.Reverb(0.7, v[mix])]);
            """,
            """
            // cell 3: the last guard against full scale
            var ceiling = Knob("ceiling", -18, 0, -1, unit: "dB");
            Rack(room, ceiling, v => [Fx.Limiter(v[ceiling])])
            """),
        Notebook(Effects, "Wide and far", "Chorus, echo and width on the piano, one cell each.", "piano", true,
            """
            var rate = Knob("chorus rate", 0.1, 5, 0.8, unit: "Hz", log: true);
            var choir = Rack(piano, rate, v => [Fx.Chorus(v[rate])]);
            """,
            """
            var time = Knob("echo", 0.05, 0.8, 0.33, unit: "s");
            var far = Rack(choir, time, v => [Fx.PingPong(v[time], 0.4, 0.35)]);
            """,
            """
            // listen: the echoes stand beside the player; turn the knobs of any cell while this one plays
            var width = Knob("width", 0, 3, 1.6);
            Rack(far, width, v => [Fx.Width(v[width]), Gain(-3)])
            """),

        Notebook(Studio, "Studio", "A whole chain over several cells: equaliser, drive, bitcrusher, chorus, delay, reverb, limiter. Play the last rack and use Bypass.", "piano", false,
            """
            // choose the sound here: piano, voice, drum, bird, bell, or the name of a file you added with "Add"
            // its first 4 seconds, so that the export of the whole chain stays quick
            var input = piano.Slice(0, (int)Math.Min(piano.Frames, 4 * (int)piano.SampleRate.Numerator));
            var bass = Knob("bass", -12, 12, 3, unit: "dB");
            var mid = Knob("mid", -12, 12, -2, unit: "dB");
            var treble = Knob("treble", -12, 12, 3, unit: "dB");
            var eq = Rack(input, [bass, mid, treble], v =>
                [EqualizerBand.LowShelf(200, v.Exact(bass)), EqualizerBand.Peaking(1000, v.Exact(mid), 1), EqualizerBand.HighShelf(5000, v.Exact(treble))]);
            """,
            """
            var drive = Knob("drive", 1, 10, 2);
            var bits = Knob("bits", 4, 16, 12, step: 1);
            var tone = Rack(eq, [drive, bits], v => [Fx.SoftClip(v[drive]), Fx.Crush(v[bits], 1), Gain(-3)]);
            """,
            """
            var chorus = Knob("chorus", 0, 1, 0.3);
            var echo = Knob("delay", 0, 1, 0.2);
            var room = Knob("reverb", 0, 1, 0.2);
            var space = Rack(tone, [chorus, echo, room], v => [Fx.Chorus(1, v[chorus]), Delay(0.3, 0.35, v[echo]), Fx.Reverb(1.5, v[room])]);
            """,
            """
            // play this one: it holds the whole chain. Bypass is the dry sound at the same loudness.
            var ceiling = Knob("ceiling", -18, 0, -1, unit: "dB");
            var master = Rack(space, ceiling, v => [Fx.Limiter(v[ceiling])]);
            """,
            """
            // press Run: the whole chain as the library computes it, with its WAV file (takes some seconds)
            Listen(master)
            """,
            """
            // press Run: levels, spectrum and spectrogram of the same
            Analyze(master)
            """),
        Notebook(Studio, "Bitcrusher", "Fewer bits add noise, a lower rate folds high tones back. Listen first, then look at the staircase and the spectrum.", "piano", true,
            """
            // listen: dither turns the gritty error of few bits into an even hiss, shaping pushes that hiss up
            var bits = Knob("bits", 2, 16, 6, step: 1);
            var hold = Knob("rate divided by", 1, 32, 4, step: 1);
            var dither = Switch("dither");
            var shaping = Switch("noise shaping");
            var crushed = Rack(piano, [bits, hold, dither, shaping], v => [Fx.Crush(v[bits], v.Whole(hold), v.On(dither), v.On(shaping))]);
            """,
            """
            // a 1 kHz sine through the same machine: steps in time, mirror tones and noise in the spectrum
            var sine = ToneGenerator.Sine(48000, 9600, 1000, 0.8);
            var b = Knob("bits", 2, 12, 4, step: 1);
            var h = Knob("rate divided by", 1, 16, 6, step: 1);
            var d = Switch("dither");
            var s = Switch("noise shaping");
            Live([b, h, d, s], v =>
            {
                var crusher = new Bitcrusher<double>(48000, v.Whole(b), v.Whole(h), v.On(d) ? DitherKind.Triangular : DitherKind.None, 1,
                    v.On(s) ? [1] : []);
                var y = crusher.Render(sine[0]);
                return Stack(WaveformPlot(48000, ("in", sine[0][..150].ToArray()), ("out", y.Take(150))),
                    SpectrumPlot(("out", AudioBuffer<double>.Mono(48000, y))));
            })
            """),
        Notebook(Studio, "Filter types compared", "Seven basic responses, then four filter families of the same order. Listen for how sharply the treble disappears.", "piano", true,
            """
            // the seven basic types; listen to each on the piano
            var kind = Choice("type", "low pass", "high pass", "band pass", "notch", "shelf", "peak", "all pass");
            EqualizerBand[] types =
            [
                EqualizerBand.LowPass(1000), EqualizerBand.HighPass(1000), EqualizerBand.BandPass(1000, 1), EqualizerBand.Notch(1000, 1),
                EqualizerBand.HighShelf(1000, -12), EqualizerBand.Peaking(1000, 12, 2), EqualizerBand.AllPass(1000, 1),
            ];
            string[] names = ["low pass", "high pass", "band pass", "notch", "shelf", "peak", "all pass"];
            var basic = Rack(piano, kind, v => [types[Array.IndexOf(names, v.Option(kind))]]);
            """,
            """
            ResponsePlot(48000, [.. names.Zip(types, (name, band) => (name, band.Digital(48000, 17)))])
            """,
            """
            // the same order, four families: listen to the edge at 2000 Hz; elliptic is steepest, Butterworth smoothest
            var family = Choice("family", "Butterworth", "Chebyshev I", "Chebyshev II", "elliptic");
            var order = Knob("order", 2, 8, 4, step: 1);
            var edge = new Rational(131652, 1000000);   // tan(pi 2000 / 48000)
            var stop = new Rational(198912, 1000000);   // tan(pi 3000 / 48000)
            RackStage[] Stages(string name, int n)
            {
                if (name == "Chebyshev I") return [ChebyshevI.Sections(n, 1, edge)];
                if (name == "Chebyshev II") return [ChebyshevII.Sections(n, 40, stop)];
                if (name == "elliptic") return [EllipticFilter.Sections(n, 1, 40, edge)];
                // Butterworth: second-order low-passes with the pole qualities of that order
                var stages = Enumerable.Range(1, n / 2)
                    .Select(k => (RackStage)EqualizerBand.LowPass(2000, new Rational((int)Math.Round(1e6 / (2 * Math.Sin((2 * k - 1) * Math.PI / (2 * n)))), 1000000))).ToList();
                if (n % 2 == 1) stages.Add(Butterworth.LowPassAt(1, 1.0 / 24));
                return [.. stages];
            }
            var families = Rack(piano, [family, order], v => Stages(v.Option(family), v.Whole(order)));
            """,
            """
            // magnitude, phase, group delay and step response side by side
            var n = Knob("order", 2, 8, 4, step: 1);
            Live(n, v =>
            {
                int k = v.Whole(n);
                (string Name, DigitalFilter Filter)[] four =
                [
                    ("Butterworth", Butterworth.LowPassAt(k, 1.0 / 24)), ("Chebyshev I", ChebyshevI.LowPassAt(k, 1, 1.0 / 24)),
                    ("Chebyshev II", ChebyshevII.LowPassAt(k, 40, 1.0 / 16)), ("elliptic", EllipticFilter.LowPassAt(1.0, 40, 1.0 / 24, 1.0 / 16)),
                ];
                System.Numerics.Complex At(DigitalFilter f, double hertz)
                {
                    var z = System.Numerics.Complex.FromPolarCoordinates(1, -2 * Math.PI * hertz / 48000);
                    System.Numerics.Complex top = 0, bottom = 0;
                    for (int i = f.Numerator.Degree; i >= 0; i--) top = top * z + f.Numerator[i].ToDouble();
                    for (int i = f.Denominator.Degree; i >= 0; i--) bottom = bottom * z + f.Denominator[i].ToDouble();
                    return top / bottom;
                }
                double Delay(DigitalFilter f, double hertz)
                {
                    var turn = At(f, hertz + 1) / At(f, hertz - 1);
                    return -turn.Phase / (2 * Math.PI * 2 / 48000);
                }
                double[] Step(DigitalFilter f)
                {
                    var y = new double[120];
                    for (int i = 0; i < y.Length; i++)
                    {
                        for (int j = 0; j <= f.Numerator.Degree && j <= i; j++) y[i] += f.Numerator[j].ToDouble();
                        for (int j = 1; j <= f.Denominator.Degree && j <= i; j++) y[i] -= f.Denominator[j].ToDouble() * y[i - j];
                        y[i] /= f.Denominator[0].ToDouble();
                    }
                    return y;
                }
                return Stack(ResponsePlot(48000, four),
                    LinePlot("phase (degrees) over frequency (Hz)", 20, 4000,
                        [.. four.Select(f => (f.Name, (Func<double, double>)(x => At(f.Filter, x).Phase * 180 / Math.PI)))]),
                    LinePlot("group delay (samples) over frequency (Hz)", 20, 4000,
                        [.. four.Select(f => (f.Name, (Func<double, double>)(x => Delay(f.Filter, x))))]),
                    WaveformPlot(48000, [.. four.Select(f => (f.Name, (IEnumerable<double>)Step(f.Filter)))]));
            })
            """),
        Notebook(Studio, "What a compressor does", "The curve, the gain reduction over time, and attack and release on drums.", "drum", true,
            """
            // listen: a slow attack lets each stroke through before the gain falls; a long release holds it down
            var threshold = Knob("threshold", -40, 0, -24, unit: "dB");
            var ratio = Knob("ratio", 1, 20, 4, log: true);
            var attack = Knob("attack", 0.0005, 0.05, 0.005, unit: "s", log: true);
            var release = Knob("release", 0.01, 0.5, 0.1, unit: "s", log: true);
            var squeezed = Rack(drum, [threshold, ratio, attack, release], v =>
                [Fx.Compressor(v[threshold], v[ratio], 6, 6, v[attack], v[release])]);
            """,
            """
            // the curve, and how far the gain is turned down while the loop plays
            var t = Knob("threshold", -40, 0, -24, unit: "dB");
            var r = Knob("ratio", 1, 20, 4, log: true);
            int rate = (int)drum.SampleRate.Numerator;
            var loop = drum.Slice(0, rate);
            Live([t, r], v =>
            {
                var curve = DynamicsCurve.Compressor(v.Exact(t), v.Exact(r), 6);
                var y = new DynamicsProcessor<double>(rate, curve, new Rational(1, 200), new Rational(1, 10)).Render(loop[0]);
                // the loudest sample of every 5 ms, before and after
                int block = rate / 200;
                var turned = Enumerable.Range(0, loop.Frames / block).Select(i =>
                {
                    double before = loop[0].Slice(i * block, block).ToArray().Max(Math.Abs), after = y.Skip(i * block).Take(block).Max(Math.Abs);
                    return before > 0.001 ? 20 * Math.Log10(after / before) : 0;
                }).ToArray();
                return Stack(
                    LinePlot("output (dB) over input (dB)", -48, 0, ("unchanged", a => a),
                        ("compressor", a => curve.Output(new Rational((long)Math.Round(8 * a), 8)).ToDouble())),
                    WaveformPlot(200, ("gain (dB)", turned)));
            })
            """),
        Notebook(Studio, "Aliasing in distortion", "Distortion creates tones above half the sample rate; without oversampling they fold back and move against the sweep.", null, true,
            """
            // a sine that rises from 200 Hz to 12 kHz
            var sweep = ToneGenerator.ExponentialSweep(48000, 144000, 200, 12000);
            var clean = Switch("oversampling");
            // listen: without oversampling, extra tones run downwards while the sweep rises
            var bent = Rack(sweep, clean, v => [Fx.HardClip(0.2, 4, v.On(clean) ? 8 : 1)]);
            """,
            """
            // the same in the spectrogram: the falling lines are the aliases
            var raw = Drive<double>.HardClip(48000, new Rational(1, 5), 4, 1).Render(sweep[0]);
            var better = Drive<double>.HardClip(48000, new Rational(1, 5), 4, 8).Render(sweep[0]);
            Stack(SpectrogramPlot(raw, 48000), SpectrogramPlot(better, 48000))
            """),
    ];
}
