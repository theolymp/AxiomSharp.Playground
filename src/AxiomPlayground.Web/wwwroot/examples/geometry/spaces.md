# Shapes of spaces
Holes, tunnels and curvature counted exactly.

## A cube with a hollow inside
Removing the middle voxel leaves one cavity, and the Betti numbers count it.
level: first
tags: voxels, homology, cavity, betti numbers
library: Topology.CubicalComplex
expect: text "[1, 0, 1, 0]"

```csharp
var voxels = new bool[3, 3, 3];
for (var i = 0; i < 27; i++) voxels[i / 9, i / 3 % 3, i % 3] = i != 13;
CubicalComplex.FromImage(voxels).BettiNumbers()
```

## Holes of a torus
A torus made of 14 triangles has one piece, two loops and one inside.
level: further
tags: torus, triangulation, euler characteristic
library: Topology.SimplicialComplex
expect: text "[1, 2, 1]"

```csharp
var torus = SimplicialComplex.Torus();
Console.WriteLine($"vertices, edges, triangles: {string.Join(", ", torus.FVector())}");
Console.WriteLine($"Euler characteristic {torus.EulerCharacteristic()}");
torus.BettiNumbers()
```

## A surface with a twist
The projective plane looks different depending on the numbers used to count its holes.
level: advanced
tags: projective plane, torsion, homology
library: Topology.SimplicialComplex
expect: console "over two elements: 1, 1, 1"

```csharp
var plane = SimplicialComplex.ProjectivePlane();
Console.WriteLine($"over the rationals: {string.Join(", ", plane.BettiNumbers())}");
Console.WriteLine($"over two elements: {string.Join(", ", plane.BettiNumbers(2))}");
Console.WriteLine($"first integer homology torsion: {string.Join(", ", plane.IntegerHomology()[1].Torsion)}");
```

## A space with two points
A topology on two points where one point cannot be separated from the other.
level: advanced
tags: finite topology, closure, separation
library: Topology.FiniteTopology-1
expect: console "T0: True, T1: False"

```csharp
var space = new FiniteTopology<char>(['a', 'b'], [[], ['a'], ['a', 'b']]);
Console.WriteLine($"closure of a: {string.Join(", ", space.Closure(['a']))}");
Console.WriteLine($"T0: {space.IsT0()}, T1: {space.IsT1()}, connected: {space.IsConnected()}");
```

## A distance that is none
The squared difference breaks the triangle rule, the number of differing letters does not.
level: further
tags: metric, triangle inequality, hamming
library: Topology.FiniteMetricSpace-1, Topology.Metrics
expect: console "Hamming is a metric: True"

```csharp
var squared = new FiniteMetricSpace<int>([0, 1, 2], (a, b) => (a - b) * (a - b));
foreach (var violation in squared.Violations().Take(2)) Console.WriteLine(violation);
var hamming = Metrics.Hamming(["00", "01", "10", "11"]);
Console.WriteLine($"Hamming is a metric: {hamming.IsMetric()}");
```

## The curvature of a sphere
The curvature of the unit sphere is 2 everywhere, that of the hyperbolic plane is -2.
level: advanced
tags: curvature, riemannian metric, sphere
library: Topology.RiemannianMetric
expect: console "hyperbolic plane: -2"

```csharp
var sphere = RiemannianMetric.UnitSphere();
Console.WriteLine($"hyperbolic plane: {RiemannianMetric.HyperbolicPlane().ScalarCurvature().Evaluate(new Dictionary<string, Rational> { ["x"] = 3, ["y"] = 2 })}");
sphere.ScalarCurvature()
```

## Space around a black hole
The slice of space around a black hole is curved so that circles lie further apart than their radii differ.
level: advanced
kinds: interactive plot
tags: black hole, Schwarzschild, curvature, embedding
library: Topology.RiemannianMetric, Core.Expressions.Var, Core.Expressions.Expression
expect: panel "horizon radius, outer ring"

```csharp
var horizon = Knob("horizon radius", 3, 30, 9, unit: "km", step: 3);
var reach = Knob("outer ring", 40, 120, 60, unit: "km", step: 10);
// the space around the hole, without time: a metric that is curved, yet its scalar curvature vanishes
var (radius, polar, around, size) = (Var.New(), Var.New(), Var.New(), Var.New());
var slice = new RiemannianMetric([radius, polar, around],
    new Expression[,] { { 1 / (1 - size / radius), 0, 0 }, { 0, radius * radius, 0 }, { 0, 0, radius * radius * Sin(polar) * Sin(polar) } });
var curvature = slice.ScalarCurvature();
Live([horizon, reach], v =>
{
    double rs = v.Shown(horizon), far = v.Shown(reach);
    Console.WriteLine($"scalar curvature: {curvature}");
    // the way from the horizon to the outer ring, measured with rulers, against the difference of the radii
    double way = Math.Sqrt(far * (far - rs)) + rs * Math.Log((Math.Sqrt(far) + Math.Sqrt(far - rs)) / Math.Sqrt(rs));
    Console.WriteLine($"radii differ by {far - rs:F1} km, the way between the rings is {way:F1} km long");
    // Flamm's surface z = 2 sqrt(rs (r - rs)) has exactly the distances of this metric in a plane through the hole
    double Depth(double r) => 2 * Math.Sqrt(rs * (r - rs));
    ScenePoint On(double r, double angle) => (r * Math.Cos(angle), 0.35 * r * Math.Sin(angle) + Depth(r));
    var shapes = new List<SceneShape>();
    for (var ring = 0; ring <= 8; ring++)
    {
        var r = rs + (far - rs) * ring * ring / 64;
        shapes.Add(Path([.. Enumerable.Range(0, 49).Select(i => On(r, i * Math.PI / 24))], ring == 0 ? Ink.Orange : Ink.Blue, pale: ring is > 0 and < 8));
    }
    for (var spoke = 0; spoke < 12; spoke++)
        shapes.Add(Path([.. Enumerable.Range(0, 17).Select(i => On(rs + (far - rs) * i * i / 256, spoke * Math.PI / 6))], Ink.Blue, pale: true));
    shapes.Add(Note((0, -0.35 * rs - 3), "horizon", Ink.Orange));
    return Animate(1, _ => [.. shapes], title: "Flamm's surface") with { Motion = null };
})
```
