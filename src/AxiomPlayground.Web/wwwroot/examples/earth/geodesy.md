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

## One place, several coordinates
Move a point over Germany: latitude and longitude, metres in the UTM grid, the military grid square and a short text all name it.
level: first
kinds: interactive plot
tags: UTM, MGRS, geohash, coordinates, map
library: Earth.GeographicSystem, Earth.ProjectedSystem, Earth.ProjectedPosition, Earth.GeographicPosition, Earth.Datum, Earth.UtmZone, Earth.MgrsSquare, Earth.GeohashCell, Core.NumberSystems.Rational, Earth.GeodeticPoint, Earth.MgrsPrecision
expect: panel "latitude, longitude"

```csharp
var latitude = Knob("latitude", 47.5, 54.5, 48.1, unit: "deg", step: 0.1);
var longitude = Knob("longitude", 6.5, 14.5, 11.6, unit: "deg", step: 0.1);

// a flat sketch in hundreds of kilometres, true to scale near 51 degrees north
ScenePoint OnMap(double north, double east) => (0.7 * east, 1.11 * north);
SceneShape Meridian(int east, Ink ink, bool pale = false) => Path([OnMap(47, east), OnMap(55, east)], ink, pale);
SceneShape[] grid = [.. new[] { 47, 49, 51, 53, 55 }.Select(n => Path([OnMap(n, 6), OnMap(n, 15)], pale: true)),
    Meridian(6, Ink.Plain, true), Meridian(9, Ink.Plain, true), Meridian(15, Ink.Plain, true), Meridian(12, Ink.Blue),
    Note(OnMap(55.4, 9), "UTM 32", Ink.Blue), Note(OnMap(55.4, 13.5), "UTM 33", Ink.Blue)];

Live([latitude, longitude], v =>
{
    var north = new Rational((int)Math.Round(10 * v.Shown(latitude)), 10);
    var east = new Rational((int)Math.Round(10 * v.Shown(longitude)), 10);
    var place = GeographicSystem.Etrs89.At(north.Degrees(), east.Degrees());
    var zone = UtmZone.Containing(place.Point);
    // twelve digits, as the grid square uses: the series is then built only once
    var utm = place.To(ProjectedSystem.Utm(Datum.Etrs89, zone), 12).Position;
    var square = MgrsSquare.At(place, MgrsPrecision.HundredMetres);
    var short8 = GeohashCell.At(place.Point, 8);
    Console.WriteLine($"ETRS89: {north.ToDouble()} N, {east.ToDouble()} E");
    Console.WriteLine($"UTM zone {zone.Number}: {utm.Easting.Value.EvaluateDouble():F2} m east, {utm.Northing.Value.EvaluateDouble():F2} m north");
    Console.WriteLine($"MGRS: {square.Text}");
    Console.WriteLine($"geohash: {short8.Text}");
    var here = OnMap(north.ToDouble(), east.ToDouble());
    return Animate(1, _ => [.. grid, Mass(here, 0.35, Ink.Orange)], title: "the zone border at 12 degrees east", framesPerSecond: 1);
})
```


