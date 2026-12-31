# Filters
Design filters and hear or see what they do.

## Equaliser desk
Three bands on noise: turn the knobs while it plays and hear and see the change at once.
level: further
kinds: interactive sound plot
tags: equaliser, filter, mixing
library: Audio.ToneGenerator, SignalProcessing.EqualizerBand
expect: plot "response of the chain (dB)"

```csharp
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
```

## Filter sweep on a sawtooth
A resonant low-pass over a sawtooth: the sound of a synthesiser, one knob for the edge and one for the peak.
level: further
kinds: interactive sound plot
tags: synthesiser, filter, sweep
library: Audio.ToneGenerator, SignalProcessing.EqualizerBand
expect: plot "response of the chain (dB)"

```csharp
var saw = ToneGenerator.Sawtooth(48000, 2 * 48000, 110, 0.25);
var edge = Knob("cut-off", 80, 12000, 900, unit: "Hz", log: true);
var peak = Knob("resonance", 0.5, 12, 4, log: true);
var bright = Switch("24 dB per octave");
Rack(saw, [edge, peak, bright], v =>
{
    var low = EqualizerBand.LowPass(v.Exact(edge), v.Exact(peak));
    return v.On(bright) ? [low, EqualizerBand.LowPass(v.Exact(edge)), Gain(-9)] : [low, Gain(-9)];
})
```

## Comb filter and echo
One delay: a few milliseconds colour the sound like a comb, some hundred make an echo.
level: further
kinds: interactive sound plot
tags: comb filter, echo, delay
library: Audio.AudioBuffer-1
expect: plot "response of the chain (dB)"

```csharp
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
Rack(AudioBuffer<double>.Mono(rate, plucks), [time, again, mix], v => [Delay(v[time], v[again], v[mix])])
```

## Low-pass with sliders
Move the cut-off frequency and the quality factor of an analog second-order low-pass; the curve follows.
level: first
kinds: interactive plot
tags: low-pass, filter, cut-off
library: Core.Expressions.Expression, SignalProcessing.EqualizerBand
expect: plot "magnitude (dB)"

```csharp
var f = Expression.Variable("f0");
var q = Expression.Variable("Q");
SliderResponse(EqualizerBand.LowPass(f, q), (f, 1000, 50, 10000), (q, 0.7, 0.3, 8))
```

## Peak equaliser with sliders
One bell of a parametric equaliser: centre frequency, gain and quality factor.
level: first
kinds: interactive plot
tags: equaliser, filter, resonance
library: Core.Expressions.Expression, SignalProcessing.EqualizerBand
expect: plot "magnitude (dB)"

```csharp
var f = Expression.Variable("f0");
var gain = Expression.Variable("G");
var q = Expression.Variable("Q");
SliderResponse(EqualizerBand.Peaking(f, gain, q), (f, 1000, 50, 10000), (gain, 9, -18, 18), (q, 2, 0.3, 8))
```

## Parametric equaliser
Two shelves and two bell filters, each alone and all in a row.
level: further
kinds: plot
tags: equaliser, filter
library: SignalProcessing.EqualizerBand, SignalProcessing.Equalizer
expect: plot "frequency (Hz)"

```csharp
EqualizerBand[] bands =
[
    EqualizerBand.LowShelf(120, 4), EqualizerBand.Peaking(500, -6, 2),
    EqualizerBand.Peaking(3000, 5, 1), EqualizerBand.HighShelf(9000, -3),
];
var all = Equalizer.Digital(bands, 48000, 20);
Console.WriteLine($"order {all.Order}, stable: {all.IsStable}");
ResponsePlot(48000, ("low shelf", bands[0].Digital(48000, 20)), ("bell 500 Hz", bands[1].Digital(48000, 20)),
    ("bell 3000 Hz", bands[2].Digital(48000, 20)), ("high shelf", bands[3].Digital(48000, 20)), ("all four", all))
```

## Crossover for two loudspeakers
The two ways of a fourth-order Linkwitz-Riley crossover add up to a flat response.
level: advanced
kinds: plot
tags: crossover, filter, loudspeaker
library: SignalProcessing.CrossoverNetwork
expect: plot "frequency (Hz)"

```csharp
var crossover = CrossoverNetwork.LinkwitzRiley(4, 2000);
var (low, high) = crossover.Digital(48000, 20);
Console.WriteLine($"the sum is an all-pass, proven: {crossover.IsSumAllPass()}");
ResponsePlot(48000, ("woofer", low), ("tweeter", high), ("sum", low + high))
```

## Butterworth, Chebyshev and elliptic
Three low-pass filters of order 4 at 4000 Hz: flat, rippled in the passband, and rippled on both sides but steepest.
level: advanced
kinds: plot
tags: filter design, butterworth, chebyshev, elliptic
library: Core.NumberSystems.Rational, SignalProcessing.Butterworth, SignalProcessing.ChebyshevI, SignalProcessing.EllipticFilter
expect: plot "frequency (Hz)"

```csharp
var cutoff = new Rational(1, 12);                    // 4000 Hz of 48000
ResponsePlot(48000,
    ("Butterworth", Butterworth.LowPassAt(4, cutoff)),
    ("Chebyshev I, 1 dB ripple", ChebyshevI.LowPassAt(4, 1, cutoff)),
    ("elliptic, 1 dB and 40 dB", EllipticFilter.LowPassAt(1.0, 40, 1.0 / 12, 1.0 / 8)))
```

## Poles, zeros and stability
A digital filter is stable when its poles lie inside the unit circle: move a pole pair and watch gain and impulse response.
level: advanced
kinds: interactive plot
tags: poles, zeros, stability, filter
library: SignalProcessing.DigitalFilter, Core.NumberSystems.Rational
expect: panel "radius, angle"

```csharp
var radius = Knob("radius", 0, 1.2, 0.9, step: 0.05);
var angle = Knob("angle", 0, 180, 45, unit: "deg", step: 5);
Live([radius, angle], v =>
{
    var r = v.Exact(radius);
    // the cosine rounded to four decimals keeps the recursion in fractions
    var cos = new Rational((long)Math.Round(Math.Cos(v[angle]) * 10000), 10000);
    var filter = DigitalFilter.Of([1], [1, -2 * r * cos, r * r]);
    Console.WriteLine($"poles at radius {r}, stable: {filter.IsStable}");
    var y = new double[40];
    for (int n = 0; n < y.Length; n++)
        y[n] = (n == 0 ? 1 : 0) + (2 * r * cos).ToDouble() * (n > 0 ? y[n - 1] : 0) - (r * r).ToDouble() * (n > 1 ? y[n - 2] : 0);
    return Stack(PoleZeroPlot(filter), ResponsePlot(48000, ("gain", filter)),
        StemPlot("impulse response", ("y", y.Select((value, n) => ((double)n, value)).ToArray())));
})
```

## Elliptic band-pass filter
1 dB ripple from 0.2 to 0.3 cycles per sample, 40 dB attenuation below 0.15 and above 0.35.
level: advanced
tags: filter design, elliptic, band-pass
library: SignalProcessing.EllipticFilter
expect: text "order 8, stable: True"

```csharp
var filter = EllipticFilter.BandPassAt(1, 40, 0.2, 0.3, 0.15, 0.35);
foreach (var f in new[] { 0.1, 0.15, 0.2, 0.25, 0.3, 0.35, 0.4 })
{
    var db = 20 * Math.Log10(filter.ResponseAt(2 * Math.PI * f).Magnitude);
    Console.WriteLine(FormattableString.Invariant($"f = {f:F2}: {db:F2} dB"));
}
$"order {filter.Order}, stable: {filter.IsStable}"
```
