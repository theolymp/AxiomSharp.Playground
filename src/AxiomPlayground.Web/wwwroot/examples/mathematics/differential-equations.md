# Differential equations
Ordinary and partial differential equations, solved and drawn.

## Direction field
y' = x - y with three solution curves.
level: first
kinds: plot
tags: direction field, first order
expect: plot "slope field"

```ask
slopefield x - y through (0, 1), (0, -1), (-1, -1)
```

## Slope field
y' = x - y with numerical solution curves through three points.
level: further
kinds: plot
tags: slope field, first order
expect: plot "slope field"

```csharp
SlopeField(x - y, [(0, 1), (0, -1), (-1, -1)])
```

## Damped pendulum
The phase plane of a system of two equations.
level: further
kinds: plot
tags: pendulum, oscillation, damping
expect: plot "phase portrait"

```ask
phase x' = y, y' = -sin x - y/4 through (-3, 2.5), (3, -2.5), (0, 2)
```

## Phase portrait
A damped pendulum, x' = y and y' = -sin x - y/4, with two trajectories.
level: further
kinds: plot
tags: phase portrait, system
expect: plot "phase portrait"

```csharp
PhasePlot(y, -Sin(x) - y / 4, [(-3, 2.5), (3, -2)], -5, 5, -3, 3)
```

## Initial value problem
Leibniz notation with an initial value.
level: first
kinds: plot
tags: initial value problem, exponential
expect: plot "10000"

```ask
dy/dx = y with y(0) = 1
```

## Separable ODE
y' = x y gives C e^(x^2/2).
level: further
tags: separable
expect: text "Linear equation, integrating factor"

```ask
y' = x y
```

## First-order ODE with an integrating factor
y' + y = x gives x - 1 + C e^(-x).
level: further
tags: integrating factor, linear equation
expect: text "Linear equation, integrating factor"

```ask
y' + y = x
```

## Damped oscillator
A linear differential equation with initial values, solved exactly and graphed.
level: further
kinds: plot
tags: oscillator, damping, second order
expect: plot "−0.2"

```ask
y'' + 2y' + 5y = 0, y(0) = 1, y'(0) = 0
```

## Forced oscillation
Characteristic roots plus a particular solution for the driving term.
level: advanced
kinds: plot
tags: oscillation, forcing
expect: plot "−0.4"

```ask
y'' + 4y = sin t, y(0) = 0, y'(0) = 0
```

## A boundary value problem
y'' = y with y(0) = 0 and y(1) = 1 gives sinh x / sinh 1.
level: advanced
kinds: plot
tags: boundary value problem
expect: plot "0.1"

```ask
y'' - y = 0, y(0) = 0, y(1) = 1
```

## An ODE by Laplace transform
y'' + 2y' + 5y = 0, y(0) = 1, y'(0) = 1: transform, solve for Y, transform back.
level: advanced
tags: laplace transform
library: Core.Expressions.Expression, Calculus.Transforms, Calculus.Transforms+Laplace
expect: math "t(2 t\right) + e^{-t} \cdot \sin\left(2 t\right)"

```csharp
// transformed: (s^2 + 2s + 5) Y - s - 3 = 0
var s = Expression.Variable("s");
var Y = (s + 3) / (s * s + 2 * s + 5);
var solution = Transforms.Laplace.InverseTransform(Y, s, t);
Console.WriteLine($"y(0) = {solution.Evaluate(t.Is(0))}");
solution
```

## Heat equation with a source
u_t = u_xx + sin x + sin 3x on [0, pi]: the two modes rise towards the steady state.
level: advanced
tags: heat equation, partial differential equation
library: Calculus.BoundaryValueProblems, Calculus.EndCondition
expect: math "\cdot \sin\left(3 x\right) - e^{-t} \cdot \sin x"

```csharp
var source = Sin(x) + Sin(3 * x);
var u = BoundaryValueProblems.HeatEquation(0, x, t, 1, Pi,
    EndCondition.Dirichlet(0), EndCondition.Dirichlet(0), source);
u.PartialSum
```

## Poisson equation in a disk
Value problem with source 4 in the unit disk and boundary values sin θ: u = r^2 - 1 + r sin θ.
level: advanced
tags: poisson equation, partial differential equation, disk
library: Core.Expressions.Expression, Calculus.BoundaryValueProblems
expect: math "ot \sin \theta = r^{2} + r \cdot \sin \theta - 1"

```csharp
var r = Expression.Variable("r");
var theta = Expression.Variable("θ");
var u = BoundaryValueProblems.PoissonDisk(4, Sin(theta), theta, r, 1, terms: 3);
u.PartialSum
```

