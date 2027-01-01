# Circuits
Resistors, capacitors, coils and amplifiers solved exactly.

## Voltage divider
Two resistors split a source voltage, and every current and power comes out as an exact fraction.
level: first
tags: divider, DC, resistor, power
library: Circuits.Circuit, Circuits.CircuitNode, Circuits.Part
expect: console "output 8 V"

```csharp
Circuit.Nodes(out var vin, out var vout);
var u = Part.VoltageSource(12.Volts());
var r1 = Part.Resistor(1.Kiloohms());   // a plain 1000 means ohms as well
var r2 = Part.Resistor(2.Kiloohms());
// & puts parts in series, the chain reads like the drawing
Circuit divider = [vin & u & Ground, vin & r1 & vout & r2 & Ground];
var dc = divider.SolveDc();
Console.WriteLine($"output {dc.Voltage(vout)} V, source current {dc.Current(r1)} A");
Console.WriteLine($"power of the source {dc.Power(u)} W");
dc.Voltage(vout)
```

## Divider with sliders
Drag the resistors and watch how the output voltage follows their ratio.
level: first
kinds: interactive plot
tags: divider, resistor, slider
library: Circuits.Circuit, Circuits.CircuitNode, Circuits.Part
expect: panel "supply, R1, R2"

```csharp
var supply = Knob("supply", 1, 24, 12, unit: "V", step: 1);
var top = Knob("R1", 100, 10000, 1000, unit: "ohm", step: 100);
var bottom = Knob("R2", 100, 10000, 2000, unit: "ohm", step: 100);
Live([supply, top, bottom], v =>
{
    Circuit.Nodes(out var vin, out var vout);
    var r1 = Part.Resistor(v.Quantity(top));
    Circuit divider = [vin & Part.VoltageSource(v.Quantity(supply)) & Ground, vin & r1 & vout & Part.Resistor(v.Quantity(bottom)) & Ground];
    var dc = divider.SolveDc();
    Console.WriteLine($"output {dc.Voltage(vout)} V at {dc.Current(r1)} A");
    return LinePlot("output voltage over R2 (ohms)", 100, 10000, ("output", ohms => v[supply] * ohms / (ohms + v[top])), ("chosen", _ => v[supply] * v[bottom] / (v[top] + v[bottom])));
})
```

## Parallel resistors
Two resistors side by side share the current, the smaller one takes more.
level: first
kinds: interactive plot
tags: parallel, current divider, resistor
library: Circuits.Circuit, Circuits.CircuitNode, Circuits.Part
expect: panel "R1, R2"

```csharp
var left = Knob("R1", 1, 20, 6, unit: "ohm", step: 1);
var right = Knob("R2", 1, 20, 3, unit: "ohm", step: 1);
Live([left, right], v =>
{
    Circuit.Nodes(out var vin);
    var r1 = Part.Resistor(v.Quantity(left));
    var r2 = Part.Resistor(v.Quantity(right));
    // | puts parts in parallel
    Circuit both = [vin & Part.VoltageSource(12.Volts()) & Ground, vin & (r1 | r2) & Ground];
    var dc = both.SolveDc();
    Console.WriteLine($"through R1: {dc.Current(r1)} A, through R2: {dc.Current(r2)} A");
    Console.WriteLine($"together like one resistor of {v.Exact(left) * v.Exact(right) / (v.Exact(left) + v.Exact(right))} ohms");
    return StemPlot("current (A) through R1 and R2", ("current", [(1, 12 / v[left]), (2, 12 / v[right])]));
})
```

## The source behind a divider
A whole network seen from two terminals is one voltage source and one resistance.
level: further
kinds: interactive plot
tags: thevenin, equivalent source, source resistance
library: Circuits.Circuit, Circuits.CircuitNode, Circuits.Part
expect: panel "supply, R1, R2"

