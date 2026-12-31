# Calculus of variations
Which curve makes a quantity as small as possible.

## The fastest slide
Along a cycloid, the fastest way down, one quantity stays the same at every point.
level: advanced
tags: brachistochrone, cycloid, first integral, Euler-Lagrange
library: Calculus.Variational, Calculus.VariationalProblem, Calculus.FirstIntegral, Core.NumberSystems.Rational
expect: console "-0.707107"

```csharp
// time of a slide from rest; y points down, dy is the slope
var time = Variational.Functional((x, y, dy) => Sqrt((1 + dy * dy) / y));
var kept = time.FirstIntegrals()[0];
// points of the cycloid x = t - sin t, y = 1 - cos t
Rational Near(double value) => (Rational)(long)Math.Round(value * 1e9) / 1_000_000_000;
foreach (var s in new[] { 0.5, 1.5, 2.5 })
{
    var there = kept.Value.Evaluate(("y", Near(1 - Math.Cos(s))), ("dy", Near(Math.Sin(s) / (1 - Math.Cos(s)))));
    Console.WriteLine($"at t = {s}: {there.ToDouble():F6}");
}
kept.Value
```

## The shape of a hanging chain
Lowest centre of gravity for a fixed length: the length enters through a multiplier.
level: advanced
tags: catenary, constraint, isoperimetric, multiplier
library: Calculus.Variational, Calculus.VariationalProblem, Calculus.FirstIntegral, Core.Expressions.Expression
expect: console "cosh: True, parabola: False"

```csharp
var chain = Variational.Functional((x, y, dy) => y * Sqrt(1 + dy * dy))
    .Subject((x, y, dy) => Sqrt(1 + dy * dy));
var lambda = Expression.Variable("lambda");
Console.WriteLine($"cosh: {chain.IsExtremal(Cosh(x) - lambda)}, parabola: {chain.IsExtremal(x * x)}");
chain.FirstIntegrals()[0].Value
```

## Which circles on a sphere are shortest paths
Only great circles are: test a meridian, the equator and a circle of latitude.
level: further
tags: geodesic, sphere, great circle
library: Calculus.Variational, Calculus.VariationalProblem
expect: console "latitude at 60 degrees: False"

```csharp
// theta is the angle from the north pole, phi the longitude
var sphere = Variational.Functional(["theta", "phi"], (s, u, du) => du[0] * du[0] + Sin(u[0]) * Sin(u[0]) * du[1] * du[1]);
Console.WriteLine($"meridian: {sphere.IsExtremal(x, Pi / 3)}");
Console.WriteLine($"equator: {sphere.IsExtremal(Pi / 2, x)}");
Console.WriteLine($"latitude at 60 degrees: {sphere.IsExtremal(Pi / 3, x)}");
```

## A beam clamped at one end
The beam equation, the end conditions and the bent shape come out of the energy.
level: further
kinds: plot
tags: beam, elasticity, cantilever, natural conditions
library: Calculus.Variational, Calculus.VariationalProblem, Core.Expressions.Expression
expect: console "the textbook shape solves it: True"

```csharp
var (q, ei) = (Expression.Variable("q"), Expression.Variable("EI"));
// q is the load per length, EI the bending stiffness, d2y the curvature
var beam = Variational.Functional((x, y, dy, d2y) => ei * d2y * d2y / 2 - q * y);
Console.WriteLine($"beam equation: {beam.EulerLagrange().Equations[0]}");
Console.WriteLine($"at a free end these vanish: {string.Join(" and ", beam.NaturalConditions())}");
var shape = q * Pow(x, 2) * (x * x - 4 * x + 6) / (24 * ei);
Console.WriteLine($"the textbook shape solves it: {beam.IsExtremal(shape)}");
LinePlot("beam of length 1 sagging under its own weight (q = EI = 1)", 0, 1,
    ("beam", s => -s * s * (s * s - 4 * s + 6) / 24))
```
