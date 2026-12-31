# Collisions and contacts
What happens in the instant two bodies touch, computed from momentum, restitution and friction.

## Two carts on an air track
Momentum survives every impact, and the restitution decides how much of the motion energy does.
level: first
kinds: interactive plot
tags: collision, momentum, restitution, air track
library: Physics.MovingBody, Physics.Collision
expect: panel "left cart, right cart"

```csharp
var leftMass = Knob("left cart", 100, 500, 300, unit: "g", step: 100);
var rightMass = Knob("right cart", 100, 500, 100, unit: "g", step: 100);
var leftSpeed = Knob("left speed", 0.2, 1, 0.6, unit: "m/s", step: 0.1);
var rightSpeed = Knob("right speed", -0.6, 0.4, 0, unit: "m/s", step: 0.1);
var bounce = Knob("restitution", 0, 1, 1, step: 0.25);
Live([leftMass, rightMass, leftSpeed, rightSpeed, bounce], v =>
{
    var left = new MovingBody(v.Quantity(leftMass), v.Quantity(leftSpeed));
    var right = new MovingBody(v.Quantity(rightMass), v.Quantity(rightSpeed));
    double u1 = v[leftSpeed], u2 = v[rightSpeed], w1 = 0.1 + 0.15 * v[leftMass], w2 = 0.1 + 0.15 * v[rightMass];
    var (after1, after2, hitAt) = (u1, u2, double.PositiveInfinity);
    if (u1 > u2)
    {
        // exact: momentum is kept, and the carts part with restitution times the speed they met with
        var hit = Collision.Between(left, right, v.Exact(bounce));
        Console.WriteLine($"after the impact: {hit[left]} and {hit[right]}");
        Console.WriteLine($"impulse {hit.Impulse}, energy lost {hit.EnergyLost}");
        (after1, after2) = (hit[left].EvaluateDouble(), hit[right].EvaluateDouble());
        hitAt = (1 - w1 - w2) / (u1 - u2);
    }
    else Console.WriteLine("the carts never meet");
    return Animate(4, time =>
    {
        double before = Math.Min(time, hitAt), since = time - before;
        double x1 = -1 + u1 * before + after1 * since, x2 = u2 * before + after2 * since;
        var (v1, v2) = since > 0 ? (after1, after2) : (u1, u2);
        SceneShape Cart(double x, double w, Ink ink) => Path([(x - w, 0), (x + w, 0), (x + w, 0.22), (x - w, 0.22), (x - w, 0)], ink);
        return [Rod((-2, -0.03), (4, -0.03)), Cart(x1, w1, Ink.Blue), Cart(x2, w2, Ink.Green),
                Arrow((x1, 0.34), (x1 + 0.6 * v1, 0.34), Ink.Blue), Arrow((x2, 0.46), (x2 + 0.6 * v2, 0.46), Ink.Green),
                Curve("kinetic energy (J)", (v[leftMass] * v1 * v1 + v[rightMass] * v2 * v2) / 2)];
    }, title: "air track");
})
```

## A ball that bounces to rest
Each bounce keeps only a fraction of the speed, so infinitely many bounces still end after a finite time.
level: further
kinds: interactive plot
tags: bounce, contact, restitution, simulation
library: Physics.Contact, Physics.Mechanics, Physics.MechanicalSystem, Physics.MechanicalSimulator-1, Core.Expressions.Var
expect: panel "restitution, drop height"

