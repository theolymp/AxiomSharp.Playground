# Orbits and space flight
Conic orbits, transfers, rockets and the five points where a small body can stay.

## Equal areas in equal times
Turn the eccentricity and the size: the planet rushes past the Sun and dawdles far out, and every slice has the same area.
level: first
kinds: interactive plot
tags: orbit, ellipse, Kepler, second law, period, astronomy
library: Astronomy.Orbit, Astronomy.EllipticOrbit, Astronomy.NominalConstants
expect: panel "eccentricity, semi-major axis"

```csharp
var shape = Knob("eccentricity", 0, 0.9, 0.6, step: 0.05);
var size = Knob("semi-major axis", 0.4, 3, 1, unit: "au", step: 0.2);
Live([shape, size], v =>
{
    var orbit = Orbit.Ellipse(NominalConstants.SolarGravitationalParameter, v.Quantity(size), v.Exact(shape));
    var years = orbit.Period.EvaluateDouble() / (365.25 * 86400);
    Console.WriteLine($"period {years:0.###} {(Math.Abs(years - 1) < 0.0005 ? "year" : "years")}");
    Console.WriteLine($"speed {orbit.PeriapsisSpeed.EvaluateDouble() / 1000:0.0} km/s nearest, {orbit.ApoapsisSpeed.EvaluateDouble() / 1000:0.0} km/s farthest");
    double e = v[shape], a = v[size], b = a * Math.Sqrt(1 - e * e);
    Console.WriteLine($"a quarter turn after periapsis takes {orbit.TimeSincePeriapsis(((Rational)90).Degrees()).EvaluateDouble() / 86400:0.0} days");
    ScenePoint At(double angle)
    {
        var r = a * (1 - e * e) / (1 + e * Math.Cos(angle));
        return (r * Math.Cos(angle), r * Math.Sin(angle));
    }
    // for the frames: where the body is after a share of the period, from Kepler's equation by iteration
    ScenePoint Then(double share)
    {
        double mean = 2 * Math.PI * share, big = Math.PI;
        for (var k = 0; k < 8; k++) big -= (big - e * Math.Sin(big) - mean) / (1 - e * Math.Cos(big));
        return (a * (Math.Cos(big) - e), b * Math.Sin(big));
    }
    ScenePoint[] ring = [.. Enumerable.Range(0, 49).Select(i => At(2 * Math.PI * i / 48))];
    ScenePoint[] spokes = [.. Enumerable.Range(0, 12).Select(i => Then(i / 12.0))];
    return Animate(8, t =>
    {
        var shapes = new List<SceneShape> { Path(ring), Mass((0, 0), a / 14, Ink.Orange) };
        foreach (var end in spokes) shapes.Add(Rod((0, 0), end, pale: true));
        shapes.Add(Mass(Then(t / 8 % 1), a / 30, Ink.Blue));
        return [.. shapes];
    }, title: "twelve slices of equal time", framesPerSecond: 12);
})
```

## An orbit seen from the side
Tilt the plane, turn the line where it crosses the reference plane, and walk round it.
level: further
kinds: interactive plot
tags: orbital elements, inclination, node, three dimensions, astronomy
library: Astronomy.Orbit, Astronomy.InclinedElements, Astronomy.OrbitState, Core.NumberSystems.Rational
expect: panel "inclination, node, periapsis angle"

