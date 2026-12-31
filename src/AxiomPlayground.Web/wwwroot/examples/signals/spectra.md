# Signals and spectra
Sampling, windows, spectra and transforms.

## The harmonics of a computed tune
Eight notes made of three sine tones each: in the spectrogram every note is three lines.
level: further
kinds: plot
tags: harmonics, synthesis, spectrum
file: tones
expect: plot "frequency (Hz)"

```csharp
// the tune above is computed from sine tones, so it needs no download
SpectrogramPlot(tones, window: 2048)
```

## Spectrum of a chord
Three sines of a C major chord in equal temperament, found again in the spectrum.
level: first
kinds: plot
tags: chord, spectrum, fourier transform
library: SignalProcessing.PitchScales, Audio.ToneGenerator, Audio.AudioBuffer-1
expect: plot "frequency (Hz)"

```csharp
(int Note, string Name)[] notes = [(60, "C4"), (64, "E4"), (67, "G4")];
var peaks = notes.Select(k => (Frequency: PitchScales.MidiFrequency(k.Note, 440, 20), k.Name)).ToArray();
var tones = peaks.Select(p => (ToneGenerator.Sine(8192, 4096, p.Frequency), 0.3)).ToArray();
var chord = AudioBuffer<double>.Mix(tones);
foreach (var (f, name) in peaks) Console.WriteLine($"{name}: {f.ToDouble():F2} Hz");
SpectrumPlot(chord, [.. peaks.Select(p => (p.Frequency.ToDouble(), p.Name))])
```

## Aliasing
Sampled 8000 times a second, a 7000 Hz sine gives the same numbers as a 1000 Hz sine turned upside down; turn both knobs to see where a tone folds to.
level: further
kinds: interactive plot
tags: sampling, nyquist
library: Core.NumberSystems.Rational
expect: panel "signal, sample rate"

```csharp
var tone = Knob("signal", 100, 16000, 7000, unit: "Hz", step: 100);
var rate = Knob("sample rate", 2000, 16000, 8000, unit: "Hz", step: 500);
Live([tone, rate], v =>
{
    const int fine = 400_000;                              // stands for continuous time
    var (f, fs) = (v.Exact(tone), v.Exact(rate));
    var near = f / fs + 1.Over(2);
    var alias = f - (long)(near.Numerator / near.Denominator) * fs;
    var seen = alias < 0 ? -alias : alias;
    Console.WriteLine($"{fs} samples a second: {f} Hz looks like {seen} Hz{(alias < 0 ? ", turned upside down" : "")}");
    if (2 * seen == fs) Console.WriteLine("at half the sample rate every sample here falls on a zero crossing");
    double Sine(Rational hertz, double time) => Math.Sin(2 * Math.PI * hertz.ToDouble() * time);
    var times = Enumerable.Range(0, 801).Select(i => (double)i / fine).ToArray();
    var held = times.Select(time => Sine(f, Math.Floor(time * fs.ToDouble() + 1e-9) / fs.ToDouble()));
    return WaveformPlot(fine, ("signal", times.Select(time => Sine(f, time))), ("its samples, held", held),
        ("alias", times.Select(time => Sine(alias, time))));
})
```

## Spectral leakage and windows
A tone between two bins smears over the whole spectrum; Hann and Blackman windows keep the skirt down.
level: advanced
kinds: interactive plot
tags: window, leakage, fourier transform
library: Audio.ToneGenerator, SignalProcessing.PowerSpectrum, SignalProcessing.WindowType, SignalProcessing.SpectralEstimation
expect: panel "tone"

```csharp
var pitch = Knob("tone", 1000, 1008, 1004, unit: "Hz", step: 0.25);   // the bins are 8 Hz apart
Live(pitch, v =>
{
    var tone = ToneGenerator.Sine(8192, 1024, v.Exact(pitch).ToDouble());
    Console.WriteLine($"{v.Exact(pitch) / 8} periods in the block");
    PowerSpectrum With(WindowType window) => SpectralEstimation.Periodogram(tone[0], 8192, window);
    return SpectrumPlot(("rectangular", With(WindowType.Rectangular)), ("Hann", With(WindowType.Hann)),
        ("Blackman", With(WindowType.Blackman)));
})
```

