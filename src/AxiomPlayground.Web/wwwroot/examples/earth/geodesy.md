# Ways and maps
Shortest ways on a sphere, courses that never turn and what a flat map does to sizes.

## The short way and the straight course
Two places on one parallel: the great circle bulges towards the pole, the constant heading is longer and looks straight on a Mercator map.
level: first
kinds: interactive plot
tags: great circle, rhumb line, navigation, map, sphere
library: Earth.Ellipsoid, Earth.GeodeticPoint, Earth.GreatCircle, Earth.RhumbPath, Earth.MercatorProjection, Core.NumberSystems.Rational
expect: panel "latitude, longitude apart"

```csharp
var latitude = Knob("latitude", 10, 75, 50, unit: "deg", step: 1);
var apart = Knob("longitude apart", 20, 160, 90, unit: "deg", step: 2);
var earth = Ellipsoid.Sphere(6371.Kilometers());
var map = new MercatorProjection(earth);

ScenePoint OnMap(GeodeticPoint place)
{
    var flat = map.Forward(place, 6);
    return (flat.X.Evaluate().ToDouble() / 1e6, flat.Y.Evaluate().ToDouble() / 1e6);
}

Live([latitude, apart], v =>
{
    var north = v.Whole(latitude).Degrees();
    var half = v.Whole(apart) / 2;
    GeodeticPoint from = new(north, (-half).Degrees()), to = new(north, half.Degrees());
    var shortest = earth.GreatCircle(from, to);
    var straight = earth.Rhumb(from, to, 6);
    double near = shortest.Distance.Evaluate().ToDouble() / 1000, far = straight.Distance.Evaluate().ToDouble() / 1000;
    // the points of the short way, each twenty-fourth of it; the route is solved once
    var way = Enumerable.Range(0, 25).Select(i => shortest.Waypoint(new Rational(i, 24), digits: 6)).ToArray();
    var top = way[12].Latitude.Evaluate().ToDouble() * 180 / Math.PI;
    Console.WriteLine($"great circle: {near:F0} km, up to {top:F1} degrees north");
    Console.WriteLine($"constant heading due east: {far:F0} km, {far - near:F0} km more");

    var arc = way.Select(OnMap).ToArray();
    var (start, end) = (arc[0], arc[^1]);
    var grid = Enumerable.Range(0, 5).Select(i => (ScenePoint)(0, OnMap(new(new Rational(20 * i, 1).Degrees(), 0.Degrees())).Y))
        .Select(line => Path([(-9, line.Y), (9, line.Y)], pale: true)).ToArray();
    ScenePoint Along(double share)
    {
        var step = Math.Min(share, 1) * (arc.Length - 1);
        var i = Math.Min((int)step, arc.Length - 2);
        return (arc[i].X + (step - i) * (arc[i + 1].X - arc[i].X), arc[i].Y + (step - i) * (arc[i + 1].Y - arc[i].Y));
    }
    // both travellers are equally fast, so the one on the great circle waits at the end
    return Animate(6, t =>
    {
        var km = far * t / 5;
        return [.. grid, Path(arc, Ink.Orange), Path([start, end], Ink.Blue), Mass(Along(km / near), 0.18, Ink.Orange),
            Mass((start.X + Math.Min(1, km / far) * (end.X - start.X), start.Y), 0.18, Ink.Blue), Curve("km travelled", Math.Min(km, far))];
    }, title: "orange: great circle, blue: due east");
})
```

## What a flat map does to circles
Circles of the same size on the ground, drawn by two projections: one keeps shapes, the other keeps areas.
level: further
kinds: interactive plot
tags: map projection, distortion, Mercator, equal area, circle
library: Earth.Ellipsoid, Earth.GeodeticPoint, Earth.MercatorProjection, Earth.SinusoidalProjection, Earth.MapProjection, Earth.MapDistortion, Core.NumberSystems.Rational
expect: panel "projection, latitude, longitude"

