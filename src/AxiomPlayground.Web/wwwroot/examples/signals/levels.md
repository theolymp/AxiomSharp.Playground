# Levels and dynamics
Decibels, loudness, compression, distortion and quantisation.

## Add two sound levels
Two independent sources of 60 dB each give 63 dB, not 120 dB.
level: first
tags: decibel, sound level
library: SignalProcessing.Levels
expect: text "63.01029995663981"

```csharp
Levels.SumUncorrelated(60, 60).ToDouble()
```

## A and C weighting
The two curves that sound level meters apply before they add up the energy.
level: further
kinds: plot
tags: loudness, weighting, hearing
library: SignalProcessing.Weighting, SignalProcessing.FrequencyWeighting
expect: plot "weighting (dB)"

```csharp
Console.WriteLine($"A weighting at 100 Hz: {Weighting.Gain(FrequencyWeighting.A, 100.0):F1} dB");
LogPlot("weighting (dB) over frequency (Hz)", 20, 20000,
    ("A", f => Weighting.Gain(FrequencyWeighting.A, f)), ("C", f => Weighting.Gain(FrequencyWeighting.C, f)))
```

## Loudness of a sine in LUFS
One second of a 997 Hz sine at a tenth of full scale, measured with K-weighting and gating.
level: further
tags: loudness, lufs, metering
library: SignalProcessing.LoudnessMeter
expect: text "-23.01020355355324"

```csharp
double[] tone = [.. Enumerable.Range(0, 48000).Select(n => 0.1 * Math.Sin(2 * Math.PI * 997 * n / 48000))];
var report = LoudnessMeter.Measure(tone, 48000);
Console.WriteLine($"gain to -23 LUFS: {report.GainTo(-23):F2} dB");
report.Integrated
```

## Compressor curve
Threshold -20 dB, ratio 4 to 1 with a soft knee: the exact output level over the input level.
level: further
kinds: plot
tags: compressor, dynamics
library: SignalProcessing.DynamicsCurve, Core.NumberSystems.Rational
expect: plot "output (dB)"

```csharp
var comp = DynamicsCurve.Compressor(threshold: -20, ratio: 4, knee: 6, makeupGain: 3);
foreach (var level in new[] { -40, -20, -8, 0 }) Console.WriteLine($"{level} dB in, {comp.Output(level)} dB out");
LinePlot("output (dB) over input (dB)", -48, 0,
    ("unchanged", x => x), ("compressor", x => comp.Output(new Rational((long)Math.Round(8 * x), 8)).ToDouble()))
```

## Gain reduction on a burst
A loud burst in a quiet signal: the compressor turns it down within milliseconds and lets go more slowly.
level: further
kinds: plot
tags: compressor, dynamics, envelope
library: SignalProcessing.DynamicsCurve
expect: plot "amplitude"

```csharp
var input = Enumerable.Range(0, 2400).Select(i =>
    (i is >= 400 and < 1200 ? 0.8 : 0.08) * (i % 8 < 4 ? 1 : -1)).ToArray();   // 1000 Hz square wave
var comp = DynamicsCurve.Compressor(threshold: -20, ratio: 4);
var output = comp.Apply(input, 8000, attack: 0.005, release: 0.05);
Stack(WaveformPlot(8000, ("input", input), ("output", output)),
    LinePlot("gain (dB) over time (s)", 0, 0.299,
        ("gain", t => { int i = (int)Math.Round(8000 * t); return 20 * Math.Log10(output[i] / input[i]); })))
```

## Quantisation and dither
A faint sine stored in 8 bits: rounding leaves harmonics, triangular dither turns them into noise.
level: further
kinds: plot
tags: quantisation, dither, noise, bit depth
library: Audio.ToneGenerator, SignalProcessing.PowerSpectrum, Streaming.Dither, Streaming.SampleConvert, SignalProcessing.SpectralEstimation, SignalProcessing.WindowType, SignalProcessing.DitherKind
expect: plot "frequency (Hz)"

