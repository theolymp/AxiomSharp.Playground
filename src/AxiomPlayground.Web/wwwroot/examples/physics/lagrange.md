# Lagrangian mechanics
Write down the energies and the equations of motion, the modes and the simulation follow.

## The double pendulum writes its own equations
Two points on two rods: from their positions alone come the two equations of the textbooks.
level: further
tags: Lagrange, double pendulum, equations of motion
library: Physics.Mechanics, Physics.PointMass, Physics.MechanicalSystem, Core.Expressions.Var, Core.Expressions.Expression, LinearAlgebra.Matrix
expect: math "sin"

```csharp
var g = Expression.Variable("g");
// a and b are the angles of the rods; each point has its mass, its place
var (a, b) = (Var.New("a"), Var.New("b"));
var pendulum = Mechanics.Particles([a, b],
    [new PointMass(1, Sin(a), -Cos(a)), new PointMass(1, Sin(a) + Sin(b), -Cos(a) - Cos(b))],
    -g * Cos(a) - g * (Cos(a) + Cos(b)));
// the two equations as one column; each row equals zero
new Matrix(new[,] { { pendulum.EquationOfMotion(a) }, { pendulum.EquationOfMotion(b) } })
```

## Chaos from two close starts
Two double pendulums differ by a millionth of a radian and soon have nothing in common.
level: further
kinds: interactive plot
tags: chaos, simulation, double pendulum
library: Physics.Mechanics, Physics.PointMass, Physics.MechanicalSystem, Core.Expressions.Var
expect: panel "start angle, difference"

```csharp
var (a, b) = (Var.New(), Var.New());
var pendulum = Mechanics.Particles([a, b],
    [new PointMass(1, Sin(a), -Cos(a)), new PointMass(1, Sin(a) + Sin(b), -Cos(a) - Cos(b))],
    -10 * Cos(a) - 10 * (Cos(a) + Cos(b)));
var start = Knob("start angle", 0.2, 2.4, 2, step: 0.2);
var shift = Knob("difference", 1e-9, 1e-3, 1e-6, unit: "rad", log: true);
Live([start, shift], v =>
{
    var first = pendulum.Simulate(0.01).Start((a, v[start]), (b, v[start]));
    var second = pendulum.Simulate(0.01).Start((a, v[start] + v[shift]), (b, v[start]));
    var gap = new (double X, double Y)[60];
    for (int i = 0; i < gap.Length; i++)
    {
        first.Run(25);
        second.Run(25);
        // how many powers of ten the gap has grown beyond the first difference
        gap[i] = ((i + 1) / 4.0, Math.Log10(Math.Max(Math.Abs(first[b] - second[b]), v[shift]) / v[shift]));
    }
    return StemPlot("gap growth (powers of ten), over time (s)", ("gap", gap));
})
```

## Normal modes without rounding
Frequencies and shapes of two coupled masses, with the masses and springs kept as letters.
level: further
tags: normal modes, eigenvalues, coupled oscillators
library: Physics.Mechanics, Physics.NormalMode, Core.Expressions.Var, Core.Expressions.Expression
expect: console "squared frequency"

```csharp
var (m, k) = (Expression.Variable("m"), Expression.Variable("k"));
var (a, b) = (Var.New("a"), Var.New("b"));
// three equal springs: wall, mass, mass, wall
var chain = Mechanics.Lagrangian([a, b], v => m * (v[a] * v[a] + v[b] * v[b]) / 2
    - k * (a * a + (b - a) * (b - a) + b * b) / 2);
foreach (var mode in chain.NormalModes((a, 0), (b, 0)))
    Console.WriteLine($"squared frequency {mode.SquaredFrequency}: for 1 of the left mass, {mode.Amplitude(b)} of the right");
```

## A Kepler orbit from a launch speed
Launch a planet sideways and watch its distance to the sun swing between two values.
level: further
kinds: interactive plot
tags: Kepler, orbit, planet, conservation
library: Physics.Mechanics, Physics.MechanicalSystem, Calculus.FirstIntegral, Core.Expressions.Var
expect: panel "launch speed"

