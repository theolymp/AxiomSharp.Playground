# Motion and forces
Formulas that solve for any of their quantities, and vectors with units.

## One formula, any unknown
The same law gives the speed, the time or a rearranged expression, exactly.
level: first
tags: kinematics, formula, solve, velocity
library: Physics.PhysicsFormulas, Physics.PhysicsFormulas+Kinematics
expect: console "speed 11 m/s"

```csharp
var law = PhysicsFormulas.Kinematics.VelocityTime;
Console.WriteLine($"speed {law.Solve("v", ("v0", 5), ("a", 3.Over(2)), ("t", 4))} m/s");
Console.WriteLine($"time to reach 20 m/s: {law.Solve("t", ("v", 20), ("v0", 5), ("a", 3.Over(2)))} s");
law.SolveFor("t")
```

## Two moments for the same place
A thrown stone passes a height twice, and both times come out exactly.
level: first
tags: kinematics, quadratic, two solutions
library: Physics.PhysicsFormulas, Physics.PhysicsFormulas+Kinematics
expect: text "[1, 2]"

```csharp
PhysicsFormulas.Kinematics.Displacement.SolveAll("t", ("s", 10), ("v0", 15), ("a", -10))
```

## Newton with every step
The second law is rearranged, filled in and given its unit, one line at a time.
level: first
kinds: steps
tags: newton, steps, acceleration
library: Core.Expressions.Steps, Physics.PhysicsFormulas, Physics.PhysicsFormulas+Dynamics
expect: text "Newton"

```csharp
var solution = Steps.Capture(() => PhysicsFormulas.Dynamics.NewtonSecondLaw.Solve("a", ("F", 3000), ("m", 1200)));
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
    var (vx, vy) = (v[speed] * Math.Cos(v[angle] * Math.PI / 180), v[speed] * Math.Sin(v[angle] * Math.PI / 180));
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
VectorLaws.LorentzForce(new Quantity(2, "C"),
    VectorQuantity.Of("V/m", 1, 0, 0), VectorQuantity.Of("m/s", 0, 3, 0), VectorQuantity.Of("T", 0, 0, 4))
```

## Two cars that stick together
Momentum is kept in a collision, the energy of motion is not.
level: further
tags: momentum, collision, energy
library: Physics.VectorLaws, Units.Core.Quantity, Physics.VectorQuantity
expect: text "(12, 6, 0) m/s"

```csharp
var together = VectorLaws.InelasticCollision(new Quantity(1200, "kg"), VectorQuantity.Of("m/s", 20, 0, 0),
    new Quantity(800, "kg"), VectorQuantity.Of("m/s", 0, 15, 0));
together
```

## Is the formula dimensionally sound
Both sides of a law must carry the same combination of mass, length and time.
level: further
tags: dimension, units, check
library: Physics.PhysicsFormulas, Physics.PhysicsFormulas+WorkEnergy
expect: console "consistent: True"

```csharp
var kinetic = PhysicsFormulas.WorkEnergy.KineticEnergy;
Console.WriteLine($"consistent: {kinetic.IsDimensionallyConsistent()}");
Console.WriteLine($"right side: {kinetic.DimensionOf(kinetic.Right)}");
kinetic.Variable("E").Unit
```

## Your own law under a root
A formula written by hand is solved backwards, and a false root is left out.
level: advanced
tags: formula, roots, free fall, own law
library: Core.Expressions.Expression, Physics.PhysicalFormula, Physics.PhysicalVariable
expect: console "height for +14 m/s: 10"

```csharp
var (v, g, h) = (Expression.Variable("v"), Expression.Variable("g"), Expression.Variable("h"));
var fall = new PhysicalFormula("Fall speed", "Kinematics", v, Expression.Sqrt(2 * g * h),
    [new PhysicalVariable("v", "v", "speed", "m/s"), new PhysicalVariable("g", "g", "fall acceleration", "m/s^2"), new PhysicalVariable("h", "h", "height", "m")]);
Console.WriteLine($"height for +14 m/s: {string.Join(", ", fall.SolveAll("h", ("v", 14), ("g", 49.Over(5))))}");
Console.WriteLine($"heights for -14 m/s: {fall.SolveAll("h", ("v", -14), ("g", 49.Over(5))).Count}");
fall.SolveFor("h")
```
