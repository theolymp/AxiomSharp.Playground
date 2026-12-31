# Circuits
Resistors, capacitors, coils and amplifiers solved exactly.

## Voltage divider
Two resistors split a source voltage, and every current and power comes out as an exact fraction.
level: first
tags: divider, DC, resistor, power
library: Circuits.Circuit, Circuits.VoltageSource, Circuits.Resistor
expect: console "output 8 V"

```csharp
Circuit divider = [new VoltageSource("U", "in", "0", 12), new Resistor("R1", "in", "out", 1000), new Resistor("R2", "out", "0", 2000)];
var dc = divider.SolveDc();
Console.WriteLine($"output {dc.Voltage("out")} V, source current {dc.Current("R1")} A");
Console.WriteLine($"power of the source {dc.Power("U")} W");
dc.Voltage("out")
```

## Divider with sliders
Drag the resistors and watch how the output voltage follows their ratio.
level: first
kinds: interactive plot
tags: divider, resistor, slider
library: Circuits.Circuit, Circuits.VoltageSource, Circuits.Resistor
expect: panel "R1, R2"

```csharp
var top = Knob("R1", 100, 10000, 1000, unit: "ohm", step: 100);
var bottom = Knob("R2", 100, 10000, 2000, unit: "ohm", step: 100);
Live([top, bottom], v =>
{
    Circuit divider = [new VoltageSource("U", "in", "0", 12), new Resistor("R1", "in", "out", v.Exact(top)), new Resistor("R2", "out", "0", v.Exact(bottom))];
    var dc = divider.SolveDc();
    Console.WriteLine($"output {dc.Voltage("out")} V at {dc.Current("R1")} A");
    return LinePlot("output voltage over R2 (ohms)", 100, 10000, ("output", ohms => 12 * ohms / (ohms + v[top])), ("chosen", _ => 12 * v[bottom] / (v[top] + v[bottom])));
})
```

## The source behind a divider
A whole network seen from two terminals is one voltage source and one resistance.
level: further
tags: thevenin, equivalent source, source resistance
library: Circuits.Circuit, Circuits.VoltageSource, Circuits.Resistor
expect: text "8 V behind 2000/3 ohms"

```csharp
Circuit divider = [new VoltageSource("U", "in", "0", 12), new Resistor("R1", "in", "out", 1000), new Resistor("R2", "out", "0", 2000)];
var source = divider.TheveninDc("out", "0");
$"{source.Voltage} V behind {source.Impedance} ohms"
```

## A bridge in balance
When the two sides of a Wheatstone bridge have the same ratio, no current flows across the middle.
level: further
kinds: interactive plot
tags: wheatstone bridge, measurement, balance
library: Circuits.Circuit, Circuits.VoltageSource, Circuits.Resistor
expect: panel "R4"

```csharp
var across = Knob("R4", 100, 600, 150, unit: "ohm", step: 10);
Live(across, v =>
{
    Circuit bridge =
    [
        new VoltageSource("U", "top", "0", 10),
        new Resistor("R1", "top", "a", 100), new Resistor("R2", "a", "0", 200),
        new Resistor("R3", "top", "b", 150), new Resistor("R4", "b", "0", v.Exact(across)),
        new Resistor("M", "a", "b", 50),
    ];
    Console.WriteLine($"current through the meter: {bridge.SolveDc().Current("M")} A");
    return LinePlot("voltage of both sides over R4 (ohms)", 100, 600, ("right side without meter", ohms => 10 * ohms / (150 + ohms)), ("left side without meter", _ => 20.0 / 3), ("chosen", _ => 10 * v[across] / (150 + v[across])));
})
```

## Low-pass as a formula
The transfer function and the input impedance of an RC low-pass with letters instead of values.
level: first
tags: low-pass, transfer function, letters, RC
library: Core.Expressions.Expression, Circuits.Circuit, Circuits.VoltageSource, Circuits.Resistor, Circuits.Capacitor, Control.ParametricTransferFunction
expect: console "input impedance"

