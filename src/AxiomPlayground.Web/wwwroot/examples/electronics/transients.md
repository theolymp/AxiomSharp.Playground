# Switching and lines
What happens after a switch closes, on a chip, in a wire and on a long line.

## Half way after RC ln 2
The exact time an RC circuit needs to reach half of a step, with letters.
level: first
tags: step response, RC, rise time, delay
library: Core.Expressions.Expression, Circuits.Circuit, Circuits.VoltageSource, Circuits.Resistor, Circuits.Capacitor
expect: text "ln(2)"

```csharp
var (u, r, c) = (Expression.Variable("U"), Expression.Variable("R"), Expression.Variable("C"));
Circuit lowPass = [new VoltageSource("U", "in", "0", u), new Resistor("R", "in", "out", r), new Capacitor("C", "out", "0", c)];
var response = lowPass.SolveTransient(t);
Console.WriteLine($"from 10 % to 90 %: {response.RiseTime("out")}");
response.TimeToReach("out", u / 2)
```

## Ringing after a switch
The step answer of a series RLC circuit swings more the smaller the damping ratio R/2 sqrt(C/L) is.
level: further
kinds: interactive plot
tags: transient, RLC, overshoot, step response
library: Circuits.Circuit, Circuits.VoltageSource, Circuits.Resistor, Circuits.Inductor, Circuits.Capacitor, Control.TransferFunction
expect: panel "R, L, C"

```csharp
var resistance = Knob("R", 0.2, 4, 0.6, unit: "ohm", step: 0.1);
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
    Console.WriteLine($"damping ratio {(r / 2 * Expression.Sqrt(c / l)).Simplify()}");
    return StepPlot(series.TransferFunction("U", "out"), 20);
})
```

## Two capacitors share their charge
Joining a charged and an empty capacitor moves charge in an instant before the slow discharge starts.
level: advanced
tags: initial value, impulse, charge, capacitor
library: Circuits.Circuit, Circuits.Capacitor, Circuits.Resistor
expect: console "voltage right after joining: 1"

```csharp
Circuit sharing = [new Capacitor("C1", "a", "0", 1) { InitialVoltage = 3 }, new Capacitor("C2", "a", "0", 2), new Resistor("R", "a", "0", 1)];
var response = sharing.SolveTransient(t);
Console.WriteLine($"voltage right after joining: {response.InitialVoltage("a")}");
response.Voltage("a")
```

## Delay of a long wire
The Elmore estimate of an RC ladder lies above the time at which half of the step really arrives.
level: advanced
tags: elmore delay, RC tree, wire, estimate
library: Circuits.RcTree
expect: console "Elmore estimate: 3"

```csharp
RcTree wire = [new("a", "in", 1, 1), new("b", "a", 1, 1)];
Console.WriteLine($"Elmore estimate: {wire.ElmoreDelay("b")}");
wire.HalfTime("b", digits: 8)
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
    var line = new TransmissionLine(impedance: 50, delay: 1);
    var response = line.Drive(10, sourceResistance: (Expression)v.Exact(source), load: v.Whole(load));
    Console.WriteLine($"load voltage {line.Drive(10, v.Whole(source), v.Whole(load)).Table(1)[0].LoadVoltage} V after the first arrival");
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
var line = new TransmissionLine(50, 1);
Console.WriteLine($"series resistor for a driver with 17 ohms: {line.SeriesTermination(outputResistance: 17)} ohms");
var response = line.Drive(5, 17 + 33, LineEnd.Open);
foreach (var step in response.Table(3)) Console.WriteLine($"time {step.Time}: source {step.SourceVoltage} V, load {step.LoadVoltage} V");
```

## Quarter wave matching
A quarter wave of line turns a mismatched load into a different impedance.
level: advanced
tags: impedance matching, quarter wave, reflection
library: Circuits.TransmissionLine, Calculus.ComplexExpression, Core.NumberSystems.Rational
expect: console "2/5"

```csharp
var line = new TransmissionLine(50, 1);
var load = new ComplexExpression(100, 50);
Console.WriteLine($"reflection at the load: {line.Reflection(load)}");
line.InputImpedance(load, new Rational(1, 4))
```