```csharp
var supply = Knob("supply", 1, 24, 12, unit: "V", step: 1);
var top = Knob("R1", 100, 5000, 1000, unit: "ohm", step: 100);
var bottom = Knob("R2", 100, 5000, 2000, unit: "ohm", step: 100);
Live([supply, top, bottom], v =>
{
    Circuit.Nodes(out var vin, out var vout);
    Circuit divider = [vin & Part.VoltageSource(v.Quantity(supply)) & Ground, vin & Part.Resistor(v.Quantity(top)) & vout & Part.Resistor(v.Quantity(bottom)) & Ground];
    var source = divider.TheveninDc(vout, Ground);
    Console.WriteLine($"{source.Voltage} V behind {source.Impedance} ohms");
    double volts = v[supply] * v[bottom] / (v[top] + v[bottom]), inner = v[top] * v[bottom] / (v[top] + v[bottom]);
    return LinePlot("voltage at the output over the load (ohms)", 100, 20000, ("with a load", load => volts * load / (load + inner)), ("without a load", _ => volts));
})
```

## A bridge in balance
When the two sides of a Wheatstone bridge have the same ratio, no current flows across the middle: here at R4 = 2 R3.
level: further
kinds: interactive plot
tags: wheatstone bridge, measurement, balance
library: Circuits.Circuit, Circuits.CircuitNode, Circuits.Part
expect: panel "R3, R4"

```csharp
var third = Knob("R3", 50, 600, 150, unit: "ohm", step: 10);
var across = Knob("R4", 100, 600, 150, unit: "ohm", step: 10);
Live([third, across], v =>
{
    Circuit.Nodes(out var top, out var a, out var b);
    var meter = Part.Resistor(50.Ohms());
    Circuit bridge =
    [
        top & Part.VoltageSource(10.Volts()) & Ground,
        top & Part.Resistor(100.Ohms()) & a & Part.Resistor(200.Ohms()) & Ground,
        top & Part.Resistor(v.Quantity(third)) & b & Part.Resistor(v.Quantity(across)) & Ground,
        a & meter & b,
    ];
    Console.WriteLine($"current through the meter: {bridge.SolveDc().Current(meter)} A");
    return LinePlot("voltage of both sides over R4 (ohms)", 100, 600, ("right side without meter", ohms => 10 * ohms / (v[third] + ohms)), ("left side without meter", _ => 20.0 / 3), ("chosen", _ => 10 * v[across] / (v[third] + v[across])));
})
```

## Low-pass as a formula
The transfer function and the input impedance of an RC low-pass with letters instead of values.
level: first
tags: low-pass, transfer function, letters, RC
library: Core.Expressions.Var, Circuits.Circuit, Circuits.CircuitNode, Circuits.Part, Control.ParametricTransferFunction
expect: console "input impedance"

```csharp
var (U, R, C) = (Var.New(), Var.New(), Var.New());
Circuit.Nodes(out var vin, out var vout);
var supply = Part.VoltageSource(U);
Circuit lowPass = [vin & supply & Ground, vin & Part.Resistor(R) & vout & Part.Capacitor(C) & Ground];
Console.WriteLine($"input impedance {lowPass.InputImpedance(supply)}");
lowPass.ParametricTransferFunction(supply, vout)
```

## RC filter with a slider
The Bode diagram of a low-pass moves with the resistor and the capacitor.
level: first
kinds: interactive plot
tags: low-pass, bode, filter, cutoff
library: Circuits.Circuit, Circuits.CircuitNode, Circuits.Part, Control.TransferFunction
expect: panel "R, C"

```csharp
var resistance = Knob("R", 1, 100, 10, unit: "kohm", log: true, step: 1);
var capacitance = Knob("C", 1, 1000, 100, unit: "nF", log: true, step: 1);
Live([resistance, capacitance], v =>
{
    Circuit.Nodes(out var vin, out var vout);
    var supply = Part.VoltageSource(1.Volts());
    Circuit lowPass = [vin & supply & Ground, vin & Part.Resistor(v.Quantity(resistance)) & vout & Part.Capacitor(v.Quantity(capacitance)) & Ground];
    var corner = 1 / (v.Exact(resistance) * v.Exact(capacitance));
    Console.WriteLine($"corner at {corner.ToDouble():F0} rad/s ({corner.ToDouble() / (2 * Math.PI):F0} Hz)");
    return BodePlot(lowPass.TransferFunction(supply, vout), 10, 1000000);
})
```

## Two filter stages load each other
Chaining two RC low-passes is not the product of the two; an amplifier in between decouples them.
level: further
kinds: interactive plot
tags: loading, cascade, low-pass, op-amp, follower
library: Circuits.Circuit, Circuits.CircuitNode, Circuits.Part, Control.TransferFunction
expect: panel "R2, C2, follower"

