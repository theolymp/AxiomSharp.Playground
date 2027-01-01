# Populations
Species that feed on each other and the quantities their equations keep.

## Predators and prey go round
Both populations rise and fall for ever on a closed loop, because a quantity of the equations never changes.
level: further
kinds: interactive plot
tags: Lotka-Volterra, predator, prey, phase portrait, invariant
library: Biology.PredatorPrey, Dynamics.DynamicalSystem, Dynamics.CompiledFlow-1, Dynamics.Trajectory-1, Core.Expressions.Var
expect: panel "prey at the start, predators at the start, prey growth"

```csharp
var preyStart = Knob("prey at the start", 0.5, 3, 2, step: 0.25);
var predatorStart = Knob("predators at the start", 0.5, 3, 1, step: 0.25);
var growth = Knob("prey growth", 0.5, 2, 1, step: 0.25);
var x = Var.New();
var y = Var.New();

Live([preyStart, predatorStart, growth], v =>
{
    var model = new PredatorPrey(x, y, preyGrowth: v.Exact(growth), predation: 1, conversion: 1, predatorDeath: 1);
    Console.WriteLine($"never changes: {model.Invariant.Simplify()}  ({model.Verify().Verdict})");
    Console.WriteLine($"both stand still at prey {model.Equilibrium.Prey}, predators {model.Equilibrium.Predator}");
    var flow = model.Equations.Compile<double>();
    var loop = flow.Trajectory(14, (x, v[preyStart]), (y, v[predatorStart]));
    var still = (X: model.Equilibrium.Prey.EvaluateDouble(), Y: model.Equilibrium.Predator.EvaluateDouble());
    var way = Enumerable.Range(0, 281).Select(i => (ScenePoint)(loop.At(i / 20.0, x), loop.At(i / 20.0, y))).ToArray();
    return Animate(7, t =>
    [
        Path([(0, 6.5), (0, 0), (7, 0)], pale: true), Note((6.6, -0.35), "prey"), Note((1, 6.8), "predators"),
        Path(way, Ink.Blue), Mass((still.X, still.Y), 0.08), Mass((loop.At(2 * t, x), loop.At(2 * t, y)), 0.14, Ink.Orange),
        Curve("prey", loop.At(2 * t, x), Ink.Blue), Curve("predators", loop.At(2 * t, y)),
    ], title: "predators over prey");
})
```