```csharp
var tilt = Knob("inclination", 5, 175, 50, unit: "deg", step: 5);
var node = Knob("node", 0, 355, 30, unit: "deg", step: 5);
var turn = Knob("periapsis angle", 0, 355, 40, unit: "deg", step: 5);
var view = Knob("view from above", 0, 90, 20, unit: "deg", step: 5);
Live([tilt, node, turn, view], v =>
{
    var orbit = Orbit.FromPeriapsis(1, 1, new Rational(1, 2));
    // three exact points span the whole ellipse: periapsis, a quarter turn on and the focus
    double[] Place(int degrees) => [.. InclinedElements.Of(orbit, v.Quantity(tilt), v.Quantity(node), v.Quantity(turn), ((Rational)degrees).Degrees())
        .ToState().Position.ToArray().Select(c => c.Evaluate(8).ToDouble())];
    var near = Place(0);
    var side = Place(90);
    Console.WriteLine($"periapsis at ({near[0]:0.000}, {near[1]:0.000}, {near[2]:0.000})");
    Console.WriteLine($"a quarter turn on at ({side[0]:0.000}, {side[1]:0.000}, {side[2]:0.000})");
    var height = v[view];
    ScenePoint Seen(double x, double y, double z) => (x, z * Math.Cos(height) + y * Math.Sin(height));
    // periapsis distance 1 and eccentricity 1/2: parameter 3/2
    ScenePoint OnOrbit(double angle)
    {
        var r = 1.5 / (1 + 0.5 * Math.Cos(angle));
        double along = r * Math.Cos(angle) / 1, across = r * Math.Sin(angle) / 1.5;
        return Seen(along * near[0] + across * side[0], along * near[1] + across * side[1], along * near[2] + across * side[2]);
    }
    ScenePoint[] ring = [.. Enumerable.Range(0, 49).Select(i => OnOrbit(2 * Math.PI * i / 48))];
    ScenePoint[] plane = [.. Enumerable.Range(0, 37).Select(i => Seen(3 * Math.Cos(2 * Math.PI * i / 36), 3 * Math.Sin(2 * Math.PI * i / 36), 0))];
    return Animate(6, t =>
    [
        Path(plane, pale: true), Path(ring, Ink.Blue), Mass((0, 0), 0.15, Ink.Orange),
        Mass(OnOrbit(2 * Math.PI * (t / 6 % 1)), 0.08, Ink.Blue), Rod((0, 0), OnOrbit(0), Ink.Violet, pale: true)
    ], title: "orbit and reference plane", framesPerSecond: 15);
})
```

## Two burns to a higher orbit
Raise a satellite: one push at the start, half an ellipse, one push to round it off.
level: first
kinds: interactive plot
tags: Hohmann transfer, delta-v, satellite, astronomy
library: Astronomy.OrbitTransfer, Astronomy.TransferPlan, Astronomy.NominalConstants
expect: panel "start radius, target radius"

```csharp
var low = Knob("start radius", 7000, 12000, 7000, unit: "km", step: 500);
var high = Knob("target radius", 15000, 42000, 42000, unit: "km", step: 1500);
Live([low, high], v =>
{
    var plan = OrbitTransfer.Hohmann(NominalConstants.TerrestrialGravitationalParameter, v.Quantity(low), v.Quantity(high));
    var first = plan.Burns[0].EvaluateDouble();
    var second = plan.Burns[1].EvaluateDouble();
    Console.WriteLine($"first push {first / 1000:0.000} km/s, second push {second / 1000:0.000} km/s");
    Console.WriteLine($"together {plan.TotalDeltaV.EvaluateDouble() / 1000:0.000} km/s, on the way {plan.Duration.EvaluateDouble() / 3600:0.00} h");
    double r1 = v[low] / 1e6, r2 = v[high] / 1e6;    // in thousands of kilometres
    double a = (r1 + r2) / 2, e = (r2 - r1) / (r2 + r1);
    ScenePoint OnCircle(double r, double angle) => (r * Math.Cos(angle), r * Math.Sin(angle));
    ScenePoint Transfer(double angle) => OnCircle(a * (1 - e * e) / (1 + e * Math.Cos(angle)), angle);
    ScenePoint[] inner = [.. Enumerable.Range(0, 41).Select(i => OnCircle(r1, Math.PI * i / 20))];
    ScenePoint[] outer = [.. Enumerable.Range(0, 41).Select(i => OnCircle(r2, Math.PI * i / 20))];
    ScenePoint[] half = [.. Enumerable.Range(0, 21).Select(i => Transfer(Math.PI * i / 20))];
    return Animate(9, t =>
    {
        // three acts: on the low circle, on the ellipse (Kepler's equation solved by iteration), on the high circle
        ScenePoint ship;
        if (t < 3) ship = OnCircle(r1, 2 * Math.PI * t / 3);
        else if (t < 6)
        {
            double mean = Math.PI * (t - 3) / 3, big = mean;
            for (var k = 0; k < 30; k++) big = mean + e * Math.Sin(big);
            ship = (a * (Math.Cos(big) - e), a * Math.Sqrt(1 - e * e) * Math.Sin(big));
        }
        else ship = OnCircle(r2, Math.PI + 2 * Math.PI * (t - 6) / 12);
        var push = 1.2 * r2 / Math.Max(first, second) * 0.25;
        var shapes = new List<SceneShape>
        {
            Path(inner, pale: true), Path(outer, pale: true), Path(half, Ink.Violet), Mass((0, 0), 6.378, Ink.Blue),
            Mass(ship, r2 / 30, Ink.Orange),
        };
        shapes.Add(Arrow((r1, 0), (r1, push * first), Ink.Orange));
        shapes.Add(Arrow((-r2, 0), (-r2, -push * second), Ink.Orange));
        return [.. shapes];
    }, title: "transfer between two circles", framesPerSecond: 12);
})
```