```csharp
var resistor = Knob("R2", 0.25, 8, 1, unit: "ohm", log: true, step: 0.25);
var capacitor = Knob("C2", 0.25, 8, 1, unit: "F", log: true, step: 0.25);
var buffer = Switch("follower");
Live([resistor, capacitor, buffer], v =>
{
    // one stage: series resistor, capacitor to ground
    Circuit.Nodes(out var i, out var o);
    Circuit first = [i & Part.Resistor(1.Ohms()) & o & Part.Capacitor(1.Farads()) & Ground];
    Circuit second = [i & Part.Resistor(v.Quantity(resistor)) & o & Part.Capacitor(v.Quantity(capacitor)) & Ground];

    Circuit.Nodes(out var vin, out var vout);
    var supply = Part.VoltageSource(1.Volts());
    var s1 = Part.Block(first, i, o);
    var s2 = Part.Block(second, i, o);
    Circuit chain;
    if (v.On(buffer))
    {
        var op = Part.IdealOpAmp();
        chain = [vin & supply & Ground, vin & s1 & op.Plus, op.Minus & op.Out & s2.A, s2.B & vout];
    }
    else chain = [vin & supply & Ground, vin & s1 & s2 & vout];
    var h = chain.TransferFunction(supply, vout);
    Console.WriteLine($"H(s) = {h}");
    return BodePlot(h, 0.01, 100);
})
```

## Active second-order filter
An amplifier stage with two resistors and two capacitors; with C1 = 2 C2 it is a Butterworth low-pass, above that it peaks.
level: further
kinds: interactive plot
tags: op-amp, sallen-key, butterworth, filter
library: Circuits.Circuit, Circuits.CircuitNode, Circuits.Part, Core.NumberSystems.Rational, Core.Expressions.Expression, Control.TransferFunction
expect: panel "C1, C2"

