# Substances and reactions
Formulas, balanced equations and amounts, computed with the chemistry package.

## Balance a redox equation
Permanganate and iron in acid: the smallest whole numbers that keep every atom and every charge.
level: first
tags: balancing, redox, reaction equation, charge
library: Chemistry.Reaction
expect: console "MnO4- + 5 Fe^2+ + 8 H+ -> Mn^2+ + 5 Fe^3+ + 4 H2O"

```csharp
var reaction = Reaction.Parse("MnO4- + Fe^2+ + H+ -> Mn^2+ + Fe^3+ + H2O");
Console.WriteLine(reaction.Balanced());
```

## The periodic table
All 118 elements in their places.
level: first
tags: elements, periodic table, symbols
library: Chemistry.Element
expect: text "Og"

```csharp
Element.PeriodicTable()
```

## Which reactant runs out?
More oxygen gives more water, until the hydrogen is used up. Change both amounts.
level: first
kinds: interactive plot
tags: stoichiometry, limiting reactant, moles, water
library: Chemistry.Reaction
expect: panel "hydrogen"

```csharp
var hydrogen = Knob("hydrogen", 1, 10, 6, unit: "mol", step: 1);
var oxygen = Knob("oxygen", 1, 10, 2, unit: "mol", step: 1);
Live([hydrogen, oxygen], v =>
{
    var water = Reaction.Parse("H2 + O2 -> H2O");
    var run = water.React(("H2", v.Whole(hydrogen).Moles()), ("O2", v.Whole(oxygen).Moles()));
    Console.WriteLine($"used up first: {string.Join(" and ", run.Limiting)}");
    Console.WriteLine($"left over: hydrogen {run["H2"]} mol, oxygen {run["O2"]} mol");
    double Made(int o2) => water.React(("H2", v.Whole(hydrogen).Moles()), ("O2", o2.Moles()))["H2O"].EvaluateDouble();
    return StemPlot("water (mol) over oxygen (mol)",
        ("other amounts", Enumerable.Range(1, 10).Select(i => ((double)i, Made(i))).ToArray()),
        ("your mixture", [(v.Whole(oxygen), Made(v.Whole(oxygen)))]));
})
```

## From percentages to a formula
An analysis gives 40 % carbon, 6.7 % hydrogen and 53.3 % oxygen. That is enough to find the formula.
level: further
tags: empirical formula, analysis, molar mass, glucose
library: Chemistry.Stoichiometry
expect: console "C6H12O6"

```csharp
var found = Stoichiometry.Empirical([("C", 40), ("H", 67.Over(10)), ("O", 533.Over(10))]);
Console.WriteLine($"simplest formula {found.Formula}");
// the molar mass, measured separately, tells how many of these units make a molecule
Console.WriteLine($"with 180 g/mol it is {found.Molecular(180.GramsPerMole())}");
```
