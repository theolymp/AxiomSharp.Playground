# Lagrangian mechanics
Write down the energies and the equations of motion, the modes and the simulation follow.

## The double pendulum writes its own equations
Two points on two rods: from their positions alone come the two equations of the textbooks.
level: further
tags: Lagrange, double pendulum, equations of motion
library: Physics.Mechanics, Physics.PointMass, Physics.MechanicalSystem, Core.Expressions.Expression, LinearAlgebra.Matrix
expect: math "sin"

```csharp
var g = Expression.Variable("g");
// a and b are the angles of the rods; each point has its place and its potential energy
var pendulum = Mechanics.Particles(["a", "b"],
    q => [new PointMass(1, Sin(q[0]), -Cos(q[0])),
          new PointMass(1, Sin(q[0]) + Sin(q[1]), -Cos(q[0]) - Cos(q[1]))],
    q => -g * Cos(q[0]) - g * (Cos(q[0]) + Cos(q[1])));
// the two equations as one column; each row equals zero
var equations = pendulum.EquationsOfMotion().Equations;
new Matrix(new[,] { { equations[0] }, { equations[1] } })
```

## Chaos from two close starts
Two double pendulums differ by a millionth of a radian and soon have nothing in common.
level: further
kinds: interactive plot
tags: chaos, simulation, double pendulum
library: Physics.Mechanics, Physics.PointMass, Physics.MechanicalSystem
expect: panel "start angle"

```csharp
var pendulum = Mechanics.Particles(["a", "b"],
    q => [new PointMass(1, Sin(q[0]), -Cos(q[0])),
          new PointMass(1, Sin(q[0]) + Sin(q[1]), -Cos(q[0]) - Cos(q[1]))],
    q => -10 * Cos(q[0]) - 10 * (Cos(q[0]) + Cos(q[1])));
var start = Knob("start angle", 0.2, 2.4, 2, step: 0.2);
Live(start, v =>
{
    var first = pendulum.Simulate(0.01).Start([v[start], v[start]], [0.0, 0.0]);
    var second = pendulum.Simulate(0.01).Start([v[start] + 1e-6, v[start]], [0.0, 0.0]);
    var gap = new (double X, double Y)[60];
    for (int i = 0; i < gap.Length; i++)
    {
        first.Run(25);
        second.Run(25);
        // how many powers of ten the gap has grown beyond the first millionth
        gap[i] = ((i + 1) / 4.0, Math.Log10(Math.Max(Math.Abs(first.Position[1] - second.Position[1]), 1e-6) / 1e-6));
    }
    return StemPlot("gap growth (powers of ten), over time (s)", ("gap", gap));
})
```

## Normal modes without rounding
Frequencies and shapes of two coupled masses, with the masses and springs kept as letters.
level: further
tags: normal modes, eigenvalues, coupled oscillators
library: Physics.Mechanics, Physics.NormalMode, Core.Expressions.Expression
expect: console "squared frequency"

```csharp
var (m, k) = (Expression.Variable("m"), Expression.Variable("k"));
// three equal springs: wall, mass, mass, wall
var chain = Mechanics.Lagrangian(["a", "b"], (q, v) => m * (v[0] * v[0] + v[1] * v[1]) / 2
    - k * (q[0] * q[0] + (q[1] - q[0]) * (q[1] - q[0]) + q[1] * q[1]) / 2);
foreach (var mode in chain.NormalModes(0, 0))
    Console.WriteLine($"squared frequency {mode.SquaredFrequency}, shape ({string.Join(", ", mode.Shapes[0])})");
```

## A Kepler orbit from a launch speed
Launch a planet sideways and watch its distance to the sun swing between two values.
level: further
kinds: interactive plot
tags: Kepler, orbit, planet, conservation
library: Physics.Mechanics, Physics.MechanicalSystem, Calculus.FirstIntegral
expect: panel "launch speed"

```csharp
// r is the distance to the sun, phi the angle; speed 1 gives a circle, the square root of 2 escapes
var kepler = Mechanics.Lagrangian(["r", "phi"], (q, v) => (v[0] * v[0] + q[0] * q[0] * v[1] * v[1]) / 2 + 1 / q[0]);
foreach (var kept in kepler.ConservedQuantities())
    Console.WriteLine($"conserved: {kept.Value}");
var speed = Knob("launch speed", 0.8, 1.3, 1.2, step: 0.05);
Live(speed, v =>
{
    var orbit = kepler.Simulate(0.01).Start([1.0, 0.0], [0.0, v[speed]]);
    var distance = new double[3001];
    for (int i = 0; i < distance.Length; i++, orbit.Step()) distance[i] = orbit.Position[0];
    Console.WriteLine($"distance between {distance.Min():F4} and {distance.Max():F4}");
    return LinePlot("distance to the sun over time", 0, 30, ("r", t => distance[(int)(t * 100)]));
})
```

