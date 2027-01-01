# Enzymes
How fast an enzyme works, what slows it down and where the formulas come from.

## An inhibitor slows an enzyme
A competitive inhibitor is overcome by more substrate; an uncompetitive one lowers the top speed as well.
level: first
kinds: interactive plot
tags: Michaelis-Menten, inhibition, competitive, uncompetitive, kinetics
library: Biology.MichaelisMentenLaw, Core.Expressions.Var, Units.Quantities.Si-1, Biology.ReactionVelocity, Units.Quantities.Concentration
expect: panel "inhibitor, type, binding constant"

```csharp
var inhibitor = Knob("inhibitor", 0, 2, 0.5, unit: "mol/L", step: 0.1);
var kind = Choice("type", "competitive", "uncompetitive");
var binding = Knob("binding constant", 0.1, 2, 0.5, unit: "mol/L", step: 0.1);
var s = Var.New();

Live([inhibitor, kind, binding], v =>
{
    Si<ReactionVelocity> top = 2;                        // mol/(m^3 s)
    var half = 0.5.MolesPerLiter();
    var free = new MichaelisMentenLaw(top, half);
    Si<Concentration> constant = v.Quantity(binding);
    var slowed = v.Option(kind) == "competitive"
        ? new MichaelisMentenLaw(top, half, competitive: constant)
        : new MichaelisMentenLaw(top, half, uncompetitive: constant);
    Si<Concentration> amount = v.Quantity(inhibitor);
    Console.WriteLine($"{slowed}");
    Console.WriteLine($"half speed without the inhibitor at {free.SubstrateFor(1).Value} mol/m^3");
    Console.WriteLine($"speed at 500 mol/m^3: {free.Velocity(500).Value} without, {slowed.Velocity(500, amount).Value} with");

    var without = Numeric(free.Velocity((Si<Concentration>)s).Value, s);
    var with = Numeric(slowed.Velocity((Si<Concentration>)s, amount).Value, s);
    return LinePlot("speed over the substrate in mol/m^3", 0, 5000, ("without", without), ("with inhibitor", with));
})
```

## Derive a rate law
Write down the steps of a mechanism; the King-Altman method turns them into the formula for the speed.
level: advanced
tags: enzyme, King-Altman, steady state, mechanism
library: Biology.EnzymeMechanism, Biology.EnzymeState, Biology.EnzymeStep, Biology.Ligand, Biology.Rates, Core.Expressions.Var, Units.Quantities.Si-1, Units.Quantities.Concentration
expect: math "1000 s + 150"

```csharp
var free = EnzymeState.New();
var bound = EnzymeState.New();
var s = Var.New();
var substrate = Ligand.Substrate((Si<Concentration>)s);
var product = Ligand.Product();
var mechanism = new EnzymeMechanism(
    EnzymeStep.Binding(free, bound, substrate, Rates.PerMolarSecond(1_000_000)),
    EnzymeStep.Step(bound, free, 100),
    EnzymeStep.Step(bound, free, 50).Releasing(product));
mechanism.SteadyState(1).Velocity().Value
```
