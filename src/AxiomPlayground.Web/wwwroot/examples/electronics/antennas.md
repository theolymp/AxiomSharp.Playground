# Antennas and radio links
Patterns, arrays and the power that arrives.

## The half-wave dipole
The radiation resistance and the directivity of the best known antenna.
level: first
tags: dipole, antenna, radiation resistance, directivity
library: Antennas.Antenna
expect: console "73.08 ohms"

```csharp
var dipole = Antenna.HalfWaveDipole;
Console.WriteLine($"radiation resistance {dipole.InputResistance(10).ToDecimal():F2} ohms");
dipole.Directivity(10).ToDecimal()
```

## Longer is not always sharper
The beam of a dipole gets narrower up to one wavelength; beyond that side lobes appear and grow past the main one.
level: first
kinds: interactive plot
tags: dipole, beam width, length
library: Antennas.Antenna, Core.PatternMatching.Pattern
expect: panel "length (tenths of a wavelength)"

```csharp
var tenths = Knob("length (tenths of a wavelength)", 1, 20, 5, step: 1);
Live(tenths, v =>
{
    var dipole = Antenna.Dipole(v.Exact(tenths) / 10);
    var pattern = Numeric(dipole.Pattern(t), t);
    var field = Enumerable.Range(1, 627).Select(i => Math.Abs(pattern(i * 0.005))).ToArray();
    var lobes = Enumerable.Range(1, field.Length - 2).Count(i => field[i] > 1e-6 && field[i] > field[i - 1] && field[i] >= field[i + 1]);
    Console.WriteLine($"lobes: {lobes}");
    if (v.Whole(tenths) <= 10) Console.WriteLine($"beam width {dipole.BeamWidth(8).ToDecimal():F4} rad");
    return LinePlot("field pattern over the angle to the wire (radians)", 0.01, 3.13, ("pattern", s => Math.Abs(pattern(s))));
})
```

## Steering an array
Four radiators with a phase step between them point the beam without moving.
level: further
kinds: interactive plot
tags: array, beam steering, phase, pattern
library: Antennas.LinearArray, Core.Expressions.Expression, Core.NumberSystems.RationalMath, Core.Expressions.EvaluationContext, Core.Expressions.Var
expect: panel "spacing (eighths)"

```csharp
var spacing = Knob("spacing (eighths)", 1, 8, 4, step: 1);
var phase = Knob("phase step (eighths of a turn)", -4, 4, 0, step: 1);
var u = Var.New();       // the cosine of the angle
Live([spacing, phase], v =>
{
    var p = v.Exact(phase) / 8;
    var array = LinearArray.Uniform(4, v.Exact(spacing) / 8).WithPhases(0, p, 2 * p, 3 * p);
    var factor = array.FactorAt(u);
    var power = Numeric(factor.Real * factor.Real + factor.Imaginary * factor.Imaginary, u);     // compiled once for all angles
    return LinePlot("power over the angle (degrees)", 0, 180, ("array", degrees => power(Math.Cos(degrees * Math.PI / 180))));
})
```

## Directions without any signal
A uniform array is silent in exactly known directions.
level: further
tags: array, nulls, zeros
library: Antennas.LinearArray, Core.NumberSystems.Rational
expect: text "[-1, -1/2, 1/2, 1]"

```csharp
LinearArray.Uniform(4, new Rational(1, 2)).Zeros().Select(zero => zero.CosTheta).ToArray()
```

## Grating lobes
Radiators that stand too far apart repeat the main beam in other directions.
level: further
kinds: interactive plot
tags: array, grating lobes, spacing
library: Antennas.LinearArray
expect: panel "spacing (half wavelengths)"

```csharp
var spacing = Knob("spacing (half wavelengths)", 1, 6, 3, step: 1);
Live(spacing, v =>
{
    var lobes = LinearArray.Uniform(4, v.Exact(spacing) / 2).GratingLobes();
    Console.WriteLine($"grating lobes at cos(angle) = [{string.Join(", ", lobes)}]");
    var step = Math.PI * v[spacing] / 2;
    return LinePlot("power over cos(angle)", -1, 1, ("4 radiators", c => Math.Abs(Math.Sin(step * c)) < 1e-9 ? 1 : Math.Pow(Math.Sin(4 * step * c) / (4 * Math.Sin(step * c)), 2)));
})
```

## Side lobes of equal height
Unequal feed strengths, all of them fractions, keep every side lobe at the same level.
level: advanced
tags: array, chebyshev, side lobes, taper
library: Antennas.LinearArray, Core.NumberSystems.Rational
expect: console "main lobe to side lobe: 9"

