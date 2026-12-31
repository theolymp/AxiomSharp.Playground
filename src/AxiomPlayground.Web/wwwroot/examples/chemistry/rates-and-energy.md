# Rates, heat and cells
How fast a reaction runs, how much energy it gives and which voltage it drives.

## A substance that comes and goes
A turns into B and B into C: the middle one rises, peaks and fades.
level: first
kinds: interactive plot
tags: kinetics, consecutive reaction, intermediate, rate constant
library: Chemistry.Kinetics
expect: panel "first step"

```csharp
var first = Knob("first step", 1, 10, 2, step: 1);
var second = Knob("second step", 1, 10, 1, step: 1);
Live([first, second], v =>
{
    var s = Kinetics.Consecutive(1, v.Whole(first), v.Whole(second), x);
    Console.WriteLine($"B peaks at t = {s.PeakTime.Evaluate(8).ToDouble():0.000}");
    return LinePlot("concentration over time", 0, 4, ("A", Numeric(s.A, x)), ("B", Numeric(s.B, x)), ("C", Numeric(s.C, x)));
})
```

## A mechanism solved exactly
Write down the steps, and the concentrations come out as functions of time.
level: advanced
tags: mechanism, differential equation, reversible reaction
library: Chemistry.Mechanism
expect: math "e^"

```csharp
var mechanism = new Mechanism(("A -> B", 3), ("B -> A", 1), ("B -> C", 2));
mechanism.Solve(t, ("A", 1))["C"]
```

## Heat that cannot be measured
Burning carbon to carbon monoxide always makes some dioxide too. Two other reactions give the value.
level: first
tags: Hess's law, enthalpy, combustion
library: Chemistry.Thermochemistry
expect: console "-222 kJ"

```csharp
var result = Thermochemistry.Hess("2 C + O2 -> 2 CO",
    ("C + O2 -> CO2", -394), ("2 CO + O2 -> 2 CO2", -566));
Console.WriteLine($"take the known reactions {string.Join(" and ", result.Factors)} times");
Console.WriteLine($"{result.Reaction}: {result.Value} kJ");
```

## The voltage of a cell
Zinc and copper give 1.1 volts, a little more or less with the concentrations and the temperature.
level: further
kinds: interactive plot
tags: Nernst equation, Daniell cell, voltage, concentration
library: Chemistry.Electrochemistry, Core.Expressions.Expression
expect: panel "temperature"

```csharp
var temperature = Knob("temperature", 273, 373, 298, unit: "K", step: 1);
Live(temperature, v =>
{
    // zinc is 10^x times as concentrated as copper; two electrons pass
    var volts = Electrochemistry.Nernst(11.Over(10), 2, Expression.Pow(10, x), v.Whole(temperature));
    Console.WriteLine($"a hundred times as much zinc: {Numeric(volts, x)(2):0.0000} V");
    return LinePlot("voltage over the power of ten", -6, 6, ("volts", Numeric(volts, x)));
})
```
