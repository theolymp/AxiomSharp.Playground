# Acoustics
Rooms and loudspeakers.

## Comb filter of two loudspeakers
The same signal from two loudspeakers, one of them half a metre farther away, cancels at regular frequencies.
level: further
kinds: plot
tags: loudspeaker, interference, comb filter
library: SignalProcessing.RoomAcoustics, Core.NumberSystems.Rational, SignalProcessing.CombFilter
expect: plot "frequency (Hz)"

```csharp
var delay = RoomAcoustics.Delay(new Rational(1, 2), RoomAcoustics.SpeedOfSound);
var comb = new CombFilter(delay);
foreach (var f in comb.NotchFrequencies(2000)) Console.WriteLine($"notch at {f} Hz");
LogPlot("gain (dB) over frequency (Hz)", 100, 4000,
    ("two loudspeakers", f => Math.Max(-30, 20 * Math.Log10(comb.Magnitude((long)Math.Round(f)).Evaluate(8).ToDouble()))))
```

## Room modes
The resonances of a room of 5 m by 4 m by 2.5 m up to 120 Hz; the first one lies at 34.3 Hz.
level: further
kinds: interactive plot
tags: room, resonance, standing waves
library: SignalProcessing.RectangularRoom, Core.NumberSystems.Rational, SignalProcessing.RoomAcoustics, SignalProcessing.RoomMode
expect: panel "length, width, height"

```csharp
var length = Knob("length", 2, 10, 5, unit: "m", step: 0.1);
var width = Knob("width", 2, 8, 4, unit: "m", step: 0.1);
var height = Knob("height", 2, 4, 2.5, unit: "m", step: 0.1);
Live([length, width, height], v =>
{
    var room = new RectangularRoom(v.Exact(length), v.Exact(width), v.Exact(height));
    var modes = room.Modes(120, RoomAcoustics.SpeedOfSound)
        .Select(m => (Mode: m, Hertz: m.Frequency.Evaluate(10).ToDouble())).ToList();
    (double, double)[] Kind(int directions) =>
    [
        .. modes.Where(m => new[] { m.Mode.Nx, m.Mode.Ny, m.Mode.Nz }.Count(k => k > 0) == directions)
            .Select(m => (m.Hertz, (double)(4 - directions))),
    ];
    Console.WriteLine($"{modes.Count} modes up to 120 Hz");
    foreach (var (m, hertz) in modes.Take(5)) Console.WriteLine($"({m.Nx}, {m.Ny}, {m.Nz}): {hertz:F1} Hz");
    return StemPlot("modes (Hz): the taller, the stronger", ("axial", Kind(1)), ("tangential", Kind(2)), ("oblique", Kind(3)));
})
```
