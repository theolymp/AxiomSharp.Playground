# Motion and forces
Formulas that solve for any of their quantities, and vectors with units.

## One formula, any unknown
The same law gives the speed, the time or a rearranged expression, exactly.
level: first
tags: kinematics, formula, solve, velocity
library: Physics.PhysicsFormulas, Physics.PhysicsFormulas+Kinematics, Physics.PhysicsVariables
expect: console "speed 11 m/s"

```csharp
var (speed, start) = (PhysicsVariables.Velocity, PhysicsVariables.InitialVelocity);
var (gain, time) = (PhysicsVariables.Acceleration, PhysicsVariables.Time);
var law = PhysicsFormulas.Kinematics.VelocityTime;
// a plain number counts in the SI unit of the variable
Console.WriteLine($"speed {law.Solve(speed, start.Is(5.MetersPerSecond()), gain.Is(3.Over(2).MetersPerSecondSquared()), time.Is(4.Seconds()))}");
Console.WriteLine($"time to reach 20 m/s: {law.Solve(time, speed.Is(20.MetersPerSecond()), start.Is(5.MetersPerSecond()), gain.Is(3.Over(2).MetersPerSecondSquared()))}");
law.SolveFor(time)
```

## Two moments for the same place
A thrown stone passes a height twice, and both times come out exactly.
level: first
tags: kinematics, quadratic, two solutions
library: Physics.PhysicsFormulas, Physics.PhysicsFormulas+Kinematics, Physics.PhysicsVariables
expect: text "[1 s, 2 s]"

```csharp
PhysicsFormulas.Kinematics.Displacement.SolveAll(PhysicsVariables.Time,
    PhysicsVariables.Displacement.Is(10.Meters()), PhysicsVariables.InitialVelocity.Is(15.MetersPerSecond()), PhysicsVariables.Acceleration.Is((-10).MetersPerSecondSquared()))
```

## Newton with every step
The second law is rearranged, filled in and given its unit, one line at a time.
level: first
kinds: steps
tags: newton, steps, acceleration
library: Core.Expressions.Steps, Physics.PhysicsFormulas, Physics.PhysicsFormulas+Dynamics, Physics.PhysicsVariables
expect: text "Newton"

```csharp
var solution = Steps.Capture(() => PhysicsFormulas.Dynamics.NewtonSecondLaw.Solve(PhysicsVariables.Acceleration,
    PhysicsVariables.Force.Is(3.Kilonewtons()), PhysicsVariables.Mass.Is(1200.Kilograms())));
solution.Steps
```

## A throw with sliders
Change the speed and the angle and watch the path of a ball without air.
level: first
kinds: interactive plot
tags: projectile, parabola, slider, motion
expect: panel "speed, angle"

```csharp
var speed = Knob("speed", 5, 40, 20, unit: "m/s", step: 1);
var angle = Knob("angle", 5, 85, 45, unit: "deg", step: 5);
Live([speed, angle], v =>
{
    var (vx, vy) = (v[speed] * Math.Cos(v[angle]), v[speed] * Math.Sin(v[angle]));
    var range = 2 * vx * vy / 9.80665;
    Console.WriteLine($"flight {2 * vy / 9.80665:F2} s, range {range:F1} m");
    return LinePlot("height (m) over distance (m)", 0, range, ("path", d => d * vy / vx - 9.80665 * d * d / (2 * vx * vx)));
})
```

## Speeds with units
Kilometres per hour and minutes go in, kilometres come out, and wrong units are refused.
level: first
tags: units, dimensions, speed
library: Physics.PhysicsFormulas, Physics.PhysicsFormulas+Kinematics, Units.Core.Quantity
expect: console "36 km"

```csharp
var law = PhysicsFormulas.Kinematics.UniformMotion;
var way = law.SolveQuantity("s", ("v", Quantity.Parse("72 km/h")), ("t", Quantity.Parse("30 min")));
Console.WriteLine($"{way.In("km")} km");
try { law.SolveQuantity("s", ("v", Quantity.Parse("72 km")), ("t", Quantity.Parse("30 min"))); }
catch (Exception e) { Console.WriteLine(e.GetType().Name); }
```

## Turning force of a wrench
The cross product of lever arm and force gives the torque with its direction.
level: further
tags: torque, vector, cross product
library: Physics.VectorQuantity, Physics.VectorLaws
expect: text "(0, 0, 12) J"

```csharp
var lever = VectorQuantity.Of("cm", 40, 0, 0);
var push = VectorQuantity.Of("N", 0, 30, 0);
VectorLaws.Torque(lever, push)
```

## A charged particle in two fields
The electric and the magnetic force on a moving charge add up as vectors.
level: further
tags: lorentz force, magnetic field, vector
library: Physics.VectorLaws, Units.Core.Quantity, Physics.VectorQuantity
expect: text "(26, 0, 0) N"