```csharp
var (u, r, c) = (Expression.Variable("U"), Expression.Variable("R"), Expression.Variable("C"));
Circuit lowPass = [new VoltageSource("U", "in", "0", u), new Resistor("R", "in", "out", r), new Capacitor("C", "out", "0", c)];
Console.WriteLine($"input impedance {lowPass.InputImpedance("U")}");
lowPass.ParametricTransferFunction("U", "out")
```

## RC filter with a slider
The Bode diagram of a low-pass moves with the resistor and the capacitor.
level: first
kinds: interactive plot
tags: low-pass, bode, filter, cutoff
library: Circuits.Circuit, Circuits.VoltageSource, Circuits.Resistor, Circuits.Capacitor, Control.TransferFunction
expect: panel "R, C"

```csharp
var resistance = Knob("R", 1, 100, 10, unit: "kohm", log: true, step: 1);
var capacitance = Knob("C", 1, 1000, 100, unit: "nF", log: true, step: 1);
Live([resistance, capacitance], v =>
{
    Circuit lowPass =
    [
        new VoltageSource("U", "in", "0", 1), new Resistor("R", "in", "out", v.Exact(resistance)),
        new Capacitor("C", "out", "0", v.Exact(capacitance)),
    ];
    var corner = 1 / (v.Exact(resistance) * v.Exact(capacitance));
    Console.WriteLine($"corner at {corner.ToDouble():F0} rad/s ({corner.ToDouble() / (2 * Math.PI):F0} Hz)");
    return BodePlot(lowPass.TransferFunction("U", "out"), 10, 1000000);
})
```

## Active second-order filter
An amplifier stage with two resistors and two capacitors; with C1 = 2 C2 it is a Butterworth low-pass, above that it peaks.
level: further
kinds: interactive plot
tags: op-amp, sallen-key, butterworth, filter
library: Circuits.Circuit, Circuits.VoltageSource, Circuits.Resistor, Circuits.Capacitor, Core.NumberSystems.Rational, Core.Expressions.Expression, Circuits.IdealOpAmp, Control.TransferFunction
expect: panel "C1, C2"

```csharp
var first = Knob("C1", 0.25, 4, 2, unit: "F", step: 0.25);
var second = Knob("C2", 0.25, 4, 1, unit: "F", step: 0.25);
Live([first, second], v =>
{
    Circuit sallenKey =
    [
        new VoltageSource("U", "in", "0", 1), new Resistor("R1", "in", "a", 1), new Resistor("R2", "a", "b", 1),
        new Capacitor("C1", "a", "out", v.Exact(first)), new Capacitor("C2", "b", "0", v.Exact(second)),
        new IdealOpAmp("A", "b", "out", "out"),
    ];
    var h = sallenKey.TransferFunction("U", "out");
    var q = Expression.Sqrt(v.Exact(first) / v.Exact(second)) / 2;
    Console.WriteLine($"H(s) = {h}");
    Console.WriteLine($"Q = {q.Simplify()}, Butterworth at C1 = 2 C2");
    return BodePlot(h, 0.05, 20);
})
```

## Resonance of a series circuit
A small resistance makes the peak of an RLC circuit high and narrow.
level: further
kinds: interactive plot
tags: resonance, RLC, quality factor, peak
library: Circuits.Circuit, Circuits.VoltageSource, Circuits.Resistor, Circuits.Inductor, Circuits.Capacitor, Control.TransferFunction
expect: panel "R, L, C"

```csharp
var resistance = Knob("R", 0.1, 5, 0.5, unit: "ohm", log: true, step: 0.1);
var inductance = Knob("L", 0.2, 4, 1, unit: "H", step: 0.1);
var capacitance = Knob("C", 0.2, 4, 1, unit: "F", step: 0.1);
Live([resistance, inductance, capacitance], v =>
{
    var (r, l, c) = (v.Exact(resistance), v.Exact(inductance), v.Exact(capacitance));
    Circuit series =
    [
        new VoltageSource("U", "in", "0", 1), new Resistor("R", "in", "a", r),
        new Inductor("L", "a", "out", l), new Capacitor("C", "out", "0", c),
    ];
    Console.WriteLine($"resonance at {Expression.Sqrt(1 / (l * c)).Simplify()} rad/s, gain there {(Expression.Sqrt(l / c) / r).Simplify()}");
    return BodePlot(series.TransferFunction("U", "out"), 0.1, 10);
})
```