```csharp
// r is the distance to the sun, phi the angle; speed 1 gives a circle, the square root of 2 escapes
var (r, phi) = (Var.New("r"), Var.New("phi"));
var kepler = Mechanics.Lagrangian([r, phi], v => (v[r] * v[r] + r * r * v[phi] * v[phi]) / 2 + 1 / r);
foreach (var kept in kepler.ConservedQuantities())
    Console.WriteLine($"conserved: {kept.Value}");
var speed = Knob("launch speed", 0.8, 1.3, 1.2, step: 0.05);
Live(speed, v =>
{
    var orbit = kepler.Simulate(0.01).Start((r, 1.0), (phi, 0.0), (kepler.Velocity(phi), v[speed]));
    var distance = new double[3001];
    for (int i = 0; i < distance.Length; i++, orbit.Step()) distance[i] = orbit[r];
    Console.WriteLine($"distance between {distance.Min():F4} and {distance.Max():F4}");
    return LinePlot("distance to the sun over time", 0, 30, ("r", t => distance[(int)(t * 100)]));
})
```

## The bead on a spinning hoop
Spin the hoop fast enough and the bottom stops being stable: two new resting places appear.
level: advanced
kinds: interactive plot
tags: equilibrium, stability, bifurcation, potential
library: Physics.Mechanics, Physics.MechanicalSystem, Physics.NormalMode, Core.Expressions.Var
expect: panel "spin squared"

```csharp
var spin = Knob("spin squared", 0.25, 4, 2, step: 0.25);
Live(spin, v =>
{
    var w = v.Exact(spin);
    var q = Var.New("q");
    var hoop = Mechanics.Lagrangian(q, u => (u * u + w * Sin(q) * Sin(q)) / 2 + Cos(q));
    // a negative squared frequency means: a small push grows
    Console.WriteLine($"at the bottom: squared frequency {hoop.NormalModes((q, 0))[0].SquaredFrequency}");
    Console.WriteLine($"resting places: {string.Join(", ", hoop.Equilibria().Points)}");
    return LinePlot("effective potential over the angle on the hoop", -Math.PI, Math.PI,
        ("potential", x => -v[spin] * Math.Sin(x) * Math.Sin(x) / 2 - Math.Cos(x)));
})
```

## Friction from one extra function
A Rayleigh function adds damping, and the linear equation is solved in closed form.
level: further
kinds: interactive plot
tags: damping, oscillator, Rayleigh
library: Physics.Mechanics, Physics.MechanicalSystem, Calculus.DifferentialSystemSolution, Core.Expressions.Var, Core.NumberSystems.Rational
expect: panel "damping"

```csharp
var damping = Knob("damping", 0.1, 3, 0.2, step: 0.1);
Live(damping, v =>
{
    var c = v.Exact(damping);
    var x = Var.New("x");
    var oscillator = Mechanics.Lagrangian(x, u => (u * u - x * x) / 2).WithDissipation(u => c * u[x] * u[x] / 2);
    var motion = oscillator.FirstOrder().At(0, [1, 0]);
    Console.WriteLine($"acceleration: {oscillator.Solve()[x]}");
    var position = Enumerable.Range(0, 61).Select(i => motion.ValueAt((Rational)i / 4)[0]).ToArray();
    Console.WriteLine($"position at t = 5: {position[20]:F5}");
    return LinePlot("position over time", 0, 15, ("x", s => position[(int)Math.Round(s * 4)]));
})
```

## The pull in the rod of a pendulum
Write the pendulum in x and y with a constraint: the multiplier is the tension of the rod.
level: advanced
kinds: interactive plot
tags: constraint, Lagrange multiplier, pendulum, tension
library: Physics.Mechanics, Physics.MechanicalSystem, Physics.MechanicalAccelerations, Core.Expressions.Var
expect: panel "launch speed"

```csharp
var (px, py) = (Var.New("x"), Var.New("y"));
var rod = Mechanics.Lagrangian([px, py], v => (v[px] * v[px] + v[py] * v[py]) / 2 - 10 * py)
    .WithConstraint(px * px + py * py - 1);
Console.WriteLine($"multiplier: {rod.Solve().Multipliers[0]}");
var speed = Knob("launch speed", 1, 8, 5, step: 0.5);
Live(speed, v =>
{
    var run = rod.Simulate(0.01).Start((px, 0.0), (py, -1.0), (rod.Velocity(px), v[speed]));
    var height = new double[401];
    for (int i = 0; i < height.Length; i++, run.Step()) height[i] = run[py];
    Console.WriteLine($"the rod's length is off by at most {run.ConstraintViolation:E1}");
    return LinePlot("height of the bob over time (s), starting at the bottom", 0, 4, ("y", t => height[(int)(t * 100)]));
})
```

