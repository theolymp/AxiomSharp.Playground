# Iteration and chaos
The same rule applied again and again: rest, rhythm and disorder.

## Climb the cobweb
Follow the steps between the parabola and the diagonal: they settle, circle or never repeat.
level: first
kinds: interactive plot
tags: logistic map, cobweb, iteration, chaos
library: Dynamics.IteratedMap, Core.Expressions.Var
expect: panel "rate, start"

```csharp
var rate = Knob("rate", 2.4, 4, 3.2, step: 0.05);
var start = Knob("start", 0.05, 0.95, 0.1, step: 0.05);
var x = Var.New();
var r = Var.New();
var logistic = new IteratedMap((x, r * x * (1 - x)));
Live([rate, start], v =>
{
    var grow = v[rate];
    var orbit = logistic.Compile<double>((r, grow)).Orbit(60, (x, v[start]));
    Console.WriteLine("last four: " + string.Join(", ", orbit[x][^4..].Select(y => y.ToString("0.0000"))));
    var web = orbit.Cobweb;
    ScenePoint[] parabola = [.. Enumerable.Range(0, 61).Select(i => (ScenePoint)(i / 60.0, grow * (i / 60.0) * (1 - i / 60.0)))];
    return Animate(6, t =>
    {
        var shown = 2 + (int)((web.Length - 2) * Math.Min(1, t / 5));
        ScenePoint[] steps = [.. web.Select((q, i) => (ScenePoint)(i < shown ? (q.X, q.Y) : (web[shown - 1].X, web[shown - 1].Y)))];
        return [Path(parabola), Path([(0, 0), (1, 1)], pale: true), Path([(0, 0), (1, 0)], pale: true), Path(steps, Ink.Blue),
            Mass(steps[^1], 0.015, Ink.Orange)];
    }, title: "cobweb", framesPerSecond: 12);
})
```

## Period doubling into chaos
One value, then two, four, eight, then a cloud with windows in it.
level: further
kinds: interactive plot
tags: bifurcation diagram, logistic map, chaos, period doubling
library: Dynamics.IteratedMap, Dynamics.BifurcationDiagram-1, Core.Expressions.Var
expect: panel "from rate, to rate"

```csharp
var low = Knob("from rate", 2.5, 3.8, 2.8, step: 0.05);
var high = Knob("to rate", 3.6, 4, 4, step: 0.05);
var x = Var.New();
var r = Var.New();
var logistic = new IteratedMap((x, r * x * (1 - x)));
// the rates where the period doubles, exact, for the rest point and for the 2-cycle
foreach (var period in new[] { 1, 2 })
    foreach (var found in logistic.PeriodDoublings(r, period).Proved)
    {
        var at = found.Value.Evaluate(8).ToDouble();
        if (at > 0) Console.WriteLine($"period {period} -> {2 * period} at rate {found.Value} = {at:0.######}");
    }
Live([low, high], v =>
{
    var from = v[low];
    var to = Math.Max(v[high], from + 0.05);
    var diagram = logistic.BifurcationDiagram<double>(r, from, to, 80, 200, 24, (x, 0.3));
    return ScatterPlot("long-run values over the rate", ("x", diagram.Points(x).Select(p => (p.Parameter, p.Value)).ToArray()));
})
```

## Two weather forecasts that part ways
The Lorenz system from two starts a hair apart: together for a while, then strangers.
level: further
kinds: interactive plot
tags: Lorenz, attractor, chaos, butterfly, three dimensions
library: Dynamics.DynamicalSystem, Dynamics.CompiledFlow-1, Dynamics.Trajectory-1, Core.Expressions.Var, Core.Expressions.Expression, Core.NumberSystems.Rational, Calculus.IntegrationOptions-1
expect: panel "heating, difference"

```csharp
var heat = Knob("heating", 10, 35, 28, step: 1);
var gap = Knob("difference", 0.001, 1, 0.001, log: true);
var x = Var.New();
var y = Var.New();
var z = Var.New();
var rho = Var.New();
var lorenz = new DynamicalSystem((x, 10 * (y - x)), (y, x * (rho - z) - y), (z, x * y - 8.Over(3) * z));
// one compiled flow per heating, kept for the next turn of a knob
CompiledFlow<double> Heated(double heating) => lorenz.Compile<double>((rho, heating)).With(new IntegrationOptions<double> { RelativeTolerance = 1e-4 });
var flows = new Dictionary<double, CompiledFlow<double>>();
Live([heat, gap], v =>
{
    var flow = flows.TryGetValue(v[heat], out var known) ? known : flows[v[heat]] = Heated(v[heat]);
    var one = flow.Trajectory(14, (x, 5), (y, 5), (z, 25));
    var two = flow.Trajectory(14, (x, 5 + v[gap]), (y, 5), (z, 25));
    var first = one.Phase(x, z, 561);
    var other = two.Phase(x, z, 561);
    var apart = first.Zip(other).Select((p, i) => (Time: i / 40.0, Far: Math.Abs(p.First.X - p.Second.X))).FirstOrDefault(p => p.Far > 5);
    Console.WriteLine(apart.Far > 5 ? $"5 apart in x after {apart.Time:0.0} time units" : "still together after 14 time units");
    // the last three time units of each path
    ScenePoint[] Tail(IReadOnlyList<(double X, double Y)> run, int i)
        => [.. Enumerable.Range(0, 61).Select(j => run[Math.Max(0, i - 120 + 2 * j)]).Select(p => (ScenePoint)(p.X, p.Y))];
    ScenePoint[] wings = [.. first.Where((_, i) => i % 4 == 0).Select(p => (ScenePoint)(p.X, p.Y))];
    return Animate(14, t =>
    {
        var i = Math.Min(560, (int)(40 * t));
        return [Path(wings, pale: true), Path(Tail(first, i), Ink.Blue), Path(Tail(other, i), Ink.Orange), Path([(-22, 0), (22, 0)], pale: true), Path([(0, 0), (0, 50)], pale: true),
            Mass((first[i].X, first[i].Y), 1, Ink.Blue), Mass((other[i].X, other[i].Y), 0.8, Ink.Orange),
            Curve("difference in x", first[i].X - other[i].X)];
    }, title: "seen along the y axis", framesPerSecond: 6);
})
```