## The rocket equation in every direction
Ask for the speed gained, the exhaust speed needed or the mass ratio needed.
level: first
kinds: interactive plot
tags: rocket equation, mass ratio, delta-v, astronomy, formula
library: Astronomy.OrbitFormulas, Astronomy.OrbitVariables, Physics.PhysicalFormula
expect: panel "solve for, exhaust speed"

```csharp
var wanted = Choice("solve for", "speed gained", "exhaust speed", "mass ratio");
var exhaust = Knob("exhaust speed", 2000, 4500, 3000, unit: "m/s", step: 100);
var full = Knob("mass ratio", 2, 20, 5, step: 1);
var gain = Knob("speed gained", 1000, 12000, 8000, unit: "m/s", step: 500);
Live([wanted, exhaust, full, gain], v =>
{
    var speed = v.Quantity(exhaust);
    var ratio = v.Exact(full);
    var delta = v.Quantity(gain);
    var which = v.Option(wanted);
    var answer = which switch
    {
        "speed gained" => OrbitFormulas.Rocket.Solve(OrbitVariables.DeltaV, OrbitVariables.ExhaustSpeed.Is(speed), OrbitVariables.MassRatio.Is(ratio)),
        "exhaust speed" => OrbitFormulas.Rocket.Solve(OrbitVariables.ExhaustSpeed, OrbitVariables.DeltaV.Is(delta), OrbitVariables.MassRatio.Is(ratio)),
        _ => OrbitFormulas.Rocket.Solve(OrbitVariables.MassRatio, OrbitVariables.DeltaV.Is(delta), OrbitVariables.ExhaustSpeed.Is(speed)),
    };
    Console.WriteLine($"{answer} = {answer.EvaluateDouble():0.###}");
    var ve = v[exhaust];
    return LinePlot("speed gained in km/s over mass ratio", 1, 20,
        ("exhaust speed set", m => ve * Math.Log(m) / 1000), ("speed wanted", m => v[gain] / 1000));
})
```

## Where a probe can stay
Five points turn with two bodies; below a level of the Jacobi constant the curves open and let a probe cross.
level: further
kinds: interactive plot
tags: Lagrange points, three bodies, zero-velocity curve, Jacobi constant, astronomy
library: Astronomy.RestrictedThreeBody, Astronomy.LagrangePoint, Astronomy.LagrangePointName, Core.NumberSystems.Rational
expect: panel "bodies, Jacobi constant"