## The bead on a spinning hoop
Spin the hoop fast enough and the bottom stops being stable: two new resting places appear.
level: advanced
kinds: interactive plot
tags: equilibrium, stability, bifurcation, potential
library: Physics.Mechanics, Physics.MechanicalSystem, Physics.NormalMode
expect: panel "spin squared"

```csharp
var spin = Knob("spin squared", 0.25, 4, 2, step: 0.25);
Live(spin, v =>
{
    var w = v.Exact(spin);
    var hoop = Mechanics.Lagrangian((q, u) => (u * u + w * Sin(q) * Sin(q)) / 2 + Cos(q));
    // a negative squared frequency means: a small push grows
    Console.WriteLine($"at the bottom: squared frequency {hoop.NormalModes(0)[0].SquaredFrequency}");
    Console.WriteLine($"resting places: {string.Join(", ", hoop.Equilibria().Points)}");
    return LinePlot("effective potential over the angle on the hoop", -Math.PI, Math.PI,
        ("potential", q => -v[spin] * Math.Sin(q) * Math.Sin(q) / 2 - Math.Cos(q)));
})
```

## Friction from one extra function
A Rayleigh function adds damping, and the linear equation is solved in closed form.
level: further
kinds: interactive plot
tags: damping, oscillator, Rayleigh
library: Physics.Mechanics, Physics.MechanicalSystem, Calculus.DifferentialSystemSolution, Core.NumberSystems.Rational
expect: panel "damping"

```csharp
var damping = Knob("damping", 0.1, 3, 0.2, step: 0.1);
Live(damping, v =>
{
    var c = v.Exact(damping);
    var oscillator = Mechanics.Lagrangian("x", (q, u) => (u * u - q * q) / 2)
        .WithDissipation((q, u) => c * u[0] * u[0] / 2);
    var motion = oscillator.FirstOrder().At(0, [1, 0]);
    Console.WriteLine($"acceleration: {oscillator.Solve().Accelerations[0]}");
    var x = Enumerable.Range(0, 61).Select(i => motion.ValueAt((Rational)i / 4)[0]).ToArray();
    Console.WriteLine($"position at t = 5: {x[20]:F5}");
    return LinePlot("position over time", 0, 15, ("x", s => x[(int)Math.Round(s * 4)]));
})
```

## The pull in the rod of a pendulum
Write the pendulum in x and y with a constraint: the multiplier is the tension of the rod.
level: advanced
kinds: interactive plot
tags: constraint, Lagrange multiplier, pendulum, tension
library: Physics.Mechanics, Physics.MechanicalSystem, Physics.MechanicalAccelerations
expect: panel "launch speed"

```csharp
var rod = Mechanics.Lagrangian(["x", "y"], (q, v) => (v[0] * v[0] + v[1] * v[1]) / 2 - 10 * q[1])
    .WithConstraint(q => q[0] * q[0] + q[1] * q[1] - 1);
Console.WriteLine($"multiplier: {rod.Solve().Multipliers[0]}");
var speed = Knob("launch speed", 1, 8, 5, step: 0.5);
Live(speed, v =>
{
    var run = rod.Simulate(0.01).Start([0.0, -1.0], [v[speed], 0.0]);
    var height = new double[401];
    for (int i = 0; i < height.Length; i++, run.Step()) height[i] = run.Position[1];
    Console.WriteLine($"the rod's length is off by at most {run.ConstraintViolation:E1}");
    return LinePlot("height of the bob over time (s), starting at the bottom", 0, 4, ("y", t => height[(int)(t * 100)]));
})
```

## A pendulum that moves
The simulated pendulum beside the small-angle solution, which gets the period wrong once the swing is wide.
level: first
kinds: interactive plot
tags: pendulum, animation, small angle, period, elliptic integral
library: Physics.Mechanics, Physics.MechanicalSystem, AdvancedFunctions.RationalSpecialFunctions, Core.Expressions.Var, Core.NumberSystems.Rational
expect: panel "start angle"

