# Equilibrium, acids and solubility
Where reactions come to rest: exact roots of the law of mass action and of the charge balance.

## A titration curve
Sodium hydroxide runs into a weak acid. Turn the strength of the acid and watch the jump shrink.
level: first
kinds: interactive plot
tags: titration, pH, buffer, equivalence point
library: Chemistry.Titration, Chemistry.AqueousSolution, Core.Expressions.Expression
expect: panel "pKa"

```csharp
var strength = Knob("pKa", 2, 10, 5, step: 1);
Live(strength, v =>
{
    // 25 mL of the acid, acid and base both 0.1 mol/L
    var acid = AqueousSolution.Water(Expression.Pow(10, -14)).Acid(1.Over(10).MolesPerLiter(), Expression.Pow(10, -v.Whole(strength)));
    // the volume of base is an explicit formula of the hydrogen ions x, so the curve is drawn from pH to volume
    var titration = new Titration(acid, 25.Milliliters(), 1.Over(10).MolesPerLiter(), WithBase: true);
    // x is in mol/L and the volume comes in m^3: 1000 and 1000000 convert to mol/m^3 and mL
    var added = Numeric(titration.VolumeAt(1000 * x).Value * 1_000_000, x);
    var points = Enumerable.Range(80, 1000).Select(i => i / 80.0)
        .Select(ph => (Added: added(Math.Pow(10, -ph)), Ph: ph)).Where(p => p.Added is >= 0 and <= 50).ToArray();
    double At(double volume) => points.MinBy(p => Math.Abs(p.Added - volume)).Ph;
    Console.WriteLine($"half way, at 12.5 mL: pH {At(12.5):0.0}");
    Console.WriteLine($"all acid used up, at 25 mL: pH {At(25):0.0}");
    return LinePlot("pH over added base (mL)", 0, 50, ("pH", At));
})
```

## A weak acid with letters
The hydrogen ions as a formula in concentration and acid constant, without numbers.
level: further
tags: pH, weak acid, formula, letters
library: Chemistry.AqueousSolution, Core.Expressions.Expression
expect: math "\sqrt"

```csharp
var c = Expression.Variable("c");
var K = Expression.Variable("K");
// water's own ions are left out: the ion product is 0
// c is in mol/L; concentrations go in and come out in mol/m^3
(AqueousSolution.Water(0).Acid(1000 * c, K).HydrogenIons().Value / 1000).Simplify()
```

## Making ammonia
The composition at rest is an exact root of an equation of degree four.
level: further
tags: equilibrium, mass action, ammonia, Haber process
library: Chemistry.Reaction
expect: console "ammonia 1.0858 of at most 2"

```csharp
var state = Reaction.Parse("N2 + H2 <=> NH3").Equilibrium(1, ("N2", 1.MolesPerLiter()), ("H2", 3.MolesPerLiter()));
// the result is in mol/m^3, a thousandth of it is mol/L
var ammonia = (state["NH3"].Value / 1000).Simplify();
Console.WriteLine($"ammonia {ammonia.Evaluate(6).ToDouble():0.0000} of at most 2");
ammonia
```

## Salt keeps silver chloride from dissolving
A little chloride in the water, and thousands of times less silver chloride goes into solution.
level: further
tags: solubility product, common ion, silver chloride
library: Chemistry.Solubility
expect: console "7454 times less"

```csharp
var product = 18.Over(100_000_000_000);
// results are in mol/m^3, a thousandth of them is mol/L
var pure = (Solubility.Molar(product, 1, 1).Value / 1000).Evaluate(15);
var salted = (Solubility.Molar(product, 1, 1, 0.MolesPerLiter(), 1.Over(10).MolesPerLiter()).Value / 1000).Evaluate(15);
Console.WriteLine($"pure water {pure.ToDouble():E3} mol/L, salt water {salted.ToDouble():E3} mol/L");
Console.WriteLine($"{(pure / salted).ToDouble():0} times less");
```