## Two years of temperature
Hourly values with a yearly and a daily rhythm: in the spectrum both are peaks, on an axis that counts cycles a day.
level: first
kinds: plot
tags: temperature, periodic, spectrum, measured data
expect: plot "frequency (1/day)"

```csharp
double temperature(double day) => 10 - 8 * Math.Cos(2 * Math.PI * day / 365.25) - 4 * Math.Cos(2 * Math.PI * day);
var hourly = Enumerable.Range(0, 730 * 24).Select(h => temperature(h / 24.0));
SpectrumPlot(hourly, 24, "day", (1, "daily"))
```

## A machine that starts up
The vibration follows the speed of the shaft up to 25 turns a second, and its second harmonic is the usual sign of a misaligned coupling.
level: further
kinds: plot
tags: vibration, order analysis, spectrogram, chirp
expect: plot "frequency (Hz)"

```csharp
// the speed grows for 20 s, so the angle grows with the square of the time
double angle(double t) => 2 * Math.PI * 25 * t * t / 40;
SpectrogramPlot(t => Math.Sin(angle(t)) + 0.3 * Math.Sin(2 * angle(t)), until: 20, sampleRate: 200)
```

## Spectrogram of a sweep
An exponential sweep from 100 Hz to 3500 Hz, seen over time and frequency at once.
level: further
kinds: plot
tags: spectrogram, sweep, chirp
library: Audio.ToneGenerator
expect: plot "frequency (Hz)"

```csharp
SpectrogramPlot(ToneGenerator.ExponentialSweep(8000, 16000, 100, 3500))
```

## Low-pass in time and spectrum
A Butterworth filter of order 6 removes a 2500 Hz disturbance from a 300 Hz tone.
level: further
kinds: plot
tags: low-pass, spectrum, filter
library: SignalProcessing.Butterworth, Core.NumberSystems.Rational, SignalProcessing.PowerSpectrum, SignalProcessing.SpectralEstimation, SignalProcessing.WindowType
expect: plot "frequency (Hz)"

```csharp
var input = Enumerable.Range(0, 2048).Select(i =>
    Math.Sin(2 * Math.PI * 300 * i / 8000) + 0.4 * Math.Sin(2 * Math.PI * 2500 * i / 8000)).ToArray();
var lowPass = Butterworth.LowPassAt(6, new Rational(1, 10));     // cutoff 800 Hz
var output = lowPass.Apply(input);
PowerSpectrum Spectrum(double[] x) => SpectralEstimation.Periodogram(x, 8000, WindowType.Hann);
Stack(WaveformPlot(8000, ("before", input[200..360]), ("after", output[200..360])),
    SpectrumPlot(("before", Spectrum(input)), ("after", Spectrum(output))))
```

## Exact DFT next to the FFT
Eight samples transformed twice: exactly, with square roots as the result, and in floating point.
level: further
tags: fourier transform, dft, fft
library: SignalProcessing.Dft, SignalProcessing.Fft, LinearAlgebra.Vector
expect: math "ot \sqrt{2} + 5\right) \cdot i + 2 \end{pmatrix}"

```csharp
var exact = Dft.Exact([2, -1, 3, 5, 0, 4, -2, 1]);
var fast = Fft.Transform(new double[] { 2, -1, 3, 5, 0, 4, -2, 1 });
for (int k = 0; k < 8; k++)
    Console.WriteLine($"X[{k}] by FFT: {fast[k].Real:F6} {fast[k].Imaginary:+0.000000;-0.000000}i");
new Vector([.. exact.Select(value => value.ToExpression())])
```

## Vibration of a machine
A weak bearing tone beside the rotation of a shaft, found in the spectrum and freed by a high-pass.
level: further
kinds: plot
tags: vibration, condition monitoring, high-pass, no sound
library: SignalProcessing.SignalGenerator, SignalProcessing.EqualizerBand, Core.NumberSystems.Rational, SignalProcessing.BiquadCascade-1, SignalProcessing.BiquadCoefficients, Audio.AudioBuffer-1
expect: plot "frequency (Hz)"