```csharp
VectorLaws.LorentzForce(2.Coulombs(),
    VectorQuantity.Of("V/m", 1, 0, 0), VectorQuantity.Of("m/s", 0, 3, 0), VectorQuantity.Of("T", 0, 0, 4))
```

## Two cars that stick together
Momentum is kept in a collision, the energy of motion is not.
level: further
tags: momentum, collision, energy
library: Physics.VectorLaws, Units.Core.Quantity, Physics.VectorQuantity
expect: text "(12, 6, 0) m/s"

```csharp
var together = VectorLaws.InelasticCollision(1200.Kilograms(), VectorQuantity.Of("m/s", 20, 0, 0),
    800.Kilograms(), VectorQuantity.Of("m/s", 0, 15, 0));
together
```

## Is the formula dimensionally sound
Both sides of a law must carry the same combination of mass, length and time.
level: further
tags: dimension, units, check
library: Physics.PhysicsFormulas, Physics.PhysicsFormulas+WorkEnergy, Physics.PhysicsVariables
expect: console "consistent: True"

```csharp
var kinetic = PhysicsFormulas.WorkEnergy.KineticEnergy;
Console.WriteLine($"consistent: {kinetic.IsDimensionallyConsistent()}");
Console.WriteLine($"right side: {kinetic.DimensionOf(kinetic.Right)}");
PhysicsVariables.Energy.Unit
```

## Your own law under a root
A formula written by hand is solved backwards, and a false root is left out.
level: advanced
tags: formula, roots, free fall, own law
library: Core.Expressions.Expression, Physics.PhysicalFormula, Physics.PhysicalVariable, Units.Quantities.Speed, Units.Quantities.Acceleration, Units.Quantities.Length
expect: console "height for +14 m/s: 10"

```csharp
var (v, g, h) = (Expression.Variable("v"), Expression.Variable("g"), Expression.Variable("h"));   // a law knows its letters by name
var speed = new PhysicalVariable<Speed>("v", "v", "speed", "m/s");
var gravity = new PhysicalVariable<Acceleration>("g", "g", "fall acceleration", "m/s^2");
var height = new PhysicalVariable<Length>("h", "h", "height", "m");
var fall = new PhysicalFormula("Fall speed", "Kinematics", v, Expression.Sqrt(2 * g * h),
    [speed, gravity, height]);
Console.WriteLine($"height for +14 m/s: {string.Join(", ", fall.SolveAll(height, speed.Is(14.MetersPerSecond()), gravity.Is(49.Over(5).MetersPerSecondSquared())))}");
Console.WriteLine($"heights for -14 m/s: {fall.SolveAll(height, speed.Is((-14).MetersPerSecond()), gravity.Is(49.Over(5).MetersPerSecondSquared())).Count}");
fall.SolveFor(height)
```

## How fast from how high
All the energy of height turns into speed: change the mass and see that it does not matter.
level: first
kinds: interactive plot
tags: energy, free fall, mass, speed
library: Physics.PhysicsFormulas, Physics.PhysicsFormulas+WorkEnergy, Physics.PhysicsVariables
expect: panel "mass, height"

```csharp
var mass = Knob("mass", 1, 100, 70, unit: "kg", step: 1);
var height = Knob("height", 1, 50, 10, unit: "m", step: 1);
Live([mass, height], v =>
{
    var (m, h) = (PhysicsVariables.Mass, PhysicsVariables.Height);
    var energy = PhysicsFormulas.WorkEnergy.PotentialEnergy.Solve(PhysicsVariables.Energy, m.Is(v.Quantity(mass)), h.Is(v.Quantity(height)));
    var speeds = PhysicsFormulas.WorkEnergy.KineticEnergy.SolveAll(PhysicsVariables.Velocity, PhysicsVariables.Energy.Is(energy), m.Is(v.Quantity(mass)));
    Console.WriteLine($"energy {energy}, speed {Math.Abs(speeds[0].EvaluateDouble()):F2} m/s");
    return LinePlot("speed (m/s) over height (m)", 0, 50, ("any mass", d => Math.Sqrt(2 * 9.80665 * d)), ("chosen height", _ => Math.Sqrt(2 * 9.80665 * v[height])));
})
```

## A beam on a pivot
Move the pivot and see which force the far end needs and how much the bearing has to carry.
level: first
kinds: interactive plot
tags: lever, torque, equilibrium, bearing reaction
library: Physics.Lever, Units.Quantities.Si-1, Units.Quantities.Length, Units.Quantities.Force
expect: panel "load, counterweight"

