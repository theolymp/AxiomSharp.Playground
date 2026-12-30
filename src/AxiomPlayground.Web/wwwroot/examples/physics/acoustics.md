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
kinds: plot
tags: room, resonance, standing waves
library: SignalProcessing.RectangularRoom, Core.NumberSystems.Rational, SignalProcessing.RoomAcoustics, SignalProcessing.RoomMode
expect: plot "modes (Hz): the taller, the stronger"

```csharp
var room = new RectangularRoom(5, 4, new Rational(5, 2));
var modes = room.Modes(120, RoomAcoustics.SpeedOfSound);
(double, double)[] Kind(IEnumerable<RoomMode> all, int directions) =>
[
    .. all.Where(m => new[] { m.Nx, m.Ny, m.Nz }.Count(k => k > 0) == directions)
        .Select(m => (m.Frequency.Evaluate(10).ToDouble(), (double)(4 - directions))),
];
foreach (var m in modes.Take(5)) Console.WriteLine($"({m.Nx}, {m.Ny}, {m.Nz}): {m.Frequency.Evaluate(10).ToDouble():F1} Hz");
StemPlot("modes (Hz): the taller, the stronger", ("axial", Kind(modes, 1)), ("tangential", Kind(modes, 2)), ("oblique", Kind(modes, 3)))
```