```csharp
var pair = Choice("bodies", "1 to 10", "Earth and Moon", "two equal stars");
var level = Knob("Jacobi constant", 3, 4.2, 3.6, step: 0.05);
// the share of the smaller body; the five points are solved once for each pair
var pairs = new[] { new Rational(1, 11), new Rational(12, 1000), new Rational(1, 2) }.Select(mu =>
{
    var system = RestrictedThreeBody.Normalised(mu);
    var marks = system.Points.Select(p => ($"{p.Name}", p.X.Evaluate(8).ToDouble(), p.Y.Evaluate(8).ToDouble())).ToArray();
    return (Share: mu.ToDouble(), Marks: marks, Stable: system.Stability(LagrangePointName.L4));
}).ToArray();
Live([pair, level], v =>
{
    var (m, marks, stable) = pairs[Array.IndexOf(["1 to 10", "Earth and Moon", "two equal stars"], v.Option(pair))];
    // twice the potential of the turning frame; the zero-velocity curve is where it equals C
    double Twice(double x, double y)
        => x * x + y * y + 2 * (1 - m) / Math.Sqrt((x + m) * (x + m) + y * y) + 2 * m / Math.Sqrt((x - 1 + m) * (x - 1 + m) + y * y) + m * (1 - m);
    foreach (var (name, x, y) in marks)
        if (name is "L1" or "L2" or "L4") Console.WriteLine($"{name}: C = {Twice(x, y):0.0000}");
    Console.WriteLine($"L4 is {stable}");
    return ContourPlot("zero-velocity curve", Twice, [v[level]], -1.8, 1.8, -1.35, 1.35, marks);
})
```

## From speed and direction to an orbit
Start beside the planet and see whether the path closes, escapes or falls.
level: further
kinds: interactive plot
tags: state vector, orbital elements, escape speed, ellipse, hyperbola, astronomy
library: Astronomy.OrbitState, Astronomy.ConicElements, Physics.VectorQuantity, Core.NumberSystems.Rational
expect: panel "speed across, speed outward"

```csharp
var across = Knob("speed across", 0.3, 1.7, 1.2, step: 0.1);
var outward = Knob("speed outward", -1, 1, 0.2, step: 0.1);
Live([across, outward], v =>
{
    // start one unit out around a mass with mu = 1: a circle needs the speed 1, escape the speed sqrt(2)
    var state = OrbitState.From(1, VectorQuantity.Of("m", 1, 0, 0), VectorQuantity.Of("m/s", (Rational)v.Exact(outward), (Rational)v.Exact(across), 0));
    var conic = (ConicElements)state.ToElements();
    var e = conic.Orbit.Eccentricity.Evaluate(8).ToDouble();
    var p = conic.Orbit.SemiLatusRectum.EvaluateDouble();
    Console.WriteLine($"{conic.Orbit.Kind}: eccentricity {conic.Orbit.Eccentricity} = {e:0.000}");
    Console.WriteLine($"parameter {p:0.000}, energy {conic.Orbit.SpecificEnergy.EvaluateDouble():0.000}");
    double u = v[outward], w = v[across];
    // the start lies at this true anomaly
    var now = Math.Atan2(u * w, w * w - 1);
    var limit = e < 1 ? Math.PI : Math.Acos(-1 / e) - 0.25;
    ScenePoint At(double nu)
    {
        var r = p / (1 + e * Math.Cos(nu));
        return (r * Math.Cos(nu - now), r * Math.Sin(nu - now));
    }
    ScenePoint[] path = [.. Enumerable.Range(0, 145).Select(i => At(-limit + 2 * limit * i / 144)).Where(q => q.X * q.X + q.Y * q.Y < 100)];
    return Animate(1, _ => [Path(path, Ink.Blue), Mass((0, 0), 0.12, Ink.Orange), Mass((1, 0), 0.07, Ink.Violet),
        Arrow((1, 0), (1 + 0.7 * u, 0.7 * w), Ink.Violet)], title: "orbit") with { Motion = null };
})
```
