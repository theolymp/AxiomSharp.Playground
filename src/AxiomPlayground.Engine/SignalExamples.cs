namespace AxiomPlayground.Engine;

/// <summary>The gallery examples of the group "Signals and audio".</summary>
internal static class SignalExamples
{
    private const string Group = "Signals, sound and control";

    public static IReadOnlyList<Example> All { get; } =
    [
        new("Spectrum of a chord", "Three sines of a C major chord in equal temperament, found again in the spectrum.", "nb",
            """
            (int Note, string Name)[] notes = [(60, "C4"), (64, "E4"), (67, "G4")];
            var peaks = notes.Select(k => (Frequency: PitchScales.MidiFrequency(k.Note, 440, 20), k.Name)).ToArray();
            var tones = peaks.Select(p => (ToneGenerator.Sine(8192, 4096, p.Frequency), 0.3)).ToArray();
            var chord = AudioBuffer<double>.Mix(tones);
            foreach (var (f, name) in peaks) Console.WriteLine($"{name}: {f.ToDouble():F2} Hz");
            SpectrumPlot(chord, [.. peaks.Select(p => (p.Frequency.ToDouble(), p.Name))])
            """, Group, Drawn: true),
        new("Spectral leakage and windows", "A tone between two bins smears over the whole spectrum; Hann and Blackman windows keep the skirt down.", "nb",
            """
            var tone = ToneGenerator.Sine(8192, 1024, 1004);   // 125.5 periods in the block
            PowerSpectrum With(WindowType window) => SpectralEstimation.Periodogram(tone[0], 8192, window);
            SpectrumPlot(("rectangular", With(WindowType.Rectangular)), ("Hann", With(WindowType.Hann)),
                ("Blackman", With(WindowType.Blackman)))
            """, Group, Drawn: true),
        new("Exact DFT next to the FFT", "Eight samples transformed twice: exactly, with square roots as the result, and in floating point.", "nb",
            """
            var exact = Dft.Exact([2, -1, 3, 5, 0, 4, -2, 1]);
            var fast = Fft.Transform(new double[] { 2, -1, 3, 5, 0, 4, -2, 1 });
            for (int k = 0; k < 8; k++)
                Console.WriteLine($"X[{k}] by FFT: {fast[k].Real:F6} {fast[k].Imaginary:+0.000000;-0.000000}i");
            new Vector([.. exact.Select(value => value.ToExpression())])
            """, Group),
        new("Aliasing", "Sampled 8000 times a second, a 7000 Hz sine gives the same numbers as a 1000 Hz sine turned upside down.", "nb",
            """
            const int fine = 400_000;                                  // stands for continuous time
            double[] Sine(double f) => [.. Enumerable.Range(0, 801).Select(i => Math.Sin(2 * Math.PI * f * i / fine))];
            var high = Sine(7000);
            var held = high.Select((_, i) => high[i / 50 * 50]);    // 8000 samples a second, held
            var low = Sine(1000).Select(v => -v);
            WaveformPlot(fine, ("7000 Hz", high), ("its samples, held", held), ("-1000 Hz", low))
            """, Group, Drawn: true),
        new("Low-pass in time and spectrum", "A Butterworth filter of order 6 removes a 2500 Hz disturbance from a 300 Hz tone.", "nb",
            """
            var input = Enumerable.Range(0, 2048).Select(i =>
                Math.Sin(2 * Math.PI * 300 * i / 8000) + 0.4 * Math.Sin(2 * Math.PI * 2500 * i / 8000)).ToArray();
            var lowPass = Butterworth.LowPassAt(6, new Rational(1, 10));     // cutoff 800 Hz
            var output = lowPass.Apply(input);
            PowerSpectrum Spectrum(double[] x) => SpectralEstimation.Periodogram(x, 8000, WindowType.Hann);
            Stack(WaveformPlot(8000, ("before", input[200..360]), ("after", output[200..360])),
                SpectrumPlot(("before", Spectrum(input)), ("after", Spectrum(output))))
            """, Group, Drawn: true),
        new("Butterworth, Chebyshev and elliptic", "Three low-pass filters of order 4 at 4000 Hz: flat, rippled in the passband, and rippled on both sides but steepest.", "nb",
            """
            var cutoff = new Rational(1, 12);                    // 4000 Hz of 48000
            ResponsePlot(48000,
                ("Butterworth", Butterworth.LowPassAt(4, cutoff)),
                ("Chebyshev I, 1 dB ripple", ChebyshevI.LowPassAt(4, 1, cutoff)),
                ("elliptic, 1 dB and 40 dB", EllipticFilter.LowPassAt(1.0, 40, 1.0 / 12, 1.0 / 8)))
            """, Group, Drawn: true),
        new("Poles, zeros and stability", "A digital filter is stable when all poles lie inside the unit circle; the second recursion has them outside.", "nb",
            """
            var good = EllipticFilter.LowPassAt(1.0, 40, 0.1, 0.15);
            var bad = DigitalFilter.Of([1], [1, -1, new Rational(5, 4)]);    // |pole|^2 = 5/4
            Console.WriteLine($"elliptic low-pass stable: {good.IsStable}");
            Console.WriteLine($"y[n] = x[n] + y[n-1] - 5/4 y[n-2] stable: {bad.IsStable}");
            Stack(PoleZeroPlot(good), PoleZeroPlot(bad))
            """, Group, Drawn: true),
        new("Parametric equaliser", "Two shelves and two bell filters, each alone and all in a row.", "nb",
            """
            EqualizerBand[] bands =
            [
                EqualizerBand.LowShelf(120, 4), EqualizerBand.Peaking(500, -6, 2),
                EqualizerBand.Peaking(3000, 5, 1), EqualizerBand.HighShelf(9000, -3),
            ];
            var all = Equalizer.Digital(bands, 48000, 20);
            Console.WriteLine($"order {all.Order}, stable: {all.IsStable}");
            ResponsePlot(48000, ("low shelf", bands[0].Digital(48000, 20)), ("bell 500 Hz", bands[1].Digital(48000, 20)),
                ("bell 3000 Hz", bands[2].Digital(48000, 20)), ("high shelf", bands[3].Digital(48000, 20)), ("all four", all))
            """, Group, Drawn: true),
        new("Crossover for two loudspeakers", "The two ways of a fourth-order Linkwitz-Riley crossover add up to a flat response.", "nb",
            """
            var crossover = CrossoverNetwork.LinkwitzRiley(4, 2000);
            var (low, high) = crossover.Digital(48000, 20);
            Console.WriteLine($"the sum is an all-pass, proven: {crossover.IsSumAllPass()}");
            ResponsePlot(48000, ("woofer", low), ("tweeter", high), ("sum", low + high))
            """, Group, Drawn: true),
        new("Equaliser desk", "Three bands on noise: turn the knobs while it plays and hear and see the change at once.", "nb",
            """
            var noise = ToneGenerator.PinkNoise(48000, 4 * 48000, 1, 0.25);
            var low = Knob("low", -15, 15, 0, unit: "dB");
            var mid = Knob("mid", -15, 15, 9, unit: "dB");
            var where = Knob("mid frequency", 100, 8000, 1000, unit: "Hz", log: true);
            var high = Knob("high", -15, 15, -6, unit: "dB");
            Rack(noise, [low, mid, where, high], v =>
            [
                EqualizerBand.LowShelf(200, v.Exact(low)),
                EqualizerBand.Peaking(v.Exact(where), v.Exact(mid), 1),
                EqualizerBand.HighShelf(5000, v.Exact(high)),
            ])
            """, Group, Drawn: true),
        new("Filter sweep on a sawtooth", "A resonant low-pass over a sawtooth: the sound of a synthesiser, one knob for the edge and one for the peak.", "nb",
            """
            var saw = ToneGenerator.Sawtooth(48000, 2 * 48000, 110, 0.25);
            var edge = Knob("cut-off", 80, 12000, 900, unit: "Hz", log: true);
            var peak = Knob("resonance", 0.5, 12, 4, log: true);
            var bright = Switch("24 dB per octave");
            Rack(saw, [edge, peak, bright], v =>
            {
                var low = EqualizerBand.LowPass(v.Exact(edge), v.Exact(peak));
                return v.On(bright) ? [low, EqualizerBand.LowPass(v.Exact(edge)), Gain(-9)] : [low, Gain(-9)];
            })
            """, Group, Drawn: true),
        new("Comb filter and echo", "One delay: a few milliseconds colour the sound like a comb, some hundred make an echo.", "nb",
            """
            const int rate = 48000;
            double[] notes = [330, 440, 550, 660];
            var plucks = Enumerable.Range(0, 2 * rate).Select(i =>
            {
                var t = i % (rate / 2) / (double)rate;
                return 0.4 * Math.Exp(-14 * t) * Math.Sin(2 * Math.PI * notes[i / (rate / 2)] * t);
            }).ToArray();
            var time = Knob("delay", 0.5, 500, 2, unit: "ms", log: true);
            var again = Knob("feedback", 0, 0.9, 0.5);
            var mix = Knob("mix", 0, 1, 0.5);
            Rack(AudioBuffer<double>.Mono(rate, plucks), [time, again, mix], v => [Delay(v[time] / 1000, v[again], v[mix])])
            """, Group, Drawn: true),
        new("Low-pass with sliders", "Move the cut-off frequency and the quality factor of an analog second-order low-pass; the curve follows.", "nb",
            """
            var f = Expression.Variable("f0");
            var q = Expression.Variable("Q");
            SliderResponse(EqualizerBand.LowPass(f, q), (f, 1000, 50, 10000), (q, 0.7, 0.3, 8))
            """, Group, Drawn: true),
        new("Peak equaliser with sliders", "One bell of a parametric equaliser: centre frequency, gain and quality factor.", "nb",
            """
            var f = Expression.Variable("f0");
            var gain = Expression.Variable("G");
            var q = Expression.Variable("Q");
            SliderResponse(EqualizerBand.Peaking(f, gain, q), (f, 1000, 50, 10000), (gain, 9, -18, 18), (q, 2, 0.3, 8))
            """, Group, Drawn: true),
        new("Compressor curve", "Threshold -20 dB, ratio 4 to 1 with a soft knee: the exact output level over the input level.", "nb",
            """
            var comp = DynamicsCurve.Compressor(threshold: -20, ratio: 4, knee: 6, makeupGain: 3);
            foreach (var level in new[] { -40, -20, -8, 0 }) Console.WriteLine($"{level} dB in, {comp.Output(level)} dB out");
            LinePlot("output (dB) over input (dB)", -48, 0,
                ("unchanged", x => x), ("compressor", x => comp.Output(new Rational((long)Math.Round(8 * x), 8)).ToDouble()))
            """, Group, Drawn: true),
        new("Gain reduction on a burst", "A loud burst in a quiet signal: the compressor turns it down within milliseconds and lets go more slowly.", "nb",
            """
            var input = Enumerable.Range(0, 2400).Select(i =>
                (i is >= 400 and < 1200 ? 0.8 : 0.08) * (i % 8 < 4 ? 1 : -1)).ToArray();   // 1000 Hz square wave
            var comp = DynamicsCurve.Compressor(threshold: -20, ratio: 4);
            var output = comp.Apply(input, 8000, attack: 0.005, release: 0.05);
            Stack(WaveformPlot(8000, ("input", input), ("output", output)),
                LinePlot("gain (dB) over time (s)", 0, 0.299,
                    ("gain", t => { int i = (int)Math.Round(8000 * t); return 20 * Math.Log10(output[i] / input[i]); })))
            """, Group, Drawn: true),
        new("Quantisation and dither", "A faint sine stored in 8 bits: rounding leaves harmonics, triangular dither turns them into noise.", "nb",
            """
            var sine = ToneGenerator.Sine(8192, 8192, 512, 3.0 / 128);   // three steps high
            PowerSpectrum Stored(Dither? dither)
            {
                var bytes = new byte[sine.Frames];
                var back = new double[sine.Frames];
                SampleConvert.ToUInt8(sine[0], bytes, dither);
                SampleConvert.FromUInt8<double>(bytes, back);
                return SpectralEstimation.Periodogram(back, 8192, WindowType.Hann);
            }
            SpectrumPlot(("rounded", Stored(null)), ("with TPDF dither", Stored(new Dither(DitherKind.Triangular, seed: 7))))
            """, Group, Drawn: true),
        new("Distortion of a clipped sine", "A sine cut off at half its height gains odd harmonics; their sizes and the THD are exact.", "nb",
            """
            var clipped = Distortion.OfClippedSine(new Rational(1, 2));
            Console.WriteLine($"THD relative to the fundamental: {clipped.ThdRelativeToFundamental.Evaluate(10).ToDouble():P2}");
            double Size(int k) => Math.Abs(Distortion.ClippedSineHarmonic(new Rational(1, 2), k).Evaluate(10).ToDouble());
            var first = Size(1);
            StemPlot("harmonic, percent of the fundamental",
                ("harmonics 2 to 13", [.. Enumerable.Range(2, 12).Select(k => ((double)k, 100 * Size(k) / first))]))
            """, Group, Drawn: true),
        new("Comb filter of two loudspeakers", "The same signal from two loudspeakers, one of them half a metre farther away, cancels at regular frequencies.", "nb",
            """
            var delay = RoomAcoustics.Delay(new Rational(1, 2), RoomAcoustics.SpeedOfSound);
            var comb = new CombFilter(delay);
            foreach (var f in comb.NotchFrequencies(2000)) Console.WriteLine($"notch at {f} Hz");
            LogPlot("gain (dB) over frequency (Hz)", 100, 4000,
                ("two loudspeakers", f => Math.Max(-30, 20 * Math.Log10(comb.Magnitude((long)Math.Round(f)).Evaluate(8).ToDouble()))))
            """, Group, Drawn: true),
        new("A and C weighting", "The two curves that sound level meters apply before they add up the energy.", "nb",
            """
            Console.WriteLine($"A weighting at 100 Hz: {Weighting.Gain(FrequencyWeighting.A, 100.0):F1} dB");
            LogPlot("weighting (dB) over frequency (Hz)", 20, 20000,
                ("A", f => Weighting.Gain(FrequencyWeighting.A, f)), ("C", f => Weighting.Gain(FrequencyWeighting.C, f)))
            """, Group, Drawn: true),
        new("Spectrogram of a sweep", "An exponential sweep from 100 Hz to 3500 Hz, seen over time and frequency at once.", "nb",
            """
            SpectrogramPlot(ToneGenerator.ExponentialSweep(8000, 16000, 100, 3500))
            """, Group, Drawn: true),
        new("Room modes", "The resonances of a room of 5 m by 4 m by 2.5 m up to 120 Hz; the first one lies at 34.3 Hz.", "nb",
            """
            var room = new RectangularRoom(5, 4, new Rational(5, 2));
            var modes = room.Modes(120, RoomAcoustics.SpeedOfSound);
            (double, double)[] Kind(IEnumerable<RoomMode> all, int directions) =>
            [
                .. all.Where(m => new[] { m.Nx, m.Ny, m.Nz }.Count(k => k > 0) == directions)
                    .Select(m => (m.Frequency.Evaluate(10).ToDouble(), (double)(4 - directions))),
            ];
            foreach (var m in modes.Take(5)) Console.WriteLine($"({m.Nx}, {m.Ny}, {m.Nz}): {m.Frequency.Evaluate(10).ToDouble():F1} Hz");
            StemPlot("modes (Hz): the taller, the stronger", ("axial", Kind(modes, 1)), ("tangential", Kind(modes, 2)), ("oblique", Kind(modes, 3)))
            """, Group, Drawn: true),
    ];
}
