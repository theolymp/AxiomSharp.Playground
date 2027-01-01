# Audio studio
Effect chains and what their stages do.

## Studio
A whole chain over several cells: equaliser, drive, bitcrusher, chorus, delay, reverb, limiter. Play the last rack and use Bypass.
level: first
kinds: interactive sound
tags: mixing, effect chain
library: SignalProcessing.EqualizerBand
file: piano
expect: plot "frequency (Hz)"

```csharp
// choose the sound here: piano, voice, drum, bird, bell, or the name of a file you added with "Add"
// its first 4 seconds, so that the export of the whole chain stays quick
var input = piano.Slice(0, (int)Math.Min(piano.Frames, 4 * (int)piano.SampleRate.Numerator));
var bass = Knob("bass", -12, 12, 3, unit: "dB");
var mid = Knob("mid", -12, 12, -2, unit: "dB");
var treble = Knob("treble", -12, 12, 3, unit: "dB");
var eq = Rack(input, [bass, mid, treble], v =>
    [EqualizerBand.LowShelf(200, v.Exact(bass)), EqualizerBand.Peaking(1000, v.Exact(mid), 1), EqualizerBand.HighShelf(5000, v.Exact(treble))]);
// --- next cell ---
var drive = Knob("drive", 1, 10, 2);
var bits = Knob("bits", 4, 16, 12, step: 1);
var tone = Rack(eq, [drive, bits], v => [Fx.SoftClip(v[drive]), Fx.Crush(v[bits], 1), Gain(-3)]);
// --- next cell ---
var chorus = Knob("chorus", 0, 1, 0.3);
var echo = Knob("delay", 0, 1, 0.2);
var room = Knob("reverb", 0, 1, 0.2);
var space = Rack(tone, [chorus, echo, room], v => [Fx.Chorus(1, v[chorus]), Delay(0.3, 0.35, v[echo]), Fx.Reverb(1.5, v[room])]);
// --- next cell ---
// play this one: it holds the whole chain. Bypass is the dry sound at the same loudness.
var ceiling = Knob("ceiling", -18, 0, -1, unit: "dB");
var master = Rack(space, ceiling, v => [Fx.Limiter(v[ceiling])]);
// --- next cell ---
// press Run: the whole chain as the library computes it, with its WAV file (takes some seconds)
Listen(master)
// --- next cell ---
// press Run: levels, spectrum and spectrogram of the same
Analyze(master)
```

## Bitcrusher
Fewer bits add noise, a lower rate folds high tones back. Listen first, then look at the staircase and the spectrum.
level: first
kinds: interactive sound plot
tags: bitcrusher, lo-fi, quantisation
library: Audio.ToneGenerator, Audio.Bitcrusher-1, SignalProcessing.DitherKind, Audio.AudioBuffer-1
file: piano
expect: plot "frequency (Hz)"

```csharp
// listen: dither turns the gritty error of few bits into an even hiss, shaping pushes that hiss up
var bits = Knob("bits", 2, 16, 6, step: 1);
var hold = Knob("rate divided by", 1, 32, 4, step: 1);
var dither = Switch("dither");
var shaping = Switch("noise shaping");
var crushed = Rack(piano, [bits, hold, dither, shaping], v => [Fx.Crush(v[bits], v.Whole(hold), v.On(dither), v.On(shaping))]);
// --- next cell ---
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
```

## Filter types compared
Seven basic responses, then four filter families of the same order. Listen for how sharply the treble disappears.
level: further
kinds: interactive sound plot
tags: filter types, low-pass, high-pass
library: SignalProcessing.EqualizerBand, Core.NumberSystems.Rational, SignalProcessing.ChebyshevI, SignalProcessing.ChebyshevII, SignalProcessing.EllipticFilter, SignalProcessing.Butterworth, SignalProcessing.DigitalFilter
file: piano
expect: plot "group delay (samples)"