<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 640 440" class="plot-svg" role="img" aria-label="the zone border at 12 degrees east"><style>:root{--f:#ffffff;--g:#dde8e5;--a:#5b7478;--i:#10292e;--c:#0e3b43}svg{color:var(--i)}@media(prefers-color-scheme:dark){:root{--f:#0e333b;--g:#1c454e;--a:#9dbbbb;--i:#e9f1ef;--c:#f0a202;--s0:#6cb4f0;--s1:#fb923c;--s2:#4ade80;--s3:#c99bff;--s4:#fbbf24;--s5:#2dd4bf}[stroke='#0072B2']{stroke:#56b4e9}[stroke='#D55E00']{stroke:#ff8a3d}[stroke='#009E73']{stroke:#2fd3a5}}.plot-frame{fill:var(--f);stroke:var(--a)}.plot-grid{stroke:var(--g)}.plot-axis{stroke:var(--a);stroke-width:2}.plot-tick,.plot-legend,.plot-title{display:none}.field-mark{stroke:var(--a);stroke-width:2;fill:none}.graph-edge{stroke:var(--a);stroke-width:2;fill:none}.graph-head{fill:var(--a)}.graph-edge.hi{stroke:var(--c);stroke-width:5}.graph-head.hi{fill:var(--c)}.graph-node{fill:var(--f);stroke:var(--c);stroke-width:2}.spectro-dark{display:none}@media(prefers-color-scheme:dark){.spectro-light{display:none}.spectro-dark{display:inline}}.face{stroke:var(--f);stroke-width:.5}.graph-label{fill:var(--i);font:600 18px system-ui}.graph-weight{fill:var(--i);font:16px system-ui}svg[preserveAspectRatio=none] :is(path,line){vector-effect:non-scaling-stroke}svg[preserveAspectRatio=none] path[stroke-width='2']{stroke-width:2.6px}</style><path d="M 187.28 416.43 L 452.72 416.43" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" opacity="0.35"/><path d="M 187.28 322.89 L 452.72 322.89" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" opacity="0.35"/><path d="M 187.28 229.35 L 452.72 229.35" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" opacity="0.35"/><path d="M 187.28 135.82 L 452.72 135.82" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" opacity="0.35"/><path d="M 187.28 42.28 L 452.72 42.28" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" opacity="0.35"/><path d="M 187.28 416.43 L 187.28 42.28" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" opacity="0.35"/><path d="M 275.76 416.43 L 275.76 42.28" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" opacity="0.35"/><path d="M 452.72 416.43 L 452.72 42.28" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" opacity="0.35"/><path d="M 364.24 416.43 L 364.24 42.28" fill="none" stroke="var(--s0,#1f6fb2)" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"/><text x="275.76" y="23.57" class="scene-note" fill="var(--s0,#1f6fb2)" text-anchor="middle" font-size="16">UTM 32</text><text x="408.48" y="23.57" class="scene-note" fill="var(--s0,#1f6fb2)" text-anchor="middle" font-size="16">UTM 33</text><circle cx="352.44" cy="364.98" r="14.75" fill="var(--s1,#c2410c)"/></svg>

## The old German grid
Gauss-Krueger numbers rest on an older model of the Earth: the same latitude and longitude read in it name a spot more than a hundred metres away.
level: further
kinds: interactive plot
tags: Gauss-Krueger, DHDN, datum shift, Helmert
library: Earth.GeographicSystem, Earth.ProjectedSystem, Earth.ProjectedPosition, Earth.GeographicPosition, Earth.Datum, Earth.HelmertShift, Core.NumberSystems.Rational
expect: panel "latitude, longitude"

```csharp
var latitude = Knob("latitude", 47.5, 54.5, 48.1, unit: "deg", step: 0.1);
var longitude = Knob("longitude", 6.5, 14.5, 11.6, unit: "deg", step: 0.1);

Live([latitude, longitude], v =>
{
    var north = new Rational((int)Math.Round(10 * v.Shown(latitude)), 10);
    var east = new Rational((int)Math.Round(10 * v.Shown(longitude)), 10);
    var place = GeographicSystem.Etrs89.At(north.Degrees(), east.Degrees());
    var strip = (int)Math.Round(east.ToDouble() / 3);     // the strips are 3 degrees wide
    var old = place.To(ProjectedSystem.GaussKrueger(strip), 2, HelmertShift.DhdnToEtrs89).Position;
    var other = new GeographicSystem(Datum.Dhdn).At(place.Point).To(GeographicSystem.Etrs89, 9, HelmertShift.DhdnToEtrs89).Position;
    // the same numbers read on the old datum, on the same grid: the difference is a straight line on the map
    var same = new GeographicSystem(Datum.Dhdn).At(place.Point).To(ProjectedSystem.GaussKrueger(strip), 2).Position;
    var apart = old.GridDistanceTo(same).Value.EvaluateDouble();
    Console.WriteLine($"Gauss-Krueger {strip}: {old.Easting.Value.EvaluateDouble():F2} m east, {old.Northing.Value.EvaluateDouble():F2} m north");
    Console.WriteLine($"old datum, same numbers: {apart:F0} m away");

    // the step between the two spots, in metres
    var up = 111200 * (other.Point.Latitude.Evaluate().ToDouble() * 180 / Math.PI - north.ToDouble());
    var right = 111200 * Math.Cos(north.ToDouble() * Math.PI / 180) * (other.Point.Longitude.Evaluate().ToDouble() * 180 / Math.PI - east.ToDouble());
    SceneShape[] shapes =
    [
        Path([(-160, 0), (160, 0)], pale: true), Path([(0, -160), (0, 160)], pale: true), Note((0, 170), "north, metres"),
        Arrow((0, 0), (right, up), Ink.Orange), Note((0, 20), "ETRS89"), Note((right, up - 20), "DHDN", Ink.Orange),
    ];
    return Animate(1, _ => shapes, title: "where the old datum puts the same numbers", framesPerSecond: 1);
})
```


<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 640 440" class="plot-svg" role="img" aria-label="where the old datum puts the same numbers"><style>:root{--f:#ffffff;--g:#dde8e5;--a:#5b7478;--i:#10292e;--c:#0e3b43}svg{color:var(--i)}@media(prefers-color-scheme:dark){:root{--f:#0e333b;--g:#1c454e;--a:#9dbbbb;--i:#e9f1ef;--c:#f0a202;--s0:#6cb4f0;--s1:#fb923c;--s2:#4ade80;--s3:#c99bff;--s4:#fbbf24;--s5:#2dd4bf}[stroke='#0072B2']{stroke:#56b4e9}[stroke='#D55E00']{stroke:#ff8a3d}[stroke='#009E73']{stroke:#2fd3a5}}.plot-frame{fill:var(--f);stroke:var(--a)}.plot-grid{stroke:var(--g)}.plot-axis{stroke:var(--a);stroke-width:2}.plot-tick,.plot-legend,.plot-title{display:none}.field-mark{stroke:var(--a);stroke-width:2;fill:none}.graph-edge{stroke:var(--a);stroke-width:2;fill:none}.graph-head{fill:var(--a)}.graph-edge.hi{stroke:var(--c);stroke-width:5}.graph-head.hi{fill:var(--c)}.graph-node{fill:var(--f);stroke:var(--c);stroke-width:2}.spectro-dark{display:none}@media(prefers-color-scheme:dark){.spectro-light{display:none}.spectro-dark{display:inline}}.face{stroke:var(--f);stroke-width:.5}.graph-label{fill:var(--i);font:600 18px system-ui}.graph-weight{fill:var(--i);font:16px system-ui}svg[preserveAspectRatio=none] :is(path,line){vector-effect:non-scaling-stroke}svg[preserveAspectRatio=none] path[stroke-width='2']{stroke-width:2.6px}</style><path d="M 129.52 225.95 L 510.48 225.95" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" opacity="0.35"/><path d="M 320 416.43 L 320 35.48" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" opacity="0.35"/><text x="320" y="23.57" class="scene-note" fill="currentColor" text-anchor="middle" font-size="16">north, metres</text><path d="M 320 225.95 L 196.94 347.08 M 200.31 337.67 L 196.94 347.08 L 206.41 343.87" fill="none" stroke="var(--s1,#c2410c)" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"/><text x="320" y="202.14" class="scene-note" fill="currentColor" text-anchor="middle" font-size="16">ETRS89</text><text x="196.94" y="370.89" class="scene-note" fill="var(--s1,#c2410c)" text-anchor="middle" font-size="16">DHDN</text></svg>