## A tent that doubles cannot hold
A fraction run exactly stays in its cycle; in doubles the same start collapses to zero.
level: first
kinds: interactive plot
tags: tent map, exact arithmetic, rounding, chaos
library: Dynamics.IteratedMap, Core.Expressions.Var, Core.Expressions.Fn, Core.NumberSystems.Rational
expect: panel "denominator, steps"

```csharp
var bottom = Knob("denominator", 5, 25, 9, step: 2);
var count = Knob("steps", 20, 80, 70, step: 5);
var x = Var.New();
var tent = new IteratedMap((x, 1 - Fn.Abs(2 * x - 1)));
Live([bottom, count], v =>
{
    var n = v.Whole(count);
    var exact = tent.Orbit(n, (x, new Rational(1, v.Whole(bottom))))[x];
    Console.WriteLine("exact: " + string.Join(", ", exact.Take(6)) + ", ...");
    Console.WriteLine($"exact after {n} steps: {exact[^1]} = {exact[^1].ToDouble():0.######}");
    var rounded = 1.0 / v.Whole(bottom);
    var drift = new List<(double, double)>();
    for (var i = 0; i <= n; i++, rounded = 1 - Math.Abs(2 * rounded - 1)) drift.Add((i, rounded));
    Console.WriteLine($"doubles after {n} steps: {drift[^1].Item2:0.######}");
    return ScatterPlot("orbit over the step", ("exact", exact.Select((q, i) => ((double)i, q.ToDouble())).ToArray()), ("doubles", [.. drift]));
})
```

## Every cycle of the tent map
All orbits of a chosen period as exact fractions, each drawn as a closed cobweb.
level: further
kinds: interactive plot
tags: tent map, periodic orbits, cycles, exact fractions, chaos
library: Dynamics.IteratedMap, Dynamics.PeriodicOrbitSet, Dynamics.PeriodicOrbit, Core.Expressions.Var, Core.Expressions.Fn, Core.NumberSystems.Rational
expect: panel "height, period"

```csharp
var height = Knob("height", 5, 8, 8, unit: "quarters", step: 1);
var period = Knob("period", 1, 5, 3, step: 1);
var x = Var.New();

Live([height, period], v =>
{
    var h = new Rational(v.Whole(height), 4);
    var tent = new IteratedMap((x, h - h * Fn.Abs(x - 1)));
    var found = tent.PeriodicOrbits(v.Whole(period));
    Console.WriteLine($"{found.Orbits.Length} cycles of period {v.Whole(period)}");

    Ink[] inks = [Ink.Blue, Ink.Orange, Ink.Green, Ink.Violet, Ink.Amber, Ink.Teal];
    ScenePoint At(double a, double b) => (150 * a, 150 * b);
    var top = h.ToDouble();
    var shapes = new List<SceneShape>
    {
        Path([At(0, 0), At(2, 0)], pale: true), Path([At(0, 0), At(0, 2)], pale: true), Path([At(0, 0), At(2, 2)], pale: true),
        Path([At(0, 0), At(1, top), At(2, 0)]), Note(At(2, -0.12), "2"), Note(At(0, -0.12), "0"),
    };
    var number = 0;
    foreach (var orbit in found.Orbits)
    {
        var points = orbit.Points.Select(p => p.Values.Single()).ToArray();
        Console.WriteLine(string.Join(", ", points));
        var values = points.Select(p => p.EvaluateDouble()).ToArray();
        var ink = inks[number++ % inks.Length];
        var web = new List<ScenePoint>();
        for (var i = 0; i < values.Length; i++)
        {
            var (here, next) = (values[i], values[(i + 1) % values.Length]);
            web.Add(At(here, here));
            web.Add(At(here, next));
        }
        web.Add(web[0]);
        shapes.Add(Path(web, ink));
        shapes.AddRange(values.Select(q => Mass(At(q, q), 4, ink)));
    }
    return Scene([.. shapes], title: "cycles as cobwebs");
})
```