```csharp
var projection = Choice("projection", "Mercator", "equal area");
var latitude = Knob("latitude", 0, 75, 60, unit: "deg", step: 5);
var longitude = Knob("longitude", -150, 150, 90, unit: "deg", step: 10);
var earth = Ellipsoid.Sphere(6371.Kilometers());
MapProjection mercator = new MercatorProjection(earth), equalArea = new SinusoidalProjection(earth);

ScenePoint OnMap(MapProjection map, GeodeticPoint place)
{
    var flat = map.Forward(place, 6);
    return (flat.X.Evaluate().ToDouble() / 1e6, flat.Y.Evaluate().ToDouble() / 1e6);
}
SceneShape Disc(MapProjection map, GeodeticPoint centre, Ink ink)
    => Path([.. Enumerable.Range(0, 17).Select(i => OnMap(map, earth.Destination(centre, (22.5m * i).Degrees(), 1200.Kilometers(), 6).Point))], ink);

var backgrounds = new Dictionary<string, SceneShape[]>();
SceneShape[] Background(MapProjection map) =>
[
    .. new[] { -150, -75, 0, 75, 150 }
        .Select(meridian => Path([.. Enumerable.Range(0, 11).Select(i => OnMap(map, new((15 * i - 75).Degrees(), meridian.Degrees())))], pale: true)),
    .. new[] { -60, -30, 0, 30, 60 }
        .Select(north => Path([.. Enumerable.Range(0, 13).Select(i => OnMap(map, new(north.Degrees(), (30 * i - 180).Degrees())))], pale: true)),
    .. new[] { (0, 0), (30, 0), (60, 0), (0, -110) }
        .Select(at => Disc(map, new(at.Item1.Degrees(), at.Item2.Degrees()), Ink.Blue)),
];

Live([projection, latitude, longitude], v =>
{
    var map = v.Option(projection) == "Mercator" ? mercator : equalArea;
    var here = new GeodeticPoint(v.Whole(latitude).Degrees(), v.Whole(longitude).Degrees());
    var change = map.Distortion(here, 6);
    Console.WriteLine($"lengths along the parallel: times {change.ParallelScale.ToDouble():F3}");
    Console.WriteLine($"areas: times {change.ArealScale.ToDouble():F3}");
    Console.WriteLine($"largest and smallest scale: {change.MajorScale.ToDouble():F3} and {change.MinorScale.ToDouble():F3}");

    // the grid and the blue circles depend on the projection alone: draw them once for each
    var name = v.Option(projection);
    if (!backgrounds.TryGetValue(name, out var background))
        backgrounds[name] = background = Background(map);
    var shapes = new List<SceneShape>(background);
    shapes.Add(Disc(map, here, Ink.Orange));
    return Animate(1, _ => [.. shapes], title: "circles of 1200 km radius", framesPerSecond: 1);
})
```

## An aircraft sinks below the horizon
A station looks at an aircraft flying away at constant height: the elevation falls and turns negative although the aircraft never descends.
level: further
kinds: interactive plot
tags: azimuth, elevation, local frame, horizon, antenna
library: Earth.LocalFrame, Earth.GeographicSystem, Earth.GeographicPosition, Core.NumberSystems.Rational
expect: panel "flight height, direction"

```csharp
var height = Knob("flight height", 1, 12, 10, unit: "km", step: 1);
var direction = Choice("direction", "north", "east");
var station = new LocalFrame(GeographicSystem.Wgs84.At(48.Degrees(), 11.Degrees(), 500.Meters()));

Live([height, direction], v =>
{
    var metres = v.Whole(height) * 1000;
    var northwards = v.Option(direction) == "north";
    var looks = Enumerable.Range(1, 24).Select(i =>
    {
        var step = new Rational(i, 5);                       // degrees away from the station
        var aircraft = GeographicSystem.Wgs84.At((48 + (northwards ? step : 0)).Degrees(), (11 + (northwards ? 0 : step)).Degrees(), metres.Meters());
        var look = station.LookAt(aircraft, 3);
        return (Km: look.Range.Value.EvaluateDouble() / 1000, Elevation: look.Elevation.Value.EvaluateDouble() * 180 / Math.PI,
            Azimuth: look.Azimuth.Value.EvaluateDouble() * 180 / Math.PI);
    }).ToArray();
    var last = looks.Last(l => l.Elevation > 0);
    Console.WriteLine($"last seen above the horizon at {last.Km:F0} km, towards {last.Azimuth:F1} degrees");
    Console.WriteLine($"at {looks[^1].Km:F0} km the elevation is {looks[^1].Elevation:F1} degrees");
    return ScatterPlot("elevation in degrees over the distance in km", ("aircraft", looks.Select(l => (l.Km, l.Elevation)).ToArray()),
        ("horizon", looks.Select(l => (l.Km, 0.0)).ToArray()));
})
```
