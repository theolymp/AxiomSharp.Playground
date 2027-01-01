# Earthquakes
Waves through layers of rock, and the way back from their arrival times to the place where they started.

## Which wave arrives first
Near the source the direct wave wins; far away the wave that runs along the faster rock below overtakes it.
level: further
kinds: interactive plot
tags: seismology, travel time, head wave, crossover distance, refraction
library: Earth.LayeredEarth, Earth.SeismicLayer, Earth.SeismicArrival, Earth.SeismicCrossover, Core.Expressions.Var, Units.Quantities.Si-1, Units.Quantities.Length, Units.Quantities.Speed
expect: panel "layer depth, upper speed, lower speed"

```csharp
var depth = Knob("layer depth", 10, 45, 30, unit: "km", step: 5);
var upper = Knob("upper speed", 3, 5.5, 4, unit: "km/s", step: 0.5);
var lower = Knob("lower speed", 6, 9, 8, unit: "km/s", step: 0.5);
var x = Var.New();

Live([depth, upper, lower], v =>
{
    Si<Speed> fast = v.Exact(lower).MetersPerSecond(), slow = v.Exact(upper).MetersPerSecond();
    var earth = LayeredEarth.Of(SeismicLayer.Of(v.Quantity(depth), slow, 1800), SeismicLayer.HalfSpace(fast, 2900));
    var crossover = earth.CrossoverDistance().Distance!.Value.Evaluate().ToDouble() / 1000;
    var critical = 2 * v[depth] * v[upper] / Math.Sqrt(v[lower] * v[lower] - v[upper] * v[upper]) / 1000;    // km
    var span = 50 * Math.Ceiling(Math.Max(250, 1.3 * crossover) / 50);
    Console.WriteLine($"the wave along the lower rock is first beyond {crossover:F1} km");
    Console.WriteLine($"at 200 km: {earth.FirstArrival(200.Kilometers())}");

    var direct = Numeric(earth.Direct((Si<Length>)x).Time!.Value, x);
    var reflected = Numeric(earth.Reflected((Si<Length>)x).Time!.Value, x);
    var head = earth.HeadWave(((int)span).Kilometers()).Time!.Value.Evaluate().ToDouble();
    double Head(double km) => head - 1000 * (span - km) / v[lower];
    double top = direct(1000 * span);
    ScenePoint At(double km, double seconds) => (300 * km / span, 200 * seconds / top);
    SceneShape Line(double start, Func<double, double> time, Ink ink, bool pale = false)
        => Path([.. Enumerable.Range(0, 61).Select(i => start + (span - start) * i / 60).Select(km => At(km, time(km)))], ink, pale);
    SceneShape[] shapes =
    [
        Path([At(0, top), At(0, 0), At(span, 0)], pale: true), Note(At(0.96 * span, -0.07 * top), $"{span:F0} km"), Note(At(0.07 * span, top), $"{top:F0} s"),
        Line(0, km => direct(1000 * km), Ink.Blue), Line(0, km => reflected(1000 * km), Ink.Plain, true), Line(critical, Head, Ink.Orange),
        Path([At(crossover, 0), At(crossover, Head(crossover))], pale: true), Mass(At(crossover, Head(crossover)), 3.5, Ink.Orange),
        Note(At(crossover, -0.07 * top), $"{crossover:F0} km"), Note(At(0.62 * span, direct(620 * span) + 0.16 * top), "direct", Ink.Blue),
        Note(At(0.75 * span, Head(0.75 * span) - 0.24 * top), "along the lower rock", Ink.Orange),
    ];
    return Animate(1, _ => shapes, title: "travel time over distance", framesPerSecond: 1);
})
```

## Where did the earthquake start
Four stations time the same wave. Move one of them and let another one be late: the place found moves, more or less.
level: further
kinds: interactive plot
tags: seismology, epicentre, location, least squares, arrival times
library: Earth.Epicentre, Earth.EpicentreResult, Earth.EpicentreSolution, Earth.SeismicStation, Earth.EpicentreStatus, Core.NumberSystems.Rational, Units.Quantities.Si-1, Units.Quantities.Duration
expect: panel "station D east, station D north, A is late"

```csharp
var east = Knob("station D east", 0, 100, 90, unit: "km", step: 5);
var north = Knob("station D north", 0, 90, 70, unit: "km", step: 5);
var late = Knob("A is late", 0, 2, 0.5, unit: "s", step: 0.1);

Live([east, north, late], v =>
{
    const int speed = 6000;                                    // m/s
    (int X, int Y) quake = (20, 30);                           // km
    (int X, int Y)[] at = [(0, 0), (60, 0), (0, 80), (v.Whole(east), v.Whole(north))];
    var picks = at.Select((s, i) =>
    {
        var travel = 1000 * Math.Sqrt(Math.Pow(s.X - quake.X, 2) + Math.Pow(s.Y - quake.Y, 2)) / speed;
        Si<Duration> arrival = (new Rational((int)Math.Round(1000 * travel), 1000) + (i == 0 ? v.Exact(late) : 0)).Seconds();
        return (SeismicStation.At(s.X.Kilometers(), s.Y.Kilometers()), arrival);
    }).ToArray();
    var found = Epicentre.FromArrivals(speed.MetersPerSecond(), picks);
    var best = found.Solutions[0];
    double x = best.X.Value.Evaluate().ToDouble() / 1000, y = best.Y.Value.Evaluate().ToDouble() / 1000;
    var origin = best.OriginTime!.Value.Evaluate().ToDouble();
    Console.WriteLine($"found at {x:F1} km east, {y:F1} km north, started at {origin:F2} s");
    Console.WriteLine($"off by {Math.Sqrt(Math.Pow(x - quake.X, 2) + Math.Pow(y - quake.Y, 2)):F1} km");

    // each station draws the circle on which its arrival time puts the source
    SceneShape RangeOf((int X, int Y) centre, double radius)
        => Path([.. Enumerable.Range(0, 49).Select(i => (ScenePoint)(centre.X + radius * Math.Cos(i * Math.PI / 24), centre.Y + radius * Math.Sin(i * Math.PI / 24)))], pale: true);
    SceneShape[] shapes =
    [
        .. at.Select((s, i) => RangeOf(s, speed * (picks[i].arrival.Value.Evaluate().ToDouble() - origin) / 1000)),
        .. at.Select((s, i) => Mass((s.X, s.Y), 1.8, i == 0 ? Ink.Orange : Ink.Blue)),
        .. at.Select((s, i) => Note((s.X, s.Y + 4), "ABCD"[i].ToString())),
        Mass((quake.X, quake.Y), 2.4), Note((quake.X, quake.Y - 11), "true place"),
        Mass((x, y), 1.4, Ink.Orange), Note((x, y + 7), "found", Ink.Orange),
    ];
    return Animate(1, _ => shapes, title: "stations, circles and the source", framesPerSecond: 1);
})
```
