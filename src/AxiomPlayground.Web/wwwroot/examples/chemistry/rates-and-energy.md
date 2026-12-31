# Rates, heat and cells
How fast a reaction runs, how much energy it gives and which voltage it drives.

## A substance that comes and goes
A turns into B and B into C: the middle one rises, peaks and fades.
level: first
kinds: interactive plot
tags: kinetics, consecutive reaction, intermediate, rate constant
library: Chemistry.Kinetics, Units.Core.Quantity, Core.Expressions.Expression
expect: panel "first step"

```csharp
var first = Knob("first step", 1, 10, 2, step: 1);
var second = Knob("second step", 1, 10, 1, step: 1);
Live([first, second], v =>
{
    // one mole per litre of A at the start, rate constants in 1/s, the time x in seconds
    var s = Kinetics.Consecutive(1.MolesPerLiter(), new Quantity(v.Whole(first), "1/s"), new Quantity(v.Whole(second), "1/s"), x);
    Console.WriteLine($"B peaks at t = {s.PeakTime.Evaluate(8).ToDouble():0.000}");
    // the values are in mol/m^3, a thousandth of that is mol/L
    Func<double, double> PerLiter(Expression c) => Numeric(c / 1000, x);
    return LinePlot("concentration in mol/L over time in s", 0, 4, ("A", PerLiter(s.A.Value)), ("B", PerLiter(s.B.Value)), ("C", PerLiter(s.C.Value)));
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
    ("C + O2 -> CO2", (-394).KilojoulesPerMole()), ("2 CO + O2 -> 2 CO2", (-566).KilojoulesPerMole()));
Console.WriteLine($"take the known reactions {string.Join(" and ", result.Factors)} times");
// the value comes in J/mol
Console.WriteLine($"{result.Reaction}: {(result.Value.Value / 1000).Simplify()} kJ per mole of this reaction");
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
    var volts = Electrochemistry.Nernst(11.Over(10).Volts(), 2, Expression.Pow(10, x), v.Whole(temperature).Kelvin()).Value;
    Console.WriteLine($"a hundred times as much zinc: {Numeric(volts, x)(2):0.0000} V");
    return LinePlot("voltage over the power of ten", -6, 6, ("volts", Numeric(volts, x)));
})
```