## Power in a coil
A resistor and a coil on an alternating source take real power and reactive power.
level: further
tags: AC, phasor, impedance, reactive power
library: Circuits.Circuit, Circuits.VoltageSource, Circuits.Resistor, Circuits.Inductor, Circuits.AmplitudeScale
expect: console "real power 6 W, reactive power 8 var"

```csharp
Circuit coil = [new VoltageSource("U", "in", "0", 10), new Resistor("R", "in", "a", 3), new Inductor("L", "a", "0", 4)];
var ac = coil.SolveAc(1, AmplitudeScale.Peak);
Console.WriteLine($"current {ac.Current("R")} A, real power {ac.ActivePower("R")} W, reactive power {ac.ReactivePower("L")} var");
ac.InputImpedance("U")
```

## Tee network as a two-port
A tee of three resistors is described by a matrix, and two tees in a row by the product.
level: advanced
tags: two-port, impedance parameters, cascade, matrix
library: Circuits.Circuit, Circuits.Resistor, Circuits.TwoPort
expect: console "[[3, 11], [1, 4]]"

```csharp
Circuit tee = [new Resistor("R1", "a", "m", 1), new Resistor("R2", "b", "m", 2), new Resistor("R3", "m", "0", 3)];
var two = tee.TwoPort(("a", "0"), ("b", "0"));
Console.WriteLine($"chain matrix of two in a row: {two.Cascade(two).Abcd().Values}");
two.Z().Values
```

## State space of a resonant circuit
The differential equations of a series RLC circuit written as three matrices.
level: advanced
tags: state space, RLC, matrices
library: Circuits.Circuit, Circuits.VoltageSource, Circuits.Resistor, Circuits.Inductor, Circuits.Capacitor, Core.NumberSystems.Rational
expect: console "B = [[0], [1]]"

```csharp
Circuit series =
[
    new VoltageSource("U", "in", "0", 1), new Resistor("R", "in", "a", 2),
    new Inductor("L", "a", "out", 1), new Capacitor("C", "out", "0", new Rational(1, 5)),
];
var model = series.ToStateSpace(voltages: ["out"]);
Console.WriteLine($"B = {model.Model.B}, C = {model.Model.C}");
model.Model.A
```

## A netlist for a circuit simulator
The same circuit written as a SPICE netlist with exact part values.
level: further
tags: SPICE, netlist, export
library: Circuits.Circuit, Circuits.VoltageSource, Circuits.Resistor, Circuits.Capacitor, Core.NumberSystems.Rational
expect: text "R1 in out 1500"

```csharp
Circuit lowPass = [new VoltageSource("V1", "in", "0", 5), new Resistor("R1", "in", "out", 1500), new Capacitor("C1", "out", "0", new Rational(1, 1000000))];
lowPass.ToSpice(new() { Analyses = [".ac dec 10 1 100k"] }).Code
```

## A transfer function as an analog model
The exact transfer function of a low-pass becomes a Verilog-A block.
level: advanced
tags: verilog-a, export, transfer function
library: Circuits.Circuit, Circuits.VoltageSource, Circuits.Resistor, Circuits.Capacitor, Core.NumberSystems.Rational, Control.TransferFunction
expect: text "laplace_nd"

```csharp
Circuit lowPass = [new VoltageSource("V1", "in", "0", 5), new Resistor("R1", "in", "out", 1500), new Capacitor("C1", "out", "0", new Rational(1, 1000000))];
lowPass.TransferFunction("V1", "out").ToVerilogA("lowpass")
```