## Two species competing
Each species slows the other down: find where both can rest, and whether they can live together.
level: further
kinds: interactive plot
tags: dynamical system, fixed points, competition, biology
library: Dynamics.DynamicalSystem
expect: panel "second harms first"

```csharp
var onFirst = Knob("second harms first", 0.5, 2.5, 2, step: 0.5);
var onSecond = Knob("first harms second", 0.25, 1.5, 1, step: 0.25);
Live([onFirst, onSecond], v =>
{
    var harmFirst = v.Exact(onFirst);
    var harmSecond = v.Exact(onSecond);
    var species = new DynamicalSystem((x, x * (3 - x - harmFirst * y)), (y, y * (2 - harmSecond * x - y)));
    foreach (var rest in species.FixedPoints().Points) Console.WriteLine(rest);
    return PhasePlot(x * (3 - x - harmFirst * y), y * (2 - harmSecond * x - y),
        [(0.2, 0.5), (0.5, 0.2), (3.5, 2.5), (2, 3)], 0, 4, 0, 3);
})
```

## How much friction stops the swinging
A damped spring: with little friction it spirals into rest, with much it creeps there.
level: further
kinds: interactive plot
tags: dynamical system, damping, focus, node, oscillator
library: Dynamics.DynamicalSystem
expect: panel "friction, stiffness"

```csharp
var friction = Knob("friction", 0, 5, 1, step: 0.5);
var stiffness = Knob("stiffness", 1, 4, 1, step: 1);
Live([friction, stiffness], v =>
{
    var push = -v.Exact(stiffness) * x - v.Exact(friction) * y;
    var rest = new DynamicalSystem((x, y), (y, push)).FixedPoints().Points[0];
    Console.WriteLine($"at rest: {rest.Shape}, {rest.Stability}");
    Console.WriteLine($"eigenvalues: {string.Join(" and ", rest.Eigenvalues)}");
    return PhasePlot(y, push, [(-3, 0), (3, 0)], -4, 4, -4, 4);
})
```

## When rest turns into a cycle
As the growth passes zero the resting point stops attracting and a circle takes over.
level: further
kinds: interactive plot
tags: dynamical system, limit cycle, bifurcation, stability
library: Dynamics.DynamicalSystem, Dynamics.CompiledFlow-1, Dynamics.Trajectory-1, Core.Expressions.Var, Calculus.IntegrationOptions-1
expect: panel "growth, turning"

```csharp
var growth = Knob("growth", -1, 2, 1, step: 0.25);
var turning = Knob("turning", 0.5, 3, 1, step: 0.5);
var g = Var.New();
var w = Var.New();
var square = x * x + y * y;
var flowing = new DynamicalSystem((x, g * x - w * y - x * square), (y, w * x + g * y - y * square));
Live([growth, turning], v =>
{
    var rate = v.Exact(growth);
    var spin = v.Exact(turning);
    var origin = new DynamicalSystem((x, rate * x - spin * y - x * square), (y, spin * x + rate * y - y * square)).At((x, 0), (y, 0));
    Console.WriteLine($"the origin: {origin.Shape}, {origin.Stability}");
    Console.WriteLine(rate > 0 ? $"circle of radius {Math.Sqrt(rate.ToDouble()):0.###}" : "no circle");
    var flow = flowing.Compile<double>((g, v[growth]), (w, v[turning])).With(new IntegrationOptions<double> { RelativeTolerance = 1e-4 });
    var paths = new[] { (0.1, 0.0), (2.0, 1.5) }
        .Select(from => flow.Trajectory(10, (x, from.Item1), (y, from.Item2)).Phase(x, y, 101)).ToArray();
    ScenePoint[][] curves = [.. paths.Select(path => path.Select(p => (ScenePoint)(p.X, p.Y)).ToArray())];
    return Animate(6, t =>
    {
        var i = Math.Min(100, (int)(20 * t));
        return [Path([(-2.5, 0), (2.5, 0)], pale: true), Path([(0, -2), (0, 2)], pale: true),
            .. curves.Select(curve => Path(curve, Ink.Blue)), .. curves.Select(curve => Mass(curve[i], 0.07, Ink.Orange)),
            Mass((0, 0), 0.04, rate > 0 ? Ink.Violet : Ink.Blue)];
    }, title: "phase plane", framesPerSecond: 8);
})
```

## A map of all oscillators
Every pair of stiffness and damping is a point; the colour says how the rest point behaves.
level: further
kinds: interactive plot
tags: stability, parameter plane, node, focus, saddle, oscillator
library: Dynamics.DynamicalSystem, Dynamics.FixedPoint, Dynamics.TypeRegion, Core.Expressions.Var, Core.NumberSystems.Rational
expect: panel "stiffness, damping"