```csharp
// the seven basic types; listen to each on the piano
var kind = Choice("type", "low pass", "high pass", "band pass", "notch", "shelf", "peak", "all pass");
EqualizerBand[] types =
[
    EqualizerBand.LowPass(1000), EqualizerBand.HighPass(1000), EqualizerBand.BandPass(1000, 1), EqualizerBand.Notch(1000, 1),
    EqualizerBand.HighShelf(1000, -12), EqualizerBand.Peaking(1000, 12, 2), EqualizerBand.AllPass(1000, 1),
];
string[] names = ["low pass", "high pass", "band pass", "notch", "shelf", "peak", "all pass"];
var basic = Rack(piano, kind, v => [types[Array.IndexOf(names, v.Option(kind))]]);
// --- next cell ---
ResponsePlot(48000, [.. names.Zip(types, (name, band) => (name, band.Digital(48000, 17)))])
// --- next cell ---
// the same order, four families: listen to the edge at 2000 Hz; elliptic is steepest, Butterworth smoothest
var family = Choice("family", "Butterworth", "Chebyshev I", "Chebyshev II", "elliptic");
var order = Knob("order", 2, 8, 4, step: 1);
var edge = new Rational(131652, 1000000);   // tan(pi 2000 / 48000)
var stop = new Rational(198912, 1000000);   // tan(pi 3000 / 48000)
RackStage[] Stages(string name, int n)
{
    if (name == "Chebyshev I") return [ChebyshevI.Sections(n, 1, edge)];
    if (name == "Chebyshev II") return [ChebyshevII.Sections(n, 40, stop)];
    if (name == "elliptic") return [EllipticFilter.LowPassSections(n, 1, 40, new Rational(1, 24))];
    // Butterworth: second-order low-passes with the pole qualities of that order
    var stages = Enumerable.Range(1, n / 2)
        .Select(k => (RackStage)EqualizerBand.LowPass(2000, new Rational((int)Math.Round(1e6 / (2 * Math.Sin((2 * k - 1) * Math.PI / (2 * n)))), 1000000))).ToList();
    if (n % 2 == 1) stages.Add(Butterworth.LowPassAt(1, 1.0 / 24));
    return [.. stages];
}
var families = Rack(piano, [family, order], v => Stages(v.Option(family), v.Whole(order)));
// --- next cell ---
// magnitude, phase, group delay and step response side by side
var n = Knob("order", 2, 8, 4, step: 1);
Live(n, v =>
{
    int k = v.Whole(n);
    (string Name, DigitalFilter Filter)[] four =
    [
        ("Butterworth", Butterworth.LowPassAt(k, 1.0 / 24)), ("Chebyshev I", ChebyshevI.LowPassAt(k, 1, 1.0 / 24)),
        ("Chebyshev II", ChebyshevII.LowPassAt(k, 40, 1.0 / 16)), ("elliptic", EllipticFilter.LowPassOfOrder(k, 1.0, 40, 1.0 / 24)),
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
```

## What a compressor does
The curve, the gain reduction over time, and attack and release on drums.
level: first
kinds: interactive sound plot
tags: compressor, dynamics
library: SignalProcessing.DynamicsCurve, Audio.DynamicsProcessor-1, Core.NumberSystems.Rational
file: drum
expect: plot "output (dB)"

```csharp
// listen: a slow attack lets each stroke through before the gain falls; a long release holds it down
var threshold = Knob("threshold", -40, 0, -24, unit: "dB");
var ratio = Knob("ratio", 1, 20, 4, log: true);
var attack = Knob("attack", 0.0005, 0.05, 0.005, unit: "s", log: true);
var release = Knob("release", 0.01, 0.5, 0.1, unit: "s", log: true);
var squeezed = Rack(drum, [threshold, ratio, attack, release], v =>
    [Fx.Compressor(v[threshold], v[ratio], 6, 6, v[attack], v[release])]);
// --- next cell ---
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
```

## Aliasing in distortion
Distortion creates tones above half the sample rate; without oversampling they fold back and move against the sweep.
level: advanced
kinds: interactive sound plot
tags: distortion, aliasing, oversampling
library: Audio.ToneGenerator, Audio.Drive-1, Core.NumberSystems.Rational
expect: plot "frequency (Hz)"

```csharp
// a sine that rises from 200 Hz to 12 kHz
var sweep = ToneGenerator.ExponentialSweep(48000, 96000, 200, 12000);
var clean = Switch("oversampling");
// listen: without oversampling, extra tones run downwards while the sweep rises
// (the plot shows level over time and hardly changes; the tones are in the next cell)
var bent = Rack(sweep, clean, v => [Fx.HardClip(0.2, 4, v.On(clean) ? 8 : 1)]);
// --- next cell ---
// the falling lines are the aliases; with oversampling they are gone
var pictures = new Dictionary<int, AxiomPlayground.Engine.Picture>();      // both switch positions are rendered once
Live(clean, v =>
{
    var factor = v.On(clean) ? 8 : 1;
    if (!pictures.TryGetValue(factor, out var picture))
    {
        var drive = Drive<double>.HardClip(48000, new Rational(1, 5), 4, factor);
        pictures[factor] = picture = SpectrogramPlot(drive.Render(sweep[0]), 48000);
    }
    return picture;
})
```