```csharp
var g = Var.New();
var pendulum = Mechanics.Lagrangian((q, u) => u * u / 2 + g * Cos(q));   // length 1 m, angle from below
var angle = Knob("start angle", 0.1, 3.0, 2.0, step: 0.1);                // in radians
Live(angle, v =>
{
    double start = v[angle], w = Math.Sqrt(10);
    // the exact period is 4 K(sin(start / 2)) / w, with the complete elliptic integral K
    var k = AxiomSharp.AdvancedFunctions.RationalSpecialFunctions.EllipticK(Rational.FromDouble(Math.Sin(start / 2)), 12);
    Console.WriteLine($"exact period {4 * k.ToDouble() / w:F3} s, small-angle formula {2 * Math.PI / w:F3} s");
    // blue: simulated in steps of 1/240 s. Pale orange: start * cos(w t), right only for small swings
    var run = pendulum.Simulate(1.0 / 240, g.Is(10)).Start([start], [0.0]);
    return Animate(run, 10, q =>
    {
        var bob = Mass((Math.Sin(q[0]), -Math.Cos(q[0])), ink: Ink.Blue);
        var small = start * Math.Cos(w * run.Time);
        var guess = Mass((Math.Sin(small), -Math.Cos(small)), ink: Ink.Orange, pale: true);
        return [Rod((0, 0), guess, Ink.Orange, pale: true), guess, Rod((0, 0), bob, Ink.Blue), bob];
    });
})
```

## The double pendulum in motion
Two rods swing, the outer mass draws its way, and a curve shows how far the energy strays from its true value.
level: further
kinds: interactive plot
tags: double pendulum, animation, trail, energy error, chaos
library: Physics.Mechanics, Physics.PointMass, Physics.MechanicalSystem, Core.Expressions.Var
expect: panel "start angle"

```csharp
var g = Var.New();
var pendulum = Mechanics.Particles(["a", "b"],
    q => [new PointMass(1, Sin(q[0]), -Cos(q[0])),
          new PointMass(1, Sin(q[0]) + Sin(q[1]), -Cos(q[0]) - Cos(q[1]))],
    q => -g * Cos(q[0]) - g * (Cos(q[0]) + Cos(q[1])));
var start = Knob("start angle", 0.5, 3.0, 2.0, step: 0.1);
Live(start, v =>
{
    // implicit midpoint with steps of 1/240 s: the energy wobbles around its value and does not run away
    var run = pendulum.Simulate(1.0 / 240, g.Is(10)).Start([v[start], v[start]], [0.0, 0.0]);
    return Animate(run, 15, q =>
    {
        var inner = Mass((Math.Sin(q[0]), -Math.Cos(q[0])), ink: Ink.Blue);
        var outer = Mass((inner.At.X + Math.Sin(q[1]), inner.At.Y - Math.Cos(q[1])), ink: Ink.Green);
        return [Rod((0, 0), inner), Rod(inner, outer), Trail(outer, 2), inner, outer,
                Curve("energy error", run.Energy - run.InitialEnergy)];
    });
})
```

## Three pendulums from one derivation
One loop over the angles places the three masses; the equations of motion follow from the places alone.
level: advanced
kinds: interactive plot
tags: triple pendulum, animation, Lagrange, chaos
library: Physics.Mechanics, Physics.PointMass, Physics.MechanicalSystem
expect: panel "start angle"

```csharp
// mass number i hangs below the first i rods: add up their sines and cosines
var pendulum = Mechanics.Particles(["a", "b", "c"],
    q => [.. Enumerable.Range(1, 3).Select(i => new PointMass(1,
        q.Take(i).Select(a => Sin(a)).Aggregate((sum, part) => sum + part),
        q.Take(i).Select(a => -Cos(a)).Aggregate((sum, part) => sum + part)))],
    q => -10 * (3 * Cos(q[0]) + 2 * Cos(q[1]) + Cos(q[2])));
var start = Knob("start angle", 0.5, 3.0, 1.6, step: 0.1);
Live(start, v =>
{
    var run = pendulum.Simulate(1.0 / 240).Start([v[start], v[start], v[start]], [0.0, 0.0, 0.0]);
    return Animate(run, 12, q =>
    {
        var shapes = new List<SceneShape>();
        ScenePoint top = (0, 0);
        for (int i = 0; i < 3; i++)
        {
            var bob = Mass((top.X + Math.Sin(q[i]), top.Y - Math.Cos(q[i])), ink: Ink.Violet);
            shapes.AddRange([Rod(top, bob), bob]);
            top = bob;
        }
        shapes.Add(Trail(top, 1.5, Ink.Violet));
        shapes.Add(Curve("energy error", run.Energy - run.InitialEnergy));
        return [.. shapes];
    });
})
```

