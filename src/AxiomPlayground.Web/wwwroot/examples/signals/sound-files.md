# Sound files
Recordings to analyse and to change.

## Equaliser on a piano recording
Raise or lower 3 kHz on a real recording while it plays: the curve shows the change, the live view the sound before and after.
level: further
kinds: interactive sound plot
tags: equaliser, piano, filter, recording
library: SignalProcessing.EqualizerBand
file: piano
expect: plot "response of the chain (dB)"

```csharp
// an equaliser band at 3 kHz on the piano
// press Play, then turn the knob
var gain = Knob("3 kHz", -18, 18, 12, unit: "dB");
Rack(piano, gain, v =>
    [EqualizerBand.Peaking(3000, v.Exact(gain), 1)])
```

## Remove a hum from the piano
The cell adds 50 Hz mains hum to the recording; a notch filter takes it out again.
level: further
kinds: plot
tags: hum, noise, notch filter, piano
library: Audio.ToneGenerator, Units.Quantities.Length-1, SignalProcessing.EqualizerBand, Audio.AudioBuffer-1
file: piano
expect: plot "frequency (Hz)"

```csharp
// hum: a 50 Hz tone added to every sample
var hum = ToneGenerator.Sine(piano.SampleRate, piano.Frames, 50, 0.1);
var noisy = new double[piano.Frames];
for (int i = 0; i < noisy.Length; i++) noisy[i] = piano[0][i] + hum[0][i];
// the notch removes a narrow band around 50 Hz and leaves the rest
var cleaned = EqualizerBand.Notch(50, 5).Digital(piano.SampleRate, 30).Apply(noisy);
var before = AudioBuffer<double>.Mono(piano.SampleRate, noisy);
var after = AudioBuffer<double>.Mono(piano.SampleRate, cleaned);
// the hum is the spike at 50 Hz; listen to both
SpectrumPlot(("with hum", before), ("notched at 50 Hz", after)) with { Clips = Compare(("with hum", before), ("notched at 50 Hz", after)).Clips }
```

## A voice through a telephone
Keep only the band a telephone carries, switch it off and on, and hear what gets lost.
level: further
kinds: interactive sound plot
tags: telephone, band-pass, voice
library: SignalProcessing.EqualizerBand
file: voice
expect: plot "response of the chain (dB)"

```csharp
// a telephone line carries about 300 Hz to 3400 Hz
var low = Knob("from", 50, 1000, 300, unit: "Hz", log: true);
var high = Knob("to", 1500, 8000, 3400, unit: "Hz", log: true);
var line = Switch("telephone", true);
Rack(voice, [low, high, line], v => v[line] > 0
    ? [EqualizerBand.HighPass(v.Exact(low)), EqualizerBand.HighPass(v.Exact(low)), EqualizerBand.LowPass(v.Exact(high)), EqualizerBand.LowPass(v.Exact(high))]
    : [])
```

## A bird an octave lower
The same samples at half the rate: every frequency halves and the call takes twice as long.
level: further
kinds: plot
tags: pitch, resampling, bird
library: Audio.AudioBuffer-1, Audio.ChannelLayout
file: bird
expect: plot "frequency (Hz)"

```csharp
// no resampling: only the rate that goes with the samples is halved
var lower = AudioBuffer<double>.FromInterleaved(bird.SampleRate / 2, ChannelLayout.Mono, bird[0]);
SpectrogramPlot(lower) with { Clips = Compare(("as recorded", bird), ("an octave lower", lower)).Clips }
```

## Why a bell has no clear pitch
The strongest partials of a struck bell are not whole multiples of the lowest one.
level: further
kinds: plot
tags: bell, partials, spectrum, pitch
library: SignalProcessing.SpectralEstimation, SignalProcessing.WindowType, Units.Quantities.Power-1, Units.Quantities.Length-1
file: bell
expect: plot "frequency (Hz)"

```csharp
var spectrum = SpectralEstimation.Periodogram(bell[0], bell.SampleRate.ToDouble(), WindowType.Hann);
var (f, p) = (spectrum.Frequency, spectrum.Power);
// the highest points that stand out from everything within 30 Hz
int reach = (int)(30 / (f[1] - f[0]));
var peaks = Enumerable.Range(reach, p.Length - 2 * reach)
    .OrderByDescending(i => p[i]) // the strongest first, so that only a few need the comparison
    .Where(i => p[i] == p[(i - reach)..(i + reach + 1)].Max())
    .Take(5).Order().ToList();
foreach (var i in peaks)
    Console.WriteLine($"{f[i],6:0} Hz = {f[i] / f[peaks[0]],5:0.00} times the lowest, {10 * Math.Log10(p[i] / p.Max()),4:0} dB");
// a string gives 1, 2, 3, ...; here the ear finds no common fundamental to hold on to
SpectrumPlot(bell, [.. peaks.Select(i => (f[i], $"{f[i]:0} Hz"))])
```

## Find the strokes of a drum loop
Every stroke is a sudden rise of level and a vertical line in the spectrogram.
level: further
kinds: plot
tags: onsets, rhythm, drum
library: Units.Quantities.Length-1
file: drum
expect: plot "frequency (Hz)"

```csharp
// the energy of every hundredth of a second
int hop = (int)drum.SampleRate.ToDouble() / 100;
var level = new double[drum.Frames / hop];
for (int k = 0; k < level.Length; k++)
{
    foreach (var s in drum[0].Slice(k * hop, hop)) level[k] += s * s / hop;
}
// a stroke: three times the level just before, not too quiet, and 0.1 s after the last one
var strokes = new List<double>();
for (int k = 1; k < level.Length; k++)
    if (level[k] > 3 * level[k - 1] && level[k] > level.Max() / 30 && (strokes.Count == 0 || k / 100.0 - strokes[^1] >= 0.1))
        strokes.Add(k / 100.0);
Console.WriteLine($"{strokes.Count} strokes, at (s): {string.Join(" ", strokes.Select(t => t.ToString("0.00")))}");
SpectrogramPlot(drum, window: 256)
```