```csharp
var bounce = Knob("restitution", 0.3, 0.9, 0.8, step: 0.1);
var drop = Knob("drop height", 0.5, 2, 1, unit: "m", step: 0.25);
Live([bounce, drop], v =>
{
    var level = Var.New();   // the height of the ball's lowest point
    var floor = new Contact(level, v.Exact(bounce), restSpeed: 0.05);
    var ball = Mechanics.Lagrangian(level, u => u * u / 2 - 981 * level / 100).WithContact(floor);
    double fall = Math.Sqrt(2 * v[drop] / 9.81), e = v[bounce];
    // every flight lasts e times as long as the one before: a geometric series with a finite sum
    Console.WriteLine($"first impact at {fall:F3} s, at rest after {fall * (1 + e) / (1 - e):F3} s");
    var run = ball.Simulate(1.0 / 120).Start((level, v[drop]));
    return Animate(run, 5, q =>
        [Rod((-1, -0.02), (1, -0.02)), Rod((-0.3, v[drop] + 0.16), (0.3, v[drop] + 0.16), pale: true), Mass((0, q[0] + 0.08), 0.08, Ink.Orange),
         Curve("height (m)", q[0], Ink.Blue), Curve("energy lost to impacts", run.EnergyLostToImpacts)],
        title: "bouncing ball");
})
```

## Newton's cradle
Five pendulums that only forbid each other to pass hand on exactly as many balls as you lifted.
level: further
kinds: interactive plot
tags: Newton's cradle, contact, elastic impact, simulation
library: Physics.Contact, Physics.Mechanics, Physics.MechanicalSystem, Physics.MechanicalSimulator-1, Core.Expressions.Var, Core.Expressions.VariableExpression
expect: panel "release angle, balls lifted"

```csharp
var release = Knob("release angle", 10, 50, 30, unit: "deg", step: 5);
var lifted = Knob("balls lifted", 1, 2, 1, step: 1);
Live([release, lifted], v =>
{
    const int count = 5;
    var (first, second, third, fourth, fifth) = (Var.New(), Var.New(), Var.New(), Var.New(), Var.New());
    VariableExpression[] swing = [first, second, third, fourth, fifth];
    var cradle = Mechanics.Lagrangian(swing, u => Enumerable.Range(0, count)
        .Select(i => u[swing[i]] * u[swing[i]] / 2 + 10 * Cos(swing[i])).Aggregate((sum, term) => sum + term));
    // neighbours cannot pass each other: at equal angles the balls just touch
    for (var i = 1; i < count; i++) cradle = cradle.WithContact(Contact.Elastic(swing[i] - swing[i - 1]));
    var run = cradle.Simulate(1.0 / 120).Start([.. Enumerable.Range(0, count)
        .Select(i => (swing[i], i < v.Whole(lifted) ? -v[release] : 0.0))]);
    return Animate(run, 4, q =>
    {
        var shapes = new List<SceneShape> { Rod((-0.2, 0), (1, 0)) };
        for (var i = 0; i < count; i++)
        {
            var ball = Mass((0.2 * i + Math.Sin(q[i]), -Math.Cos(q[i])), 0.1, i < v.Whole(lifted) ? Ink.Blue : Ink.Violet);
            shapes.AddRange([Rod((0.2 * i, 0), ball), ball]);
        }
        shapes.Add(Curve("energy error", run.Energy - run.InitialEnergy));
        return [.. shapes];
    }, title: "Newton's cradle", framesPerSecond: 30);
})
```

## A pendulum against a stop
A peg that the bob cannot pass cuts one side off the swing, and a soft hit takes energy out each time.
level: further
kinds: interactive plot
tags: pendulum, impact, restitution, simulation
library: Physics.Contact, Physics.Mechanics, Physics.MechanicalSystem, Physics.MechanicalSimulator-1, Core.Expressions.Var, Core.NumberSystems.Rational
expect: panel "release angle, stop angle"