## Free fall from any height
The height itself is the coordinate; the simulated points lie on the exact parabola.
level: first
kinds: interactive plot
tags: free fall, throw, lagrangian
library: Physics.Mechanics, Physics.MechanicalSystem, Core.Expressions.Var
expect: panel "height, upward speed, gravity"

```csharp
var level = Var.New("y");
var g = Var.New("g");
var fall = Mechanics.Lagrangian(level, v => v * v / 2 - g * level);
Console.WriteLine($"acceleration: {fall.Solve()[level]}");
var height = Knob("height", 1, 100, 20, unit: "m", step: 1);
var speed = Knob("upward speed", -10, 30, 5, unit: "m/s", step: 1);
var pull = Knob("gravity", 1, 25, 10, unit: "m/s²", step: 1);
Live([height, speed, pull], v =>
{
    var (h, s, a) = (v[height], v[speed], v[pull]);
    double landing = (s + Math.Sqrt(s * s + 2 * a * h)) / a;
    Console.WriteLine($"on the ground after {landing:F2} s");
    var run = fall.Simulate(landing / 20, g.Is(a)).Start((level, h), (fall.Velocity(level), s));
    var points = new (double X, double Y)[21];
    for (int i = 0; i <= 20; i++, run.Step()) points[i] = (i * landing / 20, run[level]);
    return Stack(StemPlot("simulated height (m) over time (s)", ("height", points)),
        LinePlot("exact height (m) over time (s)", 0, landing, ("parabola", t => h + s * t - a * t * t / 2)));
})
```

## Pushing a swing at the right time
A periodic push builds up a large swing only near the oscillator's own frequency of 2 rad/s.
level: further
kinds: interactive plot
tags: resonance, forced oscillation, driven oscillator
library: Physics.Mechanics, Physics.MechanicalSystem, Core.Expressions.Var, Core.Expressions.Fn
expect: panel "push frequency"

```csharp
var q = Var.New();
var w = Var.New();
var time = Var.New();
var driven = Mechanics.Lagrangian(q, v => v * v / 2 - 2 * q * q + q * Fn.Cos(w * time), time: time);
var push = Knob("push frequency", 0.5, 4, 2, unit: "rad/s", step: 0.1);
Live(push, v =>
{
    var run = driven.Simulate(0.01, w.Is(v[push])).Start((q, 0.0));
    var position = new double[3001];
    for (int i = 0; i < position.Length; i++, run.Step()) position[i] = run[q];
    Console.WriteLine($"position after 10 s: {position[1000]:F4}");
    return LinePlot("position over time (s)", 0, 30, ("x", s => position[(int)Math.Round(s * 100)]));
})
```

## A pendulum that moves
The simulated pendulum beside the small-angle solution, which gets the period wrong once the swing is wide.
level: first
kinds: interactive plot
tags: pendulum, animation, small angle, period, elliptic integral
library: Physics.Mechanics, Physics.MechanicalSystem, AdvancedFunctions.RationalSpecialFunctions, Core.Expressions.Var, Core.NumberSystems.Rational
expect: panel "start angle, length"