```csharp
var sine = ToneGenerator.Sine(8192, 8192, 512, 3.0 / 128);   // an amplitude of three steps
PowerSpectrum Stored(Dither? dither)
{
    var bytes = new byte[sine.Frames];
    var back = new double[sine.Frames];
    SampleConvert.ToUInt8(sine[0], bytes, dither);
    SampleConvert.FromUInt8<double>(bytes, back);
    return SpectralEstimation.Periodogram(back, 8192, WindowType.Hann);
}
SpectrumPlot(("rounded", Stored(null)), ("with TPDF dither", Stored(new Dither(DitherKind.Triangular, seed: 7))))
```

## Distortion of a clipped sine
A sine cut off at half its height gains odd harmonics; their sizes and the THD are exact.
level: further
kinds: plot
tags: distortion, harmonics, clipping
library: SignalProcessing.Distortion, Core.NumberSystems.Rational
expect: plot "harmonic, percent of the fundamental"

```csharp
var clipped = Distortion.OfClippedSine(new Rational(1, 2));
Console.WriteLine($"THD relative to the fundamental: {clipped.ThdRelativeToFundamental.Evaluate(10).ToDouble():P2}");
double Size(int k) => Math.Abs(Distortion.ClippedSineHarmonic(new Rational(1, 2), k).Evaluate(10).ToDouble());
var first = Size(1);
StemPlot("harmonic, percent of the fundamental",
    ("harmonics 2 to 13", [.. Enumerable.Range(2, 12).Select(k => ((double)k, 100 * Size(k) / first))]))
```

## Total harmonic distortion
The cubic characteristic x + x^3 turns a sine into a sine with a third harmonic: THD is exactly 1/7.
level: further
tags: distortion, harmonics
library: SignalProcessing.Distortion
expect: math "\frac{1}{7}"

```csharp
Distortion.OfPolynomialShaper([0, 1, 0, 1], 1).ThdRelativeToFundamental.Simplify()
```

## Dynamic range of 16 bits
The signal-to-noise ratio of a full-scale sine after rounding to 16 bits, in dB.
level: first
tags: dynamic range, bit depth, decibel
library: SignalProcessing.Quantizer
expect: text "98.0905112030308"

```csharp
Quantizer.SineSnr(16).ToDouble()
```

## What disappears in mono
A right channel that is turned over cancels against the left one when both are added: watch the correlation in the meters.
level: first
kinds: interactive sound
tags: mono compatibility, stereo, correlation, meters
library: Audio.AudioBuffer-1, Audio.StereoMeter
expect: panel ""

```csharp
var left = Enumerable.Range(0, 96000).Select(n => 0.25 * Math.Sin(2 * Math.PI * 440 * n / 48000)).ToArray();
var opposite = AudioBuffer<double>.Stereo(48000, left, left.Select(v => -v).ToArray());
// --- next cell ---
// the same numbers from the library: correlation, mid and side in dB
var meter = new StereoMeter(48000);
meter.Process(opposite);
var reading = meter.Read();
Console.WriteLine($"correlation {reading.Correlation:F2}, mid {reading.Mid:F2} dB, side {reading.Side:F2} dB");
// --- next cell ---
// press Play and open the meters: at width 1 the two channels are opposite, the correlation is -1
// and the mid, which a mono loudspeaker plays, is empty; turn the width to 0 and nothing is left
var width = Knob("width", 0, 2, 1);
Rack(opposite, [width], v => [Fx.Width(v[width])])
```

## Peak is not loudness
Short clicks peak far higher than a steady tone and still measure quieter.
level: first
kinds: interactive sound
tags: loudness, peak, crest factor, LUFS, meters
library: Audio.ToneGenerator, Audio.AudioBuffer-1, Audio.LiveLoudness, Audio.LevelMeter
expect: panel ""

