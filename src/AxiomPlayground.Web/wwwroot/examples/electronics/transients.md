# Switching and lines
What happens after a switch closes, on a chip, in a wire and on a long line.

## Half way after RC ln 2
The exact time an RC circuit needs to reach half of a step, with letters.
level: first
tags: step response, RC, rise time, delay
library: Core.Expressions.Var, Circuits.Circuit, Circuits.CircuitNode, Circuits.Part
expect: text "ln(2)"

```csharp
var (U, R, C) = (Var.New(), Var.New(), Var.New());
Circuit.Nodes(out var vin, out var vout);
Circuit lowPass = [vin & Part.VoltageSource(U) & Ground, vin & Part.Resistor(R) & vout & Part.Capacitor(C) & Ground];
var response = lowPass.SolveTransient(t);
Console.WriteLine($"from 10 % to 90 %: {response.RiseTime(vout)}");
response.TimeToReach(vout, U / 2)
```

## Ringing after a switch
The step answer of a series RLC circuit swings more the smaller the damping ratio R/2 sqrt(C/L) is.
level: further
kinds: interactive plot
tags: transient, RLC, overshoot, step response
library: Circuits.Circuit, Circuits.CircuitNode, Circuits.Part, Control.TransferFunction
expect: panel "R, L, C"

```csharp
var resistance = Knob("R", 0.2, 4, 0.6, unit: "ohm", step: 0.1);
var inductance = Knob("L", 0.2, 4, 1, unit: "H", step: 0.1);
var capacitance = Knob("C", 0.2, 4, 1, unit: "F", step: 0.1);
Live([resistance, inductance, capacitance], v =>
{
    var (r, l, c) = (v.Exact(resistance), v.Exact(inductance), v.Exact(capacitance));
    Circuit.Nodes(out var vin, out var vout);
    var supply = Part.VoltageSource(1.Volts());
    Circuit series = [vin & supply & Ground, vin & Part.Resistor(r) & Part.Inductor(l) & vout & Part.Capacitor(c) & Ground];
    Console.WriteLine($"damping ratio {(r / 2 * Expression.Sqrt(c / l)).Simplify()}");
    return StepPlot(series.TransferFunction(supply, vout), 20);
})
```

## Two capacitors share their charge
Joining a charged and an empty capacitor moves charge in an instant before the slow discharge starts.
level: advanced
kinds: interactive plot
tags: initial value, impulse, charge, capacitor
library: Circuits.Circuit, Circuits.CircuitNode, Circuits.Part
expect: panel "C1, C2, start voltage"

```csharp
var charged = Knob("C1", 0.5, 4, 1, unit: "F", step: 0.5);
var empty = Knob("C2", 0.5, 4, 2, unit: "F", step: 0.5);
var before = Knob("start voltage", 1, 12, 3, unit: "V", step: 1);
Live([charged, empty, before], v =>
{
    Circuit.Nodes(out var a);
    Circuit sharing =
    [
        a & Part.Capacitor(v.Quantity(charged), initialVoltage: v.Quantity(before)) & Ground,
        a & Part.Capacitor(v.Quantity(empty)) & Ground,
        a & Part.Resistor(1.Ohms()) & Ground,
    ];
    var response = sharing.SolveTransient(t);
    Console.WriteLine($"voltage right after joining: {response.InitialVoltage(a)}");
    Console.WriteLine($"then: {response.Voltage(a)}");
    var (c1, c2) = (v[charged], v[empty]);
    return LinePlot("voltage after joining, over time (s)", 0, 10, ("voltage", s => v[before] * c1 / (c1 + c2) * Math.Exp(-s / (c1 + c2))));
})
```

## Delay of a long wire
The Elmore estimate of an RC ladder lies above the time at which half of the step really arrives.
level: advanced
kinds: interactive plot
tags: elmore delay, RC tree, wire, estimate
library: Circuits.Circuit, Circuits.CircuitNode, Circuits.RcTree
expect: panel "R2, C2"

```csharp
var resistance = Knob("R2", 1, 10, 1, unit: "ohm", step: 1);
var capacitance = Knob("C2", 1, 10, 1, unit: "F", step: 1);
Live([resistance, capacitance], v =>
{
    Circuit.Nodes(out var source, out var a, out var b);
    RcTree wire = [new(a, source, 1.Ohms(), 1.Farads()), new(b, a, v.Quantity(resistance), v.Quantity(capacitance))];
    var half = wire.HalfTime(b, digits: 8);
    Console.WriteLine($"Elmore estimate: {wire.ElmoreDelay(b)} s");
    Console.WriteLine($"half of the step arrives after {half.ToDouble():F3} s");
    return (object)StemPlot("seconds: Elmore estimate at 1, half level at 2", ("delay", [(1, 1 + v[capacitance] + v[resistance] * v[capacitance]), (2, half.ToDouble())]));
})
```

## Echoes on a cable
A step on a mismatched line runs back and forth and creeps towards its final value.
level: further
kinds: interactive plot
tags: transmission line, reflection, bounce diagram
library: Circuits.TransmissionLine, Core.Expressions.Expression
expect: panel "source, load"

```csharp
var source = Knob("source", 0, 150, 25, unit: "ohm", step: 5);
var load = Knob("load", 5, 500, 100, unit: "ohm", step: 5);
Live([source, load], v =>
{
    var line = new TransmissionLine(impedance: 50.Ohms(), delay: 1.Seconds());
    var response = line.Drive(10.Volts(), sourceResistance: v.Quantity(source), load: v.Quantity(load));
    Console.WriteLine($"load voltage {line.Drive(10.Volts(), v.Quantity(source), v.Quantity(load)).Table(1)[0].LoadVoltage} V after the first arrival");
    return response;
})
```

## Terminating a line at the source
A source matched to the line sends half the step, and the open end doubles it at once.
level: further
tags: series termination, matching, transmission line
library: Circuits.TransmissionLine, Circuits.LineEnd
expect: console "33 ohms"

```csharp
var line = new TransmissionLine(50.Ohms(), 1.Seconds());
Console.WriteLine($"series resistor for a driver with 17 ohms: {line.SeriesTermination(17.Ohms())} ohms");
var response = line.Drive(5.Volts(), (17 + 33).Ohms(), LineEnd.Open);
foreach (var step in response.Table(3)) Console.WriteLine($"time {step.Time}: source {step.SourceVoltage} V, load {step.LoadVoltage} V");
```

## Quarter wave matching
A quarter wave of line turns a mismatched load into a different impedance.
level: advanced
tags: impedance matching, quarter wave, reflection
library: Circuits.TransmissionLine, Calculus.ComplexExpression, Core.NumberSystems.Rational
expect: console "2/5"

```csharp
var line = new TransmissionLine(50.Ohms(), 1.Seconds());
var load = new ComplexExpression(100, 50);
Console.WriteLine($"reflection at the load: {line.Reflection(load)}");
line.InputImpedance(load, new Rational(1, 4))
```