```csharp
var (g, length) = (Var.New(), Var.New());
var q = Var.New();   // the angle from the hanging position
var pendulum = Mechanics.Lagrangian(q, u => length * length * u * u / 2 + g * length * Cos(q));
var angle = Knob("start angle", 0.1, 3.0, 2.0, unit: "rad", step: 0.1);
var rod = Knob("length", 0.25, 2.0, 1.0, unit: "m", step: 0.25);
Live([angle, rod], v =>
{
    double start = v[angle], l = v[rod], w = Math.Sqrt(10 / l);
    // the exact period is 4 K(sin(start / 2)) / w, with the complete elliptic integral K
    var k = AxiomSharp.AdvancedFunctions.RationalSpecialFunctions.EllipticK(Rational.FromDouble(Math.Sin(start / 2)), 12);
    Console.WriteLine($"exact period {4 * k.ToDouble() / w:F3} s, small-angle formula {2 * Math.PI / w:F3} s");
    // blue: simulated in steps of 1/120 s. Pale orange: start * cos(w t), right only for small swings
    var run = pendulum.Simulate(1.0 / 120, g.Is(10), length.Is(l)).Start((q, start));
    return Animate(run, 10, state =>
    {
        var bob = Mass((l * Math.Sin(state[0]), -l * Math.Cos(state[0])), ink: Ink.Blue);
        var small = start * Math.Cos(w * run.Time);
        var guess = Mass((l * Math.Sin(small), -l * Math.Cos(small)), ink: Ink.Orange, pale: true);
        return [Rod((0, 0), guess, Ink.Orange, pale: true), guess, Rod((0, 0), bob, Ink.Blue), bob,
                Curve("energy error", run.Energy - run.InitialEnergy)];
    });
})
```

## The double pendulum in motion
Two rods swing, the outer mass draws its way, and a curve shows how far the energy strays from its true value.
level: further
kinds: interactive plot
tags: double pendulum, animation, trail, energy error, chaos
library: Physics.Mechanics, Physics.PointMass, Physics.MechanicalSystem, Core.Expressions.Var
expect: panel "upper angle, lower angle"