```csharp
// 2048 samples a second: a shaft at 24 turns a second and a weak bearing tone at 157 Hz
var shaft = SignalGenerator.Sine<double>(2048, 8192, 24);
var bearing = SignalGenerator.Sine<double>(2048, 8192, 157, new Rational(1, 10));
double[] vibration = [.. shaft.Zip(bearing, (a, b) => a + b)];
var highPass = EqualizerBand.HighPass(100, new Rational(7, 10)).Digital(2048, 12);
double[] high = new BiquadCascade<double>(BiquadCoefficients.From(highPass)).Run<double>(vibration);
Stack(SpectrumPlot(AudioBuffer<double>.Mono(2048, vibration), [(24, "shaft"), (157, "bearing")]),
    WaveformPlot(2048, ("all", vibration[2048..2350]), ("above 100 Hz", high[2048..2350])))
```

## A week hidden in four years
One value a day with a yearly and a weekly rhythm: the spectrum finds the week.
level: further
kinds: plot
tags: time series, weekly cycle, resampling, sensors, no sound
library: SignalProcessing.SignalGenerator, SignalProcessing.SpectralEstimation, SignalProcessing.Resampler-1, SignalProcessing.ResampleFilter, Core.NumberSystems.Rational
expect: console "7.0 days"

```csharp
// the independent variable counts days, so frequencies are per day
var year = SignalGenerator.Sine<double>(1, 1460, new Rational(1, 365), 8);
var week = SignalGenerator.Sine<double>(1, 1460, new Rational(1, 7), 2);
double[] temperature = [.. year.Zip(week, (a, b) => 10 + a + b)];
var spectrum = SpectralEstimation.Periodogram(temperature.Select(t => t - 10).ToArray(), sampleRate: 1);
var strongest = Array.IndexOf(spectrum.Power, spectrum.Power.Skip(100).Max());
Console.WriteLine($"beside the year: a period of {1 / spectrum.Frequency[strongest]:F1} days");
// one value a week
var weekly = new Resampler<double>(ResampleFilter.Design(1, new Rational(1, 7))).Run<double>(temperature);
LinePlot("temperature, one value a week", 0, weekly.Length - 1, ("weekly", t => weekly[(int)Math.Round(t)]))
```

## Ripple of a rail
The height of a rail as a formula in metres: the spectrum separates the long wave from the short ripple.
level: first
kinds:
tags: surface, spatial frequency, mean square, no sound
library: SignalProcessing.SpectralEstimation, Core.Expressions.Expression, Core.Expressions.Fn
expect: console "0.125"

```csharp
var position = Expression.Variable("x");                       // metres along the rail
var height = 3 * Fn.Sin(2 * Fn.Pi * 4 * position) + Fn.Sin(2 * Fn.Pi * 25 * position) / 2;
var spectrum = SpectralEstimation.Periodogram(height, position, 0, 4, sampleRate: 200);
double ripple = spectrum.BandMeanSquare(20, 30);        // 20 to 30 waves a metre
Console.WriteLine($"mean square of the 4 cm ripple: {ripple:F3}");
```

## Exact test waves
Sawtooth waves and the phase of a sweep as exact rationals beside their floating-point samples.
level: first
kinds:
tags: signal generator, exact, test signal, no sound
library: SignalProcessing.SignalGenerator, SignalProcessing.Sequence
expect: console "21/16"

```csharp
Sequence saw = SignalGenerator.Sawtooth(8, 8, 1);                 // exact rationals
Sequence phase = SignalGenerator.LinearSweepPhase(8, 8, 1, 3);    // exact, in periods
double[] sweep = SignalGenerator.LinearSweep<double>(8, 8, 1, 3); // sin(2 pi phase)
for (int n = 0; n < 8; n++) Console.WriteLine($"{saw[n]}  phase {phase[n]}  sample {sweep[n]:F4}");
```

## Convolution block by block
A short response applied block by block with the FFT gives the direct convolution.
level: first
kinds:
tags: convolution, FFT, streaming, impulse response, no sound
library: SignalProcessing.FftConvolver-1
expect: console "4, 2, 1"

```csharp
var convolver = new FftConvolver<double>([1, 0.5, 0.25], partition: 64);
double[] filtered = convolver.Run<double>([4, 0, 0, 2]);
Console.WriteLine(string.Join(", ", filtered.Select(v => Math.Round(v, 12))));
```
