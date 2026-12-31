# Equations in space and time
Heat and waves computed step by step on a grid.

## A vibrating string
A string let go in the shape of half a sine hangs on the other side after half a period.
level: advanced
kinds: plot
tags: wave equation, finite differences, string
library: NumericalAnalysis.WaveEquations, Core.Expressions.Expression, Calculus.EndCondition
expect: plot "after half a period"

```csharp
var u = AxiomSharp.NumericalAnalysis.WaveEquations.Solve(x, t, 0, 1, until: 1, Expression.Sin(Expression.Pi * x), 0,
    AxiomSharp.Calculus.EndCondition.Dirichlet(0), AxiomSharp.Calculus.EndCondition.Dirichlet(0), cells: 40, steps: 40);
LinePlot("string at the start and after half a period", 0, 1, ("start", s => u.At(s, 0)), ("later", s => u.At(s, 1)))
```

## Heat that leaks away
A warm bar cools towards zero, faster where the material conducts better.
level: advanced
kinds: plot
tags: heat equation, parabolic, finite differences
library: NumericalAnalysis.ParabolicEquations, Core.Expressions.Expression, Calculus.EndCondition
expect: plot "temperature along the bar"

```csharp
var u = AxiomSharp.NumericalAnalysis.ParabolicEquations.Solve(x, t, 0, 1, until: 1, Expression.Sin(Expression.Pi * x),
    AxiomSharp.Calculus.EndCondition.Dirichlet(0), AxiomSharp.Calculus.EndCondition.Dirichlet(0), a: 1 + x, cells: 40, steps: 40);
LinePlot("temperature along the bar", 0, 1, ("start", s => u.At(s, 0)), ("at 0.1", s => u.At(s, 0.1)), ("at 0.3", s => u.At(s, 0.3)))
```