```csharp
var stiff = Knob("stiffness", -2, 4, 2, step: 0.5);
var damp = Knob("damping", -4, 4, 1, step: 0.5);
var x = Var.New();
var y = Var.New();
var k = Var.New();
var c = Var.New();
var regions = new DynamicalSystem((x, y), (y, -k * x - c * y)).At((x, 0), (y, 0)).Regions();
foreach (var region in regions) Console.WriteLine(region);
var grid = (from i in Enumerable.Range(0, 33) from j in Enumerable.Range(0, 25)
            select (K: (Rational)(i - 8) / 5, C: (Rational)(j - 12) / 3)).ToList();
var map = regions.Select(region => (Label: $"{region.Shape}, {region.Stability}",
    Points: grid.Where(p => region.Condition.Holds(k.Is(p.K), c.Is(p.C))).Select(p => (p.K.ToDouble(), p.C.ToDouble())).ToArray()))
    .Where(s => s.Points.Length > 0).ToArray();
Live([stiff, damp], v =>
{
    var here = regions.FirstOrDefault(region => region.Condition.Holds(k.Is((Rational)v.Exact(stiff)), c.Is((Rational)v.Exact(damp))));
    Console.WriteLine(here is null ? "here: on a border" : $"here: {here.Shape}, {here.Stability}");
    return ScatterPlot("damping over stiffness", [.. map, ("chosen", [(v[stiff], v[damp])])]);
})
```

## An oscillation is born
A rest point loses its stability and hands the motion over to a small loop.
level: further
kinds: interactive plot
tags: Hopf bifurcation, limit cycle, stability, oscillation
library: Dynamics.DynamicalSystem, Dynamics.CompiledFlow-1, Dynamics.Trajectory-1, Core.Expressions.Var
expect: panel "feed, start"

```csharp
var feed = Knob("feed", -1, 1, 0.5, step: 0.25);
var start = Knob("start", 0.2, 3, 2.5, step: 0.1);
var x = Var.New();
var y = Var.New();
var mu = Var.New();
var system = new DynamicalSystem((x, y), (y, (mu - x * x) * y - x));
Console.WriteLine(system.Bifurcations(mu));
Live([feed, start], v =>
{
    var path = system.Compile<double>((mu, v[feed])).Trajectory(24, (x, v[start]), (y, 0)).Phase(x, y, 161);
    ScenePoint[] curve = [.. path.Select(p => (ScenePoint)(p.X, p.Y))];
    return Animate(8, t =>
    {
        var i = Math.Min(160, (int)(20 * t));
        return [Path([(-3, 0), (3, 0)], pale: true), Path([(0, -2), (0, 2)], pale: true), Path(curve, Ink.Blue),
            Mass((0, 0), 0.04, v[feed] < 0 ? Ink.Blue : Ink.Orange), Mass(curve[i], 0.08, Ink.Violet)];
    }, title: "phase plane", framesPerSecond: 10);
})
```

## One state becomes three
A symmetric system whose rest point splits in two new ones, gently or with a jump.
level: further
kinds: interactive plot
tags: pitchfork, bifurcation, supercritical, subcritical
library: Dynamics.DynamicalSystem, Core.Expressions.Var
expect: panel "cubic term, control"

```csharp
var kind = Choice("cubic term", "holds back", "pushes on");
var control = Knob("control", -1, 1, 0.5, step: 0.25);
var x = Var.New();
var r = Var.New();
Live([kind, control], v =>
{
    var sign = v.Option(kind) == "holds back" ? -1 : 1;
    var system = new DynamicalSystem((x, r * x + sign * x * x * x));
    Console.WriteLine(system.Bifurcations(r));
    var here = v[control];
    var side = -sign * here > 0 ? Math.Sqrt(-sign * here) : 0;
    Console.WriteLine(side > 0 ? $"rest points 0 and ±{side:0.###}" : "only the rest point 0");
    var branch = Enumerable.Range(0, 201).Select(i => -sign * i / 200.0).Select(q => (X: q, Y: Math.Sqrt(Math.Max(0, -sign * q)))).ToArray();
    return ScatterPlot("rest points over the control",
        ("x = 0", Enumerable.Range(0, 201).Select(i => (i / 100.0 - 1, 0.0)).ToArray()),
        ("new states", [.. branch.Select(p => (p.X, p.Y)), .. branch.Select(p => (p.X, -p.Y))]),
        ("chosen", side > 0 ? [(here, 0.0), (here, side), (here, -side)] : [(here, 0.0)]));
})
```
