# Three-phase supplies
Star loads with and without a neutral, reactive power and short circuits.

## Where the star point moves
Unequal phases pull the star point of the load away from that of the source, unless a neutral holds it.
level: further
kinds: interactive plot
tags: three-phase, star point, neutral, unbalanced load, phasor
library: Circuits.ThreePhaseSource, Circuits.ThreePhaseLoad, Circuits.Neutral, Circuits.ComplexImpedance, Circuits.ThreePhaseSolution, Calculus.ComplexExpression
expect: panel "R1, X1, R2, R3, neutral"

```csharp
var r1 = Knob("R1", 5, 100, 10, unit: "ohm", step: 5);
var x1 = Knob("X1", -50, 50, 5, unit: "ohm", step: 5);
var r2 = Knob("R2", 5, 100, 20, unit: "ohm", step: 5);
var r3 = Knob("R3", 5, 100, 40, unit: "ohm", step: 5);
var wire = Choice("neutral", "open", "connected", "through 5 ohm");

Live([r1, x1, r2, r3, wire], v =>
{
    var neutral = v.Option(wire) switch { "open" => Neutral.None, "connected" => Neutral.Solid, _ => Neutral.Through(5) };
    var load = ThreePhaseLoad.Star(ComplexImpedance.Of(v.Quantity(r1), v.Quantity(x1)), v.Exact(r2), v.Exact(r3));
    var solved = ThreePhaseSource.Star(230.Volts()).Feed(load, neutral);

    ScenePoint At(ComplexExpression z) => (z.Real.EvaluateDouble(), z.Imaginary.EvaluateDouble());
    var shift = solved.StarPointShift is { } s ? At(s) : (ScenePoint)(0, 0);
    var currents = solved.LineCurrents.Select(At).ToArray();
    var neutralCurrent = At(solved.NeutralCurrent);
    static double Size(ScenePoint p) => Math.Sqrt(p.X * p.X + p.Y * p.Y);
    for (var i = 0; i < 3; i++)
        Console.WriteLine($"line {i + 1}: {Size(currents[i]):F2} A, voltage across the load {Size(At(solved.PhaseVoltages[i])):F1} V");
    Console.WriteLine($"neutral current {Size(neutralCurrent):F2} A, star point shift {Size(shift):F1} V");
    Console.WriteLine($"active power {solved.TotalPower.Active.EvaluateDouble() / 1000:F2} kW");

    var scale = 150 / Math.Max(currents.Max(Size), 1e-9);            // picture units for one ampere
    ScenePoint[] corners = [.. Enumerable.Range(0, 3).Select(i => (ScenePoint)(230 * Math.Cos(-2 * Math.PI * i / 3), 230 * Math.Sin(-2 * Math.PI * i / 3)))];
    Ink[] inks = [Ink.Blue, Ink.Orange, Ink.Green];
    return Scene(
    [
        Path([.. Enumerable.Range(0, 73).Select(i => (ScenePoint)(230 * Math.Cos(i * Math.PI / 36), 230 * Math.Sin(i * Math.PI / 36)))], pale: true),
        Path([.. corners, corners[0]], pale: true),
        .. Enumerable.Range(0, 3).Select(i => Arrow(shift, corners[i], inks[i])),
        .. Enumerable.Range(0, 3).Select(i => Rod((0, 0), (scale * currents[i].X, scale * currents[i].Y), inks[i], pale: true)),
        .. Enumerable.Range(0, 3).Select(i => Note((1.15 * corners[i].X, 1.15 * corners[i].Y), $"L{i + 1}", inks[i])),
        Arrow((0, 0), shift, Ink.Violet), Mass(shift, 7, Ink.Violet), Mass((0, 0), 4),
        Arrow((0, 0), (scale * neutralCurrent.X, scale * neutralCurrent.Y), Ink.Amber),
    ], title: "voltages from the load's star point, currents thin");
})
```

## Correcting the power factor of a motor
Capacitors deliver the reactive power a motor asks for, so the lines carry less current.
level: further
kinds: interactive plot
tags: compensation, power factor, reactive power, capacitor bank, two wattmeters
library: Circuits.ThreePhaseSource, Circuits.ThreePhaseLoad, Circuits.ThreePhaseSolution, Circuits.PowerFactorCompensation, Circuits.PhaseConnection, Circuits.CompensationStatus, Circuits.ComplexImpedance
expect: panel "R, X, power factor wanted, capacitors"