```csharp
var release = Knob("release angle", 10, 90, 50, unit: "deg", step: 5);
var stopAt = Knob("stop angle", -40, 0, -10, unit: "deg", step: 5);
var bounce = Knob("restitution", 0, 1, 0.8, step: 0.1);
Live([release, stopAt, bounce], v =>
{
    var swing = Var.New();   // the angle from the hanging position
    double wall = v[stopAt];
    var stop = new Contact(swing - Rational.FromDouble(wall), v.Exact(bounce), restSpeed: 0.05);
    var pendulum = Mechanics.Lagrangian(swing, u => u * u / 2 + 10 * Cos(swing)).WithContact(stop);
    var run = pendulum.Simulate(1.0 / 240).Start((swing, v[release]));
    ScenePoint At(double angle, double r) => (r * Math.Sin(angle), -r * Math.Cos(angle));
    return Animate(run, 8, q =>
    {
        var bob = Mass(At(q[0], 1), 0.09, Ink.Blue);
        return [Rod((0, 0), bob), bob, Rod(At(wall - 0.09, 0.8), At(wall - 0.09, 1.2), Ink.Orange),
                Curve("energy lost to impacts", run.EnergyLostToImpacts)];
    }, title: "pendulum against a stop");
})
```

## Smooth and rough discs
A glancing hit between smooth discs only pushes along the line of centres; friction also pushes sideways and trades spin for speed.
level: advanced
kinds: interactive plot
tags: oblique impact, friction, spin, discs
library: Physics.ContactBody, Physics.Collision, Physics.VectorQuantity, Units.Core.Quantity, Core.NumberSystems.Rational
expect: panel "offset, friction"

```csharp
var offset = Knob("offset", 0, 18, 10, unit: "cm", step: 2);
var grip = Knob("friction", 0, 1, 0.2, step: 0.05);
var turning = Knob("first spin", -40, 40, 20, unit: "rad/s", step: 5);
Live([offset, grip, turning], v =>
{
    var radius = new Quantity(10, "cm");
    var first = ContactBody.Disc(1, radius, VectorQuantity.Of("m/s", 1, 0), v.Quantity(turning));
    var second = ContactBody.Disc(1, radius, VectorQuantity.Of("m/s", 0, 0));
    // the centre line at the touch, as an exact unit vector from the tangent of its half angle
    var half = new Rational((long)Math.Round(1000 * Math.Tan(Math.Asin(v[offset] / 0.2) / 2)), 1000);
    var (across, along) = (2 * half / (1 + half * half), (1 - half * half) / (1 + half * half));
    var hit = Collision.Between(first, second, VectorQuantity.Of("m", along, across), 1, v.Exact(grip));
    Console.WriteLine($"contact: {hit.Regime}");
    double[] Motion(ContactBody body) => [hit[body].Velocity[0].EvaluateDouble(), hit[body].Velocity[1].EvaluateDouble(), hit[body].Spin[0].EvaluateDouble()];
    double[] one = Motion(first), two = Motion(second);
    Console.WriteLine($"first:  ({one[0]:F3}, {one[1]:F3}) m/s, spin {one[2]:F1} rad/s");
    Console.WriteLine($"second: ({two[0]:F3}, {two[1]:F3}) m/s, spin {two[2]:F1} rad/s");
    const double meet = 0.6;   // seconds until the discs touch
    ScenePoint touch = (-0.2 * along.ToDouble(), -0.2 * across.ToDouble()), rest = (0, 0), start = (touch.X - meet, touch.Y);
    return Animate(1.6, time =>
    {
        double before = Math.Min(time, meet), since = time - before;
        ScenePoint a = (start.X + before + one[0] * since, start.Y + one[1] * since);
        ScenePoint b = (two[0] * since, two[1] * since);
        var shapes = new List<SceneShape> { Path([start, touch], Ink.Blue, pale: true),
            Path([touch, (touch.X + one[0], touch.Y + one[1])], Ink.Blue, pale: true),
            Path([rest, (two[0], two[1])], Ink.Green, pale: true) };
        void Disc(ScenePoint at, double angle, Ink ink)
            => shapes.AddRange([Mass(at, 0.1, ink, pale: true), Rod(at, (at.X + 0.1 * Math.Cos(angle), at.Y + 0.1 * Math.Sin(angle)), ink)]);
        double spin = v[turning] * before;
        Disc(a, spin + one[2] * since, Ink.Blue);
        Disc(b, two[2] * since, Ink.Green);
        return [.. shapes];
    }, title: "two discs");
})
```