```csharp
var load = Knob("load", 10, 100, 60, unit: "N", step: 10);
var counter = Knob("counterweight", 10, 100, 40, unit: "N", step: 10);
var support = Knob("pivot", 0.5, 2.5, 1, unit: "m", step: 0.25);
var beam = Knob("beam", 0, 10, 2, unit: "kg", step: 1);
Live([load, counter, support, beam], v =>
{
    var lever = new Lever(length: 3.Meters(), pivot: v.Quantity(support)).Load(0.Meters(), v.Quantity(load));
    if (v[beam] > 0) lever = lever.WithOwnWeight(v.Quantity(beam));
    double pivot = v[support], weight = v[beam] * 9.80665;
    // where does the counterweight balance? Off the beam: then hold the right end with the force that is needed
    var needed = lever.BalancingForce(3.Meters());
    double where = 3, force = needed.EvaluateDouble();
    Si<Length> at = 3.Meters();
    Si<Force> held = needed;
    var name = "force";
    Console.WriteLine($"at the right end {Math.Abs(force):F1} N must {(force < 0 ? "lift" : "press down")}");
    try
    {
        var place = lever.BalancingPosition(v.Quantity(counter));
        (where, force, at, held, name) = (place.EvaluateDouble(), v[counter], place, v.Quantity(counter), "counterweight");
        Console.WriteLine($"the counterweight balances {where:F3} m from the left end");
    }
    catch (ArgumentException) { Console.WriteLine("the counterweight finds no place on the beam"); }
    var balanced = lever.Load(at, held);
    var bearing = balanced.Reaction.Vertical.EvaluateDouble();
    Console.WriteLine($"the bearing pushes up with {bearing:F1} N");
    const double scale = 0.006;   // metres of arrow per newton
    ScenePoint Tip(double x, double f) => (x, -scale * f);
    var shapes = new List<SceneShape>
    {
        Path([(0, 0), (3, 0)]), Path([(pivot, 0), (pivot - 0.1, -0.17), (pivot + 0.1, -0.17), (pivot, 0)]),
        Arrow((0, 0), Tip(0, v[load]), Ink.Blue), Note((0.15, -scale * v[load] - 0.1), $"load {v[load]:F0} N", Ink.Blue),
        Arrow((where, 0), Tip(where, force), Ink.Green),
        Note((where, -scale * force + (force > 0 ? -0.1 : 0.06)), $"{name} {Math.Abs(force):F1} N", Ink.Green),
        Arrow((pivot, -0.17 - scale * bearing), (pivot, -0.17), Ink.Orange),
        Note((pivot, -0.27 - scale * bearing), $"bearing {bearing:F1} N", Ink.Orange),
    };
    if (weight > 0) shapes.AddRange([Arrow((1.5, 0), Tip(1.5, weight), Ink.Violet), Note((1.5, 0.08), $"beam {weight:F1} N", Ink.Violet)]);
    // a still picture: the lever is at rest
    return Scene([.. shapes], title: "lever in balance");
})
```

## Will the plate yield
Mohr circles of a plane stress, and where that stress lies against the limits of Tresca and von Mises.
level: further
kinds: interactive plot
tags: stress, Mohr circle, yield, von Mises, Tresca
library: Physics.StressTensor, Physics.YieldComparison
expect: panel "stress x, stress y, shear, yield"

```csharp
var sx = Knob("stress x", -100, 100, 40, unit: "MPa", step: 5);
var sy = Knob("stress y", -100, 100, -40, unit: "MPa", step: 5);
var shear = Knob("shear", -80, 80, 30, unit: "MPa", step: 5);
var limit = Knob("yield", 40, 150, 95, unit: "MPa", step: 5);                  // an example value

Live([sx, sy, shear, limit], v =>
{
    var stress = StressTensor.Plane(v.Exact(sx).Pascals(), v.Exact(sy).Pascals(), v.Exact(shear).Pascals());
    var verdict = stress.Compare(v.Exact(limit).Pascals());
    Console.WriteLine($"von Mises: {verdict.VonMises}, Tresca: {verdict.Tresca}");

    // the two principal stresses in the plane (the third is zero), in units of the yield stress
    var (x, y, t, y0) = (v.Shown(sx), v.Shown(sy), v.Shown(shear), v.Shown(limit));
    var radius = Math.Sqrt((x - y) * (x - y) / 4 + t * t);
    var (a, b) = (((x + y) / 2 + radius) / y0, ((x + y) / 2 - radius) / y0);
    ScenePoint At(double p, double q) => (100 * p, 100 * q);
    var ellipse = Enumerable.Range(0, 73).Select(i => i * Math.PI / 36)
        .Select(w => At(Math.Cos(w) + Math.Sin(w) / Math.Sqrt(3), Math.Cos(w) - Math.Sin(w) / Math.Sqrt(3)));
    var limits = Scene(
    [
        Path([At(-1.7, 0), At(1.7, 0)], pale: true), Path([At(0, -1.7), At(0, 1.7)], pale: true),
        Path([.. ellipse], Ink.Blue), Path([At(1, 0), At(1, 1), At(0, 1), At(-1, 0), At(-1, -1), At(0, -1), At(1, 0)], Ink.Orange),
        Mass(At(a, b), 5, Ink.Violet), Note(At(-1.2, 1.35), "von Mises", Ink.Blue), Note(At(1.25, -1.3), "Tresca", Ink.Orange),
    ], title: "principal stresses against the limits");
    return Stack(Drawing(stress.ToSvg()), limits);
})
```