## A swarm of double pendulums
Two dozen starts a millionth of a radian apart move as one, then scatter: chaos without any chance.
level: further
kinds: plot
tags: chaos, deterministic chaos, double pendulum, animation
library: Physics.Mechanics, Physics.PointMass, Physics.MechanicalSystem
expect: console "starts"

```csharp
var pendulum = Mechanics.Particles(["a", "b"],
    q => [new PointMass(1, Sin(q[0]), -Cos(q[0])),
          new PointMass(1, Sin(q[0]) + Sin(q[1]), -Cos(q[0]) - Cos(q[1]))],
    q => -10 * Cos(q[0]) - 10 * (Cos(q[0]) + Cos(q[1])));
// nothing here is random: every start gives the same motion each time. But a difference grows about tenfold again and
// again, and the error of the method is such a difference too, so late paths show the kind of motion, not the true path
var runs = Enumerable.Range(0, 24)
    .Select(i => pendulum.Simulate(1.0 / 120).Start([2.2 + i * 1e-6, 2.2], [0.0, 0.0])).ToArray();
Console.WriteLine($"{runs.Length} starts, neighbours 0.000001 rad apart");
Animate(runs, 12, all => [.. all.SelectMany((q, i) =>
{
    ScenePoint inner = (Math.Sin(q[0]), -Math.Cos(q[0]));
    ScenePoint outer = (inner.X + Math.Sin(q[1]), inner.Y - Math.Cos(q[1]));
    var ink = (Ink)(1 + i % 6);
    return new SceneShape[] { Path([(0, 0), inner, outer], ink, pale: true), Mass(outer, 0.04, ink, pale: true) };
})], framesPerSecond: 30)
```

## Coupled pendulums and their beat
The swing wanders from one pendulum to the other and back; the simulation is set against the exact normal modes.
level: further
kinds: interactive plot
tags: coupled pendulums, beat, normal modes, animation, spring
library: Physics.Mechanics, Physics.MechanicalSystem, Core.Expressions.Var
expect: panel "coupling"

```csharp
// two pendulums of 1 m with small swings (the sine of an angle is taken as the angle), joined by a weak spring
var coupling = Var.New();
var pair = Mechanics.Lagrangian(["a", "b"], (q, v) => (v[0] * v[0] + v[1] * v[1]) / 2
    - (10 * (q[0] * q[0] + q[1] * q[1]) + coupling * (q[1] - q[0]) * (q[1] - q[0])) / 2);
var strength = Knob("coupling", 0.5, 4, 1.5, step: 0.5);
Live(strength, v =>
{
    // the two normal modes: both angles together, and against each other
    double together = Math.Sqrt(10), against = Math.Sqrt(10 + 2 * v[strength]);
    Console.WriteLine($"the swing returns to the left pendulum after {2 * Math.PI / (against - together):F1} s");
    var run = pair.Simulate(1.0 / 240, coupling.Is(v[strength])).Start([0.4, 0.0], [0.0, 0.0]);
    return Animate(run, 20, q =>
    {
        // the start is half of each mode, so the exact motion is the sum of two cosines
        double exact = 0.2 * (Math.Cos(together * run.Time) + Math.Cos(against * run.Time));
        ScenePoint first = (-0.6, 0), second = (0.6, 0);
        var left = Mass((first.X + Math.Sin(q[0]), -Math.Cos(q[0])), 0.09, Ink.Blue);
        var right = Mass((second.X + Math.Sin(q[1]), -Math.Cos(q[1])), 0.09, Ink.Green);
        // pale orange: where the exact solution puts the left pendulum
        var ghost = Mass((first.X + Math.Sin(exact), -Math.Cos(exact)), 0.12, Ink.Orange, pale: true);
        return [Rod((-1.2, 0), (1.2, 0)), Rod(first, left), Rod(second, right), Spring(left, right), ghost, left, right,
                Curve("left angle", q[0], Ink.Blue), Curve("right angle", q[1], Ink.Green),
                Curve("simulation minus exact, left", q[0] - exact)];
    });
})
```
