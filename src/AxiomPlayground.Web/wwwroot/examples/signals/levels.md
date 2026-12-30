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