```csharp
var tone = ToneGenerator.Sine(48000, 96000, 1000, 0.25);
var clicks = AudioBuffer<double>.Mono(48000, Enumerable.Range(0, 96000).Select(n => n % 4800 < 48 ? 0.9 : 0.0).ToArray());
// --- next cell ---
foreach (var signal in new[] { tone, clicks })
{
    var loudness = new LiveLoudness(48000, 1);
    var meter = new LevelMeter(48000, 1);
    loudness.Process(signal);
    meter.Process(signal);
    Console.WriteLine($"peak {meter[0].SamplePeakDb:F2} dB, crest {meter[0].CrestFactor:F2}, {loudness.Integrated:F2} LUFS");
}
// --- next cell ---
// a steady tone, then clicks: compare the peak and the LUFS in the meters of each
var level = Knob("level", -12, 12, 0, unit: "dB");
Rack(tone, [level], v => [Gain(v[level])])
// --- next cell ---
var height = Knob("level", -12, 12, 0, unit: "dB");
Rack(clicks, [height], v => [Gain(v[height])])
```

## Watching a compressor work
A tone that jumps up by 26 dB twice a second: the meters show how far the compressor turns it down.
level: further
kinds: interactive sound
tags: compressor, gain reduction, attack, release, meters
library: Audio.AudioBuffer-1, Audio.DynamicsProcessor-1, SignalProcessing.DynamicsCurve
expect: panel ""

```csharp
var samples = Enumerable.Range(0, 48000)
    .Select(n => (n % 24000 is >= 6000 and < 12000 ? 1 : 0.05) * Math.Sin(2 * Math.PI * 200 * n / 48000)).ToArray();
var burst = AudioBuffer<double>.Mono(48000, samples);
// --- next cell ---
// the library's compressor, read every 100 ms
var compressor = new DynamicsProcessor<double>(48000, DynamicsCurve.Compressor(-20, 4), new(5, 1000), new(1, 10));
var reduced = new double[480];
for (int at = 0; at < 24000; at += 480)
{
    compressor.Process(samples.AsSpan(at, 480), reduced);
    if (at % 4800 == 0) Console.WriteLine($"{at / 48000.0:F1} s: {compressor.GainReduction:F2} dB");
}
// --- next cell ---
// press Play and open the meters: "Reduction" moves with every burst; try a slow release
var threshold = Knob("threshold", -40, 0, -20, unit: "dB");
var ratio = Knob("ratio", 1, 20, 4);
var release = Knob("release", 0.01, 1, 0.1, unit: "s", log: true);
Rack(burst, [threshold, ratio, release], v => [Fx.Compressor(v[threshold], v[ratio], release: v[release])])
```

## Bring a sound to a target loudness
Pink noise is measured, set to -14 and to -23 LUFS and measured again.
level: first
kinds: interactive sound
tags: loudness, LUFS, normalise, streaming, broadcast, meters
library: Audio.ToneGenerator, Audio.AudioBuffer-1, Audio.LiveLoudness
expect: panel "gain"

```csharp
var noise = ToneGenerator.PinkNoise(48000, 48000, seed: 1, amplitude: 0.5);
var meter = new LiveLoudness(48000, 1);
meter.Process(noise);
foreach (var target in new[] { -14.0, -23.0 })
{
    var check = new LiveLoudness(48000, 1);
    check.Process(noise.NormalizeLoudness(target));
    Console.WriteLine($"{meter.Integrated:F2} -> {check.Integrated:F2} LUFS, true peak {check.MaxTruePeak:F2} dBTP");
}
// --- next cell ---
// now by hand: turn the gain until I in the meters meets the target chosen there
var gain = Knob("gain", -12, 12, 0, unit: "dB");
Rack(noise, [gain], v => [Gain(v[gain])])
```

## The peak between the samples
A tone at a quarter of the sample rate: shift its phase and the sample peak misses the crest of the wave.
level: further
kinds:
tags: true peak, dBTP, oversampling, sampling
library: Audio.ToneGenerator, Audio.LevelMeter
expect: console "dBTP"

```csharp
foreach (var phase in new[] { 0, Math.PI / 4 })
{
    var level = new LevelMeter(48000, 1);
    level.Process(ToneGenerator.Sine(48000, 4800, 12000, phase: phase)[0]);
    Console.WriteLine($"sample peak {level[0].SamplePeakDb:F2} dB, true peak {level[0].TruePeakDb:F2} dBTP");
}
```