```csharp
var first = Knob("C1", 0.25, 4, 2, unit: "F", step: 0.25);
var second = Knob("C2", 0.25, 4, 1, unit: "F", step: 0.25);
Live([first, second], v =>
{
    Circuit.Nodes(out var vin, out var mid, out var vout);
    var supply = Part.VoltageSource(1.Volts());
    var op = Part.IdealOpAmp();
    Circuit sallenKey =
    [
        vin & supply & Ground,
        vin & Part.Resistor(1.Ohms()) & mid & Part.Resistor(1.Ohms()) & op.Plus & Part.Capacitor(v.Quantity(second)) & Ground,
        mid & Part.Capacitor(v.Quantity(first)) & vout,
        op.Minus & op.Out & vout,
    ];
    var h = sallenKey.TransferFunction(supply, vout);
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
library: Circuits.Circuit, Circuits.CircuitNode, Circuits.Part, Control.TransferFunction
expect: panel "R, L, C"

```csharp
var resistance = Knob("R", 0.1, 5, 0.5, unit: "ohm", log: true, step: 0.1);
var inductance = Knob("L", 0.2, 4, 1, unit: "H", step: 0.1);
var capacitance = Knob("C", 0.2, 4, 1, unit: "F", step: 0.1);
Live([resistance, inductance, capacitance], v =>
{
    var (r, l, c) = (v.Exact(resistance), v.Exact(inductance), v.Exact(capacitance));
    Circuit.Nodes(out var vin, out var vout);
    var supply = Part.VoltageSource(1.Volts());
    Circuit series = [vin & supply & Ground, vin & Part.Resistor(r) & Part.Inductor(l) & vout & Part.Capacitor(c) & Ground];
    Console.WriteLine($"resonance at {Expression.Sqrt(1 / (l * c)).Simplify()} rad/s, gain there {(Expression.Sqrt(l / c) / r).Simplify()}");
    return BodePlot(series.TransferFunction(supply, vout), 0.1, 10);
})
```

## Power in a coil
A resistor and a coil on an alternating source take real power and reactive power.
level: further
kinds: interactive plot
tags: AC, phasor, impedance, reactive power
library: Circuits.Circuit, Circuits.CircuitNode, Circuits.Part, Circuits.AmplitudeScale
expect: panel "R, L, frequency"

```csharp
var resistance = Knob("R", 1, 10, 3, unit: "ohm", step: 1);
var reactance = Knob("L", 1, 10, 4, unit: "H", step: 1);
var frequency = Knob("frequency", 0.25, 3, 1, unit: "rad/s", step: 0.25);
Live([resistance, reactance, frequency], v =>
{
    Circuit.Nodes(out var vin, out var a);
    var supply = Part.VoltageSource(10.Volts());
    var r = Part.Resistor(v.Quantity(resistance));
    var l = Part.Inductor(v.Quantity(reactance));
    Circuit coil = [vin & supply & Ground, vin & r & a & l & Ground];
    var ac = coil.SolveAc(v.Quantity(frequency), AmplitudeScale.Peak);
    Console.WriteLine($"current {ac.Current(r)} A, real power {ac.ActivePower(r)} W, reactive power {ac.ReactivePower(l)} var");
    var (ohms, henry) = (v[resistance], v[reactance]);
    return LinePlot("power over the frequency (rad/s), 10 V peak", 0.25, 3,
        ("real (W)", w => 50 * ohms / (ohms * ohms + w * w * henry * henry)),
        ("reactive (var)", w => 50 * w * henry / (ohms * ohms + w * w * henry * henry)));
})
```

## A low pass on the mains
A resistor and a capacitor on 230 V, 50 Hz: the solution stays exact, with pi in it.
level: further
kinds: interactive plot
tags: AC, mains, units, low pass, phasor
library: Circuits.Circuit, Circuits.CircuitNode, Circuits.Part, Circuits.AmplitudeScale
expect: panel "R, C, frequency"

```csharp
var resistance = Knob("R", 1, 10, 1, unit: "kohm", step: 1);
var capacitance = Knob("C", 1, 20, 10, unit: "uF", step: 1);
var frequency = Knob("frequency", 10, 100, 50, unit: "Hz", step: 10);
Live([resistance, capacitance, frequency], v =>
{
    Circuit.Nodes(out var vin, out var vout);
    var c = Part.Capacitor(v.Quantity(capacitance));
    Circuit lowPass = [vin & Part.VoltageSource(230.Volts()) & Ground, vin & Part.Resistor(v.Quantity(resistance)) & vout & c & Ground];
    var ac = lowPass.SolveAc(v.Exact(frequency).Hertz(), AmplitudeScale.Rms);
    Console.WriteLine($"angular frequency {ac.AngularFrequency} rad/s");
    Console.WriteLine($"capacitor voltage {ac.Voltage(c)} V");
    double rc = v[resistance] * v[capacitance];
    return LinePlot("voltage (V) over frequency (Hz)", 1, 100,
        ("source", f => 230), ("capacitor", f => 230 / Math.Sqrt(1 + Math.Pow(2 * Math.PI * f * rc, 2))));
})
```

## A transformer by its windings
An ideal transformer turns the voltage down and the current up by the same ratio.
level: further
kinds: interactive plot
tags: transformer, windings, matching
library: Circuits.Circuit, Circuits.CircuitNode, Circuits.Part
expect: panel "ratio, load"

```csharp
var turns = Knob("ratio", 1, 10, 2, step: 1);
var load = Knob("load", 1, 20, 2, unit: "ohm", step: 1);
Live([turns, load], v =>
{
    Circuit.Nodes(out var vin, out var vout);
    var supply = Part.VoltageSource(8.Volts());
    var tr = Part.IdealTransformer(v.Exact(turns));
    Circuit circuit = [vin & supply & Ground, vin & tr.Primary & Ground, vout & tr.Secondary & Ground, vout & Part.Resistor(v.Quantity(load)) & Ground];
    var dc = circuit.SolveDc();
    var n = v.Exact(turns);
    Console.WriteLine($"output {dc.Voltage(vout)} V");
    Console.WriteLine($"the source sees {n * n * v.Exact(load)} ohms and delivers {(-1 * dc.Current(supply)).Simplify()} A");
    return LinePlot("power in the load (W) over the ratio", 1, 10, ("power", r => 64 / (r * r * v[load])), ("chosen", _ => 64 / (v[turns] * v[turns] * v[load])));
})
```

## Tee network as a two-port
A tee of three resistors is described by a matrix, and two tees in a row by the product.
level: advanced
tags: two-port, impedance parameters, cascade, matrix
library: Circuits.Circuit, Circuits.CircuitNode, Circuits.Part, Circuits.TwoPort
expect: console "[[3, 11], [1, 4]]"

```csharp
Circuit.Nodes(out var a, out var b, out var m);
Circuit tee = [a & Part.Resistor(1.Ohms()) & m & Part.Resistor(2.Ohms()) & b, m & Part.Resistor(3.Ohms()) & Ground];
var two = tee.TwoPort((a, Ground), (b, Ground));
Console.WriteLine($"chain matrix of two in a row: {two.Cascade(two).Abcd().Values}");
two.Z().Values
```

## The same stage twice
A circuit becomes a part of another one; nodes and parts inside each copy are read by object.
level: advanced
kinds: interactive plot
tags: block, subcircuit, cascade, op-amp, transfer function
library: Circuits.Circuit, Circuits.CircuitNode, Circuits.Part, Core.NumberSystems.Rational, Control.TransferFunction
expect: panel "R, C"

```csharp
var resistance = Knob("R", 0.5, 4, 1, unit: "ohm", step: 0.5);
var capacitance = Knob("C", 0.5, 4, 2, unit: "F", step: 0.5);
Live([resistance, capacitance], v =>
{
    // one second-order stage, built around an amplifier as a follower
    Circuit.Nodes(out var i, out var mid, out var o);
    var op = Part.IdealOpAmp();
    var r1 = Part.Resistor(v.Quantity(resistance));
    Circuit stage =
    [
        i & r1 & mid & Part.Resistor(v.Quantity(resistance)) & op.Plus & Part.Capacitor(1.Over(2).Farads()) & Ground,
        mid & Part.Capacitor(v.Quantity(capacitance)) & o,
        op.Minus & op.Out & o,
    ];

    Circuit.Nodes(out var vin, out var vout);
    var supply = Part.VoltageSource(1.Volts());
    var s1 = Part.Block(stage, i, o);
    var s2 = Part.Block(stage, i, o);
    Circuit filter = [vin & supply & Ground, vin & s1 & s2 & vout];
    Console.WriteLine($"after the first copy: {filter.TransferFunction(supply, s1.B)}");
    Console.WriteLine($"voltage across r1 of the second copy at DC: {filter.SolveDc().Voltage(s2[r1])}");
    return BodePlot(filter.TransferFunction(supply, vout), 0.05, 20);
})
```

## State space of a resonant circuit
The differential equations of a series RLC circuit written as three matrices.
level: advanced
tags: state space, RLC, matrices
library: Circuits.Circuit, Circuits.CircuitNode, Circuits.Part, Core.NumberSystems.Rational
expect: console "B = [[0], [1]]"

```csharp
Circuit.Nodes(out var vin, out var vout);
Circuit series =
[
    vin & Part.VoltageSource(1.Volts()) & Ground,
    vin & Part.Resistor(2.Ohms()) & Part.Inductor(1.Henries()) & vout & Part.Capacitor(1.Over(5).Farads()) & Ground,
];
var model = series.ToStateSpace(voltages: [vout]);
Console.WriteLine($"B = {model.Model.B}, C = {model.Model.C}");
model.Model.A
```

## A netlist for a circuit simulator
The same circuit written as a SPICE netlist with exact part values.
level: further
tags: SPICE, netlist, export
library: Core.NumberSystems.Rational, Circuits.Circuit, Circuits.CircuitNode, Circuits.Part
expect: text "R1 vin vout 1500"

```csharp
Circuit.Nodes(out var vin, out var vout);
Circuit lowPass = [vin & Part.VoltageSource(5.Volts()) & Ground, vin & Part.Resistor(1500.Ohms()) & vout & Part.Capacitor(1.Microfarads()) & Ground];
lowPass.ToSpice(new() { Analyses = [".ac dec 10 1 100k"] }).Code
```

## A transfer function as an analog model
The exact transfer function of a low-pass becomes a Verilog-A block.
level: advanced
tags: verilog-a, export, transfer function
library: Core.NumberSystems.Rational, Circuits.Circuit, Circuits.CircuitNode, Circuits.Part, Control.TransferFunction
expect: text "laplace_nd"

```csharp
Circuit.Nodes(out var vin, out var vout);
var supply = Part.VoltageSource(5.Volts());
Circuit lowPass = [vin & supply & Ground, vin & Part.Resistor(1500.Ohms()) & vout & Part.Capacitor(1.Microfarads()) & Ground];
lowPass.TransferFunction(supply, vout).ToVerilogA("lowpass")
```