```csharp
var resistance = Knob("R", 2, 30, 8, unit: "ohm", step: 1);
var reactance = Knob("X", 1, 30, 6, unit: "ohm", step: 1);
var wanted = Knob("power factor wanted", 85, 100, 95, unit: "%", step: 1);
var bank = Choice("capacitors", "in delta", "in star");

Live([resistance, reactance, wanted, bank], v =>
{
    var load = ThreePhaseLoad.Star(ComplexImpedance.Of(v.Quantity(resistance), v.Quantity(reactance)));
    var solved = ThreePhaseSource.Delta(400.Volts()).Feed(load);
    var connection = v.Option(bank) == "in delta" ? PhaseConnection.Delta : PhaseConnection.Star;
    var result = solved.Compensate(50.Hertz(), v.Exact(wanted), connection);
    var meters = solved.TwoWattmeters();

    var p = solved.TotalPower.Active.EvaluateDouble() / 1000;                   // kW
    var q = solved.TotalPower.Reactive.EvaluateDouble() / 1000;                 // kvar
    var after = result.ReactivePower is { } delivered ? q - delivered.EvaluateDouble() / 1000 : q;
    var before = solved.TotalPower.PowerFactor!.EvaluateDouble();
    Console.WriteLine($"P = {p:F2} kW, Q = {q:F2} kvar, power factor {before:F3}");
    Console.WriteLine($"two wattmeters: {meters.First.EvaluateDouble() / 1000:F2} + {meters.Second.EvaluateDouble() / 1000:F2} kW");
    if (result.Capacitance is { } c)
    {
        Console.WriteLine($"each capacitor: {1e6 * c.EvaluateDouble():F1} microfarad");
        Console.WriteLine($"line current falls to {100 * Math.Sqrt((p * p + after * after) / (p * p + q * q)):F0} %");
    }
    else Console.WriteLine($"no capacitors needed: {result.Status}");

    var unit = 260 / Math.Max(p, q);
    ScenePoint At(double x, double y) => (unit * x, unit * y);
    return Scene(
    [
        Arrow(At(0, 0), At(p, 0), Ink.Green), Arrow(At(p, 0), At(p, q), Ink.Orange),
        Arrow(At(0, 0), At(p, q), Ink.Orange), Arrow(At(0, 0), At(p, after), Ink.Blue),
        Rod(At(p, q), At(p, after), Ink.Violet), Mass(At(p, after), 4, Ink.Blue), Mass(At(p, q), 4, Ink.Orange),
        Note(At(0.5 * p, -30 / unit), $"P {p:F1} kW", Ink.Green),
        Note(At(p + 60 / unit, q), $"before {q:F1}", Ink.Orange), Note(At(p + 60 / unit, after - (q - after < 30 / unit ? 30 / unit : 0)), $"after {after:F1}", Ink.Blue),
    ], title: "power triangle, kW and kvar");
})
```

## Four short circuits at one bus
Which fault draws the most current depends on the three sequence impedances behind the bus.
level: advanced
kinds: interactive plot
tags: faults, symmetrical components, short circuit, sequence currents
library: Circuits.SequenceNetwork, Circuits.FaultKind, Circuits.FaultResult, Circuits.SymmetricalComponents, Circuits.ComplexImpedance, Calculus.ComplexExpression
expect: panel "fault, X1, X0, fault resistance"

```csharp
var fault = Choice("fault", "line to ground", "line to line", "two lines to ground", "all three");
var positive = Knob("X1", 0.5, 5, 2, unit: "ohm", step: 0.5);
var zero = Knob("X0", 0.5, 10, 1, unit: "ohm", step: 0.5);
var path = Knob("fault resistance", 0, 5, 0, unit: "ohm", step: 0.5);

Live([fault, positive, zero, path], v =>
{
    var x1 = v.Exact(positive);
    var bus = new SequenceNetwork(100.Volts(), ComplexImpedance.Of(0, x1), ComplexImpedance.Of(0, x1), ComplexImpedance.Of(0, v.Exact(zero)));
    var kind = v.Option(fault) switch
    {
        "line to ground" => FaultKind.LineToGround,
        "line to line" => FaultKind.LineToLine,
        "two lines to ground" => FaultKind.DoubleLineToGround,
        _ => FaultKind.ThreePhase,
    };
    var result = bus.Fault(kind, v.Exact(path));

    double Size(ComplexExpression z) => Math.Sqrt(Math.Pow(z.Real.EvaluateDouble(), 2) + Math.Pow(z.Imaginary.EvaluateDouble(), 2));
    var lines = result.Currents.Select(Size).ToArray();
    var s = result.SequenceCurrents;
    double[] parts = [Size(s.Zero), Size(s.Positive), Size(s.Negative)];
    for (var i = 0; i < 3; i++) Console.WriteLine($"line {i + 1}: {lines[i]:F2} A");
    Console.WriteLine($"sequence currents 0, 1, 2: {parts[0]:F2}, {parts[1]:F2}, {parts[2]:F2} A");
    Console.WriteLine($"into ground: {Size(result.GroundCurrent):F2} A");
    return StemPlot("current in ampere", ["L1", "L2", "L3", "I0", "I1", "I2"],
        ("phases", lines.Select((a, i) => (1.0 + i, a)).ToArray()), ("sequences", parts.Select((a, i) => (4.0 + i, a)).ToArray()));
})
```