```csharp
var taper = LinearArray.ChebyshevAt(4, new Rational(1, 2), new Rational(3, 2));
Console.WriteLine($"main lobe to side lobe: {taper.SideLobeRatio}");
taper.Weights
```

## Radio link budget
How much of 100 mW arrives over a free path at 2.4 GHz.
level: first
kinds: interactive plot
tags: link budget, friis, decibel, received power
library: Antennas.RadioLink, Units.Core.Quantity, Core.NumberSystems.Rational
expect: panel "distance"

```csharp
var metres = Knob("distance", 1, 1000, 100, unit: "m", log: true, step: 1);
Live(metres, v =>
{
    var link = new RadioLink(2.4m.Gigahertz(), v.Quantity(metres));
    var received = link.ReceivedPower(0.1m.Watts()).In("nW");
    Console.WriteLine($"{RadioLink.Decibels(link.PowerRatio()).ToDouble():F2} dB, {received.ToDouble():G4} nW arrive");
    var near = received.ToDouble() * v[metres] * v[metres];
    return LogPlot("received power (nW) over distance (m)", 1, 1000, ("power", m => near / (m * m)));
})
```

## Three rods as a beam antenna
A reflector and a director next to a fed rod push the radiation forward.
level: advanced
tags: yagi, method of moments, gain, numerical
library: Core.NumberSystems.Rational, Antennas.ParallelWire, Antennas.NumericalWireModel, Core.NumberSystems.RationalMath
expect: console "gain forward 6.94"

```csharp
var radius = new Rational(1, 500);
ParallelWire Wire(Rational length, Rational position) => new(length, radius) { X = position };
var yagi = new NumericalWireModel(
[
    Wire(new Rational(495, 1000), new Rational(-1, 5)),
    Wire(new Rational(47, 100), 0) with { Voltage = 1 },
    Wire(new Rational(43, 100), new Rational(1, 5)),
], 16);
var side = RationalMath.Pi(20) / 2;
Console.WriteLine($"gain forward {yagi.Gain(side, 0).ToDecimal():F2}");
Console.WriteLine($"gain backward {yagi.Gain(side, RationalMath.Pi(20)).ToDecimal():F2}");
```


## A monopole over ground
Half a dipole over a metal plane has half the radiation resistance and twice the directivity.
level: further
tags: monopole, ground plane, antenna
library: Antennas.Antenna
expect: console "73.08 and 36.54 ohms"

```csharp
var (whole, half) = (Antenna.HalfWaveDipole, Antenna.QuarterWaveMonopole);
Console.WriteLine($"resistance {whole.InputResistance(10).ToDecimal():F2} and {half.InputResistance(10).ToDecimal():F2} ohms");
Console.WriteLine($"directivity {whole.Directivity(10).ToDecimal():F3} and {half.Directivity(10).ToDecimal():F3}");
```

## Very short antennas
A tiny current element has the directivity three halves exactly, and hardly radiates.
level: first
tags: hertzian dipole, short antenna, exact
library: Antennas.Antenna, Core.NumberSystems.Rational
expect: math "\frac{3}{2}"

```csharp
var tiny = Antenna.Hertzian(new Rational(1, 100));
Console.WriteLine($"radiation resistance {tiny.RadiationResistance().EvaluateDouble():F4} Ω");
tiny.Directivity()
```

## Cut a dipole for a frequency
A wire has no size of its own for a wave: only its length in wavelengths decides the pattern and the resistance.
level: further
kinds: interactive plot
tags: dipole, antenna, frequency, wavelength, radiation resistance
library: Antennas.Antenna
expect: panel "length, frequency"

```csharp
var length = Knob("length", 0.2, 6, 1.5, unit: "m", step: 0.1);
var frequency = Knob("frequency", 20, 200, 100, unit: "MHz", step: 1);
Live([length, frequency], v =>
{
    var dipole = Antenna.Dipole(v.Quantity(length), frequency: v.Quantity(frequency));
    Console.WriteLine($"length in wavelengths {dipole.Size.EvaluateDouble():F4}");
    Console.WriteLine($"radiation resistance {dipole.RadiationResistance(8).ToDecimal():G4} ohms");
    var pattern = Numeric(dipole.Pattern(t), t);
    var largest = Enumerable.Range(1, 314).Max(i => Math.Abs(pattern(i * 0.01)));
    return LinePlot("field relative to its maximum over the angle to the wire (radians)", 0.01, 3.13,
        ("pattern", s => Math.Abs(pattern(s)) / largest));
})
```
