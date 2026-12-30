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
Sampled 8000 times a second, a 7000 Hz sine gives the same numbers as a 1000 Hz sine turned upside down.
level: further
kinds: plot
tags: sampling, nyquist
expect: plot "amplitude"

```csharp
const int fine = 400_000;                                  // stands for continuous time
double[] Sine(double f) => [.. Enumerable.Range(0, 801).Select(i => Math.Sin(2 * Math.PI * f * i / fine))];
var high = Sine(7000);
var held = high.Select((_, i) => high[i / 50 * 50]);    // 8000 samples a second, held
var low = Sine(1000).Select(v => -v);
WaveformPlot(fine, ("7000 Hz", high), ("its samples, held", held), ("-1000 Hz", low))
```

## Spectral leakage and windows
A tone between two bins smears over the whole spectrum; Hann and Blackman windows keep the skirt down.
level: advanced
kinds: plot
tags: window, leakage, fourier transform
library: Audio.ToneGenerator, SignalProcessing.PowerSpectrum, SignalProcessing.WindowType, SignalProcessing.SpectralEstimation
expect: plot "frequency (Hz)"

```csharp
var tone = ToneGenerator.Sine(8192, 1024, 1004);   // 125.5 periods in the block
PowerSpectrum With(WindowType window) => SpectralEstimation.Periodogram(tone[0], 8192, window);
SpectrumPlot(("rectangular", With(WindowType.Rectangular)), ("Hann", With(WindowType.Hann)),
    ("Blackman", With(WindowType.Blackman)))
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
The vibration follows the speed of the shaft up to 25 turns a second, and its second harmonic shows an unbalanced coupling.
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