```csharp
var (g, l1, l2, m2) = (Var.New(), Var.New(), Var.New(), Var.New());
var (a, b) = (Var.New(), Var.New());
var pendulum = Mechanics.Particles([a, b],
    [new PointMass(1, l1 * Sin(a), -l1 * Cos(a)),
     new PointMass(m2, l1 * Sin(a) + l2 * Sin(b), -l1 * Cos(a) - l2 * Cos(b))],
    -g * l1 * Cos(a) - g * m2 * (l1 * Cos(a) + l2 * Cos(b)));
var upper = Knob("upper angle", -3.0, 3.0, 2.0, unit: "rad", step: 0.1);
var lower = Knob("lower angle", -3.0, 3.0, 2.0, unit: "rad", step: 0.1);
var second = Knob("lower length", 0.3, 1.5, 1.0, unit: "m", step: 0.1);
var mass = Knob("lower mass", 0.2, 3.0, 1.0, unit: "kg", step: 0.2);
Live([upper, lower, second, mass], v =>
{
    double long2 = v[second];
    // implicit midpoint with steps of 1/240 s: the energy wobbles around its value and does not run away
    var run = pendulum.Simulate(1.0 / 240, g.Is(10), l1.Is(1), l2.Is(long2), m2.Is(v[mass]))
        .Start((a, v[upper]), (b, v[lower]));
    return Animate(run, 10, q =>
    {
        var inner = Mass((Math.Sin(q[0]), -Math.Cos(q[0])), ink: Ink.Blue);
        var outer = Mass((inner.At.X + long2 * Math.Sin(q[1]), inner.At.Y - long2 * Math.Cos(q[1])),
            0.08 * Math.Cbrt(v[mass]), Ink.Green);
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
library: Physics.Mechanics, Physics.PointMass, Physics.MechanicalSystem, Core.Expressions.Var, Core.Expressions.Expression, Core.Expressions.VariableExpression
expect: panel "first angle, second angle"

```csharp
var (a, b, c, m3) = (Var.New(), Var.New(), Var.New(), Var.New());
VariableExpression[] angles = [a, b, c];
Expression[] masses = [1, 1, m3];
// mass number i hangs below the first i rods: add up their sines and cosines
Expression across = 0, up = 0, potential = 0;
var points = new List<PointMass>();
for (int i = 0; i < 3; i++)
{
    (across, up) = (across + Sin(angles[i]), up - Cos(angles[i]));
    points.Add(new PointMass(masses[i], across, up));
    potential += 10 * masses[i] * up;
}
var pendulum = Mechanics.Particles(angles, points, potential);
var first = Knob("first angle", -3.0, 3.0, 1.6, unit: "rad", step: 0.1);
var middle = Knob("second angle", -3.0, 3.0, 1.6, unit: "rad", step: 0.1);
var third = Knob("third angle", -3.0, 3.0, 1.6, unit: "rad", step: 0.1);
var bottom = Knob("third mass", 0.2, 3.0, 1.0, unit: "kg", step: 0.2);
Live([first, middle, third, bottom], v =>
{
    var run = pendulum.Simulate(1.0 / 240, m3.Is(v[bottom]))
        .Start((a, v[first]), (b, v[middle]), (c, v[third]));
    return Animate(run, 8, q =>
    {
        var shapes = new List<SceneShape>();
        ScenePoint top = (0, 0);
        for (int i = 0; i < 3; i++)
        {
            var bob = Mass((top.X + Math.Sin(q[i]), top.Y - Math.Cos(q[i])), i < 2 ? 0.08 : 0.08 * Math.Cbrt(v[bottom]), Ink.Violet);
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
kinds: interactive plot
tags: chaos, deterministic chaos, double pendulum, animation
library: Physics.Mechanics, Physics.PointMass, Physics.MechanicalSystem, Core.Expressions.Var
expect: panel "start angle, starts"

```csharp
var (a, b) = (Var.New(), Var.New());
var pendulum = Mechanics.Particles([a, b],
    [new PointMass(1, Sin(a), -Cos(a)), new PointMass(1, Sin(a) + Sin(b), -Cos(a) - Cos(b))],
    -10 * Cos(a) - 10 * (Cos(a) + Cos(b)));
// nothing here is random: every start gives the same motion each time. But a difference grows about tenfold again and
// again, and the error of the method is such a difference too, so late paths show the kind of motion, not the true path
var angle = Knob("start angle", 0.5, 3.0, 2.2, unit: "rad", step: 0.1);
var count = Knob("starts", 2, 24, 12, step: 1);
Live([angle, count], v =>
{
    var runs = Enumerable.Range(0, v.Whole(count))
        .Select(i => pendulum.Simulate(1.0 / 60).Start((a, v[angle] + i * 1e-6), (b, v[angle]))).ToArray();
    Console.WriteLine($"{runs.Length} starts, neighbours 0.000001 rad apart");
    return Animate(runs, 8, all => [.. all.SelectMany((q, i) =>
    {
        ScenePoint inner = (Math.Sin(q[0]), -Math.Cos(q[0]));
        ScenePoint outer = (inner.X + Math.Sin(q[1]), inner.Y - Math.Cos(q[1]));
        var ink = (Ink)(1 + i % 6);
        return new SceneShape[] { Path([(0, 0), inner, outer], ink, pale: true), Mass(outer, 0.04, ink, pale: true) };
    })], framesPerSecond: 30);
})
```

## Coupled pendulums and their beat
The swing wanders from one pendulum to the other and back; the simulation is set against the exact normal modes.
level: further
kinds: interactive plot
tags: coupled pendulums, beat, normal modes, animation, spring
library: Physics.Mechanics, Physics.MechanicalSystem, Core.Expressions.Var
expect: panel "coupling, left angle"

```csharp
// two pendulums of 1 m with small swings (the sine of an angle is taken as the angle), joined by a weak spring
var (coupling, a, b) = (Var.New(), Var.New(), Var.New());
var pair = Mechanics.Lagrangian([a, b], v => (v[a] * v[a] + v[b] * v[b]) / 2
    - (10 * (a * a + b * b) + coupling * (b - a) * (b - a)) / 2);
var strength = Knob("coupling", 0.5, 4, 1.5, step: 0.5);
var push = Knob("left angle", 0.1, 0.6, 0.4, unit: "rad", step: 0.05);
Live([strength, push], v =>
{
    // the two normal modes: both angles together, and against each other
    double together = Math.Sqrt(10), against = Math.Sqrt(10 + 2 * v[strength]);
    Console.WriteLine($"the swing returns to the left pendulum after {2 * Math.PI / (against - together):F1} s");
    var run = pair.Simulate(1.0 / 120, coupling.Is(v[strength])).Start((a, v[push]), (b, 0.0));
    return Animate(run, 12, q =>
    {
        // the start is half of each mode, so the exact motion is the sum of two cosines
        double exact = v[push] / 2 * (Math.Cos(together * run.Time) + Math.Cos(against * run.Time));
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
