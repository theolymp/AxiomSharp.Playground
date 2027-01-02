# Optics
Lenses, thin films, polarisation and diffraction, computed with the optics package.

## Colours of a soap film
Turn the thickness of a water film and watch which colours it throws back.
level: first
kinds: interactive plot
tags: interference, soap bubble, colour, thin film
library: Optics.ThinFilm, Optics.FilmLayer, Colors.LinearRgb-1, Core.NumberSystems.Rational
expect: panel "thickness"

```csharp
var thickness = Knob("thickness", 100, 800, 300, unit: "nm", step: 10);
Live(thickness, v =>
{
    var film = new ThinFilm(1, [FilmLayer.OfThickness(4.Over(3), v.Quantity(thickness))], 1);
    double Reflected(int nm) => film.AtWavelength(nm.Nanometers()).Reflectance(6).ToDouble();
    // one wavelength each stands for red, green and blue: an approximation of what the eye sees
    var (r, g, b) = (Reflected(610), Reflected(550), Reflected(465));
    var top = Math.Max(r, Math.Max(g, b));
    var colour = new LinearRgb<double>(r / top, g / top, b / top).ToSrgb();
    Console.WriteLine($"reflected: red {r:P1}, green {g:P1}, blue {b:P1}");
    var bars = Enumerable.Range(0, 31).Select(i => 400 + 10 * i).Select(nm => ((double)nm, 100 * Reflected(nm))).ToArray();
    return Stack(Swatches(("the film, brightened", colour)), StemPlot("reflected light (%) over wavelength (nm)", ("film", bars)));
})
```

## A third polariser lets light through
Crossed polarisers are dark until one more is slipped between them.
level: first
kinds: interactive plot
tags: polarisation, polariser, Mueller matrix, Malus
library: Optics.MuellerMatrix, Optics.StokesVector, Core.Expressions.Expression
expect: console "1/8"

```csharp
// a Mueller matrix says what an optical part does to the Stokes vector, which describes the light
Expression Behind(Expression angle) => StokesVector.Unpolarised(1)
    .Through(MuellerMatrix.Polariser(0).Then(MuellerMatrix.Polariser(angle)).Then(MuellerMatrix.Polariser(Pi / 2)))
    .S0;
Console.WriteLine($"at 45 degrees {Behind(Pi / 4)} of the light comes out");
var curve = Numeric(Behind(x), x);
var middle = Knob("middle polariser", 0, 90, 45, unit: "deg", step: 15);
Live(middle, v =>
{
    var degrees = v.Whole(middle);
    Console.WriteLine($"share of the light that comes out: {Behind(degrees * Pi / 180)}");
    return LinePlot("light behind three polarisers over the middle angle (degrees)", 0, 90,
        ("transmitted", d => curve(d * Math.PI / 180)),
        ("chosen", _ => curve(v.Shown(middle) * Math.PI / 180)));
})
```

## The angle without reflection
At Brewster's angle one polarisation passes into glass without any reflection.
level: further
kinds: interactive plot
tags: Fresnel, Brewster, glass, reflection, polarisation
library: Optics.FresnelCoefficients, Optics.Refraction, Optics.Polarisation
expect: panel "index of the glass"

```csharp
var index = Knob("index of the glass", 1.2, 2.4, 1.5, step: 0.1);
Live(index, v =>
{
    var glass = v.Exact(index);
    var face = FresnelCoefficients.At(1, glass, x);
    var s = Numeric(face.Reflectance(Polarisation.S), x);
    var p = Numeric(face.Reflectance(Polarisation.P), x);
    Console.WriteLine($"straight on, one face reflects {FresnelCoefficients.At(1, glass).Reflectance(Polarisation.S)}");
    Console.WriteLine($"Brewster angle: {Refraction.BrewsterAngle(1, glass)}");
    double Percent(Func<double, double> f, double degrees) => 100 * f(degrees * Math.PI / 180);
    return LinePlot("reflected light (%) over the angle of incidence (degrees)", 0, 89,
        ("s: field across the plane", d => Percent(s, d)),
        ("p: field in the plane", d => Percent(p, d)));
})
```

## A mirror made of glass
Pairs of quarter-wave layers reflect better than a metal, and the result is still a fraction.
level: further
kinds: interactive plot
tags: thin film, dielectric mirror, coating, exact
library: Optics.ThinFilm, Optics.FilmLayer, Core.NumberSystems.Rational
expect: panel "pairs"

```csharp
var pairs = Number("pairs", 1, 6, 4, step: 1);
var spectra = new Dictionary<int, (double, double)[]>();      // each mirror is worked out once
Live(pairs, v =>
{
    var layers = Enumerable.Range(0, 2 * (int)v[pairs])
        .Select(i => FilmLayer.QuarterWave(i % 2 == 0 ? (Rational)23 / 10 : (Rational)7 / 5));
    var mirror = new ThinFilm(1, layers, (Rational)3 / 2);
    var exact = mirror.Reflectance();
    Console.WriteLine($"at the design wavelength: {exact}");
    // Detuned(r) multiplies every phase by r = design wavelength / wavelength
    if (!spectra.TryGetValue((int)v[pairs], out var bars))
        spectra[(int)v[pairs]] = bars = [.. Enumerable.Range(0, 41).Select(i => 400 + 10 * i)
            .Select(nm => ((double)nm, 100 * mirror.Detuned((Rational)550 / nm).Reflectance(6).ToDouble()))];
    return StemPlot("reflected light (%) over wavelength (nm), designed for 550 nm", ("mirror", bars));
})
```

## From two slits to a grating
More slits keep the bright lines in place and make them sharper.
level: further
kinds: interactive plot
tags: diffraction, interference, double slit, grating
library: Optics.Diffraction, Core.NumberSystems.Rational
expect: panel "slits"

```csharp
var slits = Knob("slits", 1, 8, 2, step: 1);
Live(slits, v =>
{
    // lengths in micrometres: slit width 2, slit distance 10, wavelength 0.55
    var pattern = Numeric(Diffraction.Slits((int)v[slits], 2.Micrometers(), 10.Micrometers(), 550.Nanometers(), x), x);
    return LinePlot("intensity over the angle (degrees)", -12, 12,
        ("intensity", d => pattern(d == 0 ? 1e-9 : d * Math.PI / 180)));
})
```

## Where a grating sends the colours
Each colour leaves a grating at its own angles, red furthest out.
level: further
kinds: interactive plot
tags: grating, spectrum, diffraction orders
library: Optics.Grating, Core.NumberSystems.Rational
expect: panel "lines per mm"

```csharp
var lines = Knob("lines per mm", 100, 1500, 600, step: 100);
Live(lines, v =>
{
    var grating = Grating.FromLinesPerMillimetre(v.Exact(lines));
    (string Name, (double X, double Y)[] Points) Colour(string name, int nm, double height)
    {
        var wavelength = nm.Nanometers();
        var points = grating.Orders(wavelength)
            .Select(m => (Math.Asin(grating.Sine(m, wavelength).Evaluate().ToDouble()) * 180 / Math.PI, height)).ToArray();
        Console.WriteLine($"{name}: {points.Length} orders");
        return (name, points);
    }
    return StemPlot("diffraction orders over the angle (degrees)",
        Colour("blue", 450, 0.8), Colour("green", 500, 0.9), Colour("red", 650, 1));
})
```

## Light in the shadow of a razor blade
The edge of a shadow is not a step: there are fringes outside and a soft glow inside.
level: advanced
kinds: plot
tags: diffraction, edge, Fresnel integrals, shadow
library: Optics.Diffraction, Core.NumberSystems.Rational
expect: console "at the edge of the shadow: 1/4"

```csharp
Console.WriteLine($"at the edge of the shadow: {Diffraction.Edge(0)} of the undisturbed light");
// v measures the distance from the geometric edge; negative values lie in the shadow
var points = Enumerable.Range(0, 81).Select(i => (Rational)(i - 30) / 10)
    .Select(v => (v.ToDouble(), Diffraction.Edge(v, 6).ToDouble())).ToArray();
var top = points.MaxBy(p => p.Item2);
Console.WriteLine($"brightest fringe: {top.Item2:F2} at v = {top.Item1}");
StemPlot("intensity over the distance from the edge (v)", ("razor blade", points))
```

## Can the telescope split two stars
Each star is a small disc with rings; too close, and the two discs melt into one.
level: advanced
kinds: interactive plot
tags: resolution, Airy disc, Rayleigh criterion, telescope, Bessel
library: Optics.Diffraction, Core.NumberSystems.Rational
expect: console "1.38 arc seconds"

```csharp
var aperture = 10.Centimeters();   // the lens
var green = 550.Nanometers();
var limit = Diffraction.FirstDarkRingSine(aperture, green, 12).ToDouble() * 180 / Math.PI * 3600;
Console.WriteLine($"smallest separation that can be told apart: {limit:F2} arc seconds");
var airy = Numeric(Diffraction.CircularAperture(aperture, green, x), x);
// one star, tabulated once every 0.05 arc seconds; the pattern is the same on both sides
var table = Enumerable.Range(0, 141).Select(i => airy(Math.Max(i / 20.0, 1e-3) * Math.PI / 180 / 3600)).ToArray();
double Star(double arcSeconds) => table[Math.Min((int)Math.Round(Math.Abs(arcSeconds) * 20), 140)];
var apart = Knob("separation", 0.5, 4, 1.4, unit: "arcsec", step: 0.1);
Live(apart, v => LinePlot("brightness over the angle (arc seconds)", -5, 5,
    ("both stars", a => Star(a - v.Shown(apart) / 2) + Star(a + v.Shown(apart) / 2)),
    ("one star", a => Star(a - v.Shown(apart) / 2))))
```

## A telescope from two lenses
At the sum of their focal lengths two lenses turn parallel rays into parallel rays again.
level: further
kinds: interactive plot
tags: ray matrix, telescope, magnification, lens
library: Optics.RayMatrix, Optics.ImageResult
expect: panel "first lens, eyepiece"

```csharp
var first = Knob("first lens", 200, 1000, 600, unit: "mm", step: 100);
var second = Knob("eyepiece", 50, 200, 150, unit: "mm", step: 50);
Live([first, second], v =>
{
    var (f1, f2) = (v.Whole(first), v.Whole(second));
    var telescope = RayMatrix.ThinLens(f1.Millimeters()).Then(RayMatrix.Free((f1 + f2).Millimeters())).Then(RayMatrix.ThinLens(f2.Millimeters()));
    // C is the lens power of the whole system: zero means no focal length
    Console.WriteLine($"C = {telescope.C}, angles grow by {telescope.D}");
    var (a, b) = (v.Shown(first), v.Shown(second));
    Func<double, double> Ray(double height) => z => z <= a + b ? height * (1 - z / a) : -height * b / a;
    return LinePlot("height of three parallel rays (mm) along the tube (mm)", 0, a + b + 200,
        ("upper", Ray(30)), ("middle", Ray(15)), ("lower", Ray(-30)));
})
```

## Will the laser cavity work
Two curved mirrors keep a beam only for some distances; the beam shape follows from them.
level: advanced
kinds: interactive plot
tags: laser, resonator, Gaussian beam, stability
library: Optics.Resonator, Optics.GaussianBeam, Optics.ResonatorStability
expect: panel "mirror distance, mirror radius"

```csharp
var length = Knob("mirror distance", 0.2, 5, 1, unit: "m", step: 0.2);
var radius = Knob("mirror radius", 1, 3, 2, unit: "m", step: 0.5);
Live([length, radius], v =>
{
    var cavity = new Resonator(v.Quantity(length), v.Quantity(radius), v.Quantity(radius));
    var stability = cavity.Stability();
    Console.WriteLine($"{stability}, g1 g2 = {(cavity.G1 * cavity.G2).Simplify()}");
    if (stability != ResonatorStability.Stable)
        return "no beam stays between these mirrors";
    var mode = cavity.Mode();
    var z0 = -mode.Position.Evaluate().ToDouble();
    var zr = mode.RayleighRange.Evaluate().ToDouble();
    var w0 = Math.Sqrt(633e-9 * zr / Math.PI) * 1000;
    Console.WriteLine($"thinnest radius {w0:F3} mm at {z0:F2} m (red laser light, 633 nm)");
    return LinePlot("beam radius (mm) between the mirrors (m)", 0, v[length],
        ("radius", z => w0 * Math.Sqrt(1 + Math.Pow((z - z0) / zr, 2))),
        ("mirrored", z => -w0 * Math.Sqrt(1 + Math.Pow((z - z0) / zr, 2))));
})
```

## Why a prism spreads colours
Glass bends blue light more than red; the smallest deflection is exact in the index.
level: further
kinds: plot
tags: prism, dispersion, rainbow, refraction
library: Optics.Prism, Optics.Dispersion, Core.NumberSystems.Rational
expect: console "asin"

```csharp
Console.WriteLine($"deflection for index n: {Prism.MinimumDeviation(n, Pi / 3).Simplify()}");
// Cauchy's formula n = A + B / wavelength^2 with values close to a common crown glass, wavelength in nm
var glass = Dispersion.Cauchy((Rational)15046 / 10000, 4200);
var deflection = Numeric(Prism.MinimumDeviation(glass.Index(x), Pi / 3), x);
LinePlot("smallest deflection (degrees) over wavelength (nm), prism of 60 degrees", 400, 700,
    ("crown glass", nm => deflection(nm) * 180 / Math.PI))
```

## A grating in nanometres
A line spacing in micrometres and a wavelength in nanometres give an exact sine and an exact angle.
level: first
kinds: interactive plot
tags: grating, diffraction, units, exact
library: Optics.Grating
expect: panel "line spacing, wavelength"

```csharp
var spacing = Knob("line spacing", 1, 10, 2, unit: "um", step: 1);
var wavelength = Knob("wavelength", 400, 700, 500, unit: "nm", step: 50);
Live([spacing, wavelength], v =>
{
    var grating = new Grating(v.Quantity(spacing));
    Console.WriteLine($"sine {grating.Sine(1, v.Quantity(wavelength))}, angle {grating.Angle(1, v.Quantity(wavelength))}");
    Console.WriteLine($"{grating.Orders(v.Quantity(wavelength)).Count} bright lines");
    double d = v[spacing];
    return LinePlot("angle of the first line (degrees) over wavelength (nm)", 400, 700,
        ("first order", nm => Math.Asin(nm * 1e-9 / d) * 180 / Math.PI));
})
```

## Two lenses in a row
The image of the first lens is the object of the second, and every distance keeps its unit.
level: first
kinds: interactive plot
tags: lens, imaging, units, chain
library: Optics.Lens
expect: panel "object, second focal length"

```csharp
var distance = Knob("object", 150, 600, 300, unit: "mm", step: 50);
var focal = Knob("second focal length", 20, 100, 100, unit: "mm", step: 10);
Live([distance, focal], v =>
{
    var first = Lens.Image(100.Millimeters(), v.Quantity(distance));
    Console.WriteLine($"first image at {first.Distance}, magnification {first.Magnification}");
    // the second lens stands where its object distance equals the first image distance
    Console.WriteLine($"second image at {Lens.Image(v.Quantity(focal), first.Distance).Distance}");
    double f = v.Shown(focal);
    double Second(double o) => 1 / (1 / f - (1.0 / 100 - 1 / o));
    return LinePlot("distance of the second image (mm) over object distance (mm)", 150, 600,
        ("second image", Second), ("chosen", _ => Second(v.Shown(distance))));
})
```

## Focusing a laser beam
A laser beam cannot meet in a point: the lens makes a new waist whose size shrinks with a wider beam, a shorter focal length and shorter waves.
level: further
kinds: interactive plot
tags: laser, gaussian beam, lens, focus, waist
library: Optics.GaussianBeam, Optics.RayMatrix
expect: panel "wavelength, waist radius, focal length"

```csharp
var wavelength = Knob("wavelength", 400, 1100, 633, unit: "nm", step: 1);
var waist = Knob("waist radius", 0.1, 2, 0.5, unit: "mm", step: 0.1);
var focal = Knob("focal length", 50, 500, 200, unit: "mm", step: 10);
Live([wavelength, waist, focal], v =>
{
    // the lens stands at the waist of the incoming beam
    var beam = GaussianBeam.FromWaist(v.Quantity(waist), v.Quantity(wavelength));
    var focused = beam.Through(RayMatrix.ThinLens(v.Quantity(focal)));
    double behind = -focused.Position.Value.EvaluateDouble() * 1000, range = focused.RayleighRange.Value.EvaluateDouble() * 1000;
    double narrow = focused.WaistRadius(v.Quantity(wavelength)).Value.EvaluateDouble() * 1000;
    Console.WriteLine($"new waist {narrow * 1000:F1} um, {behind:F1} mm behind the lens");
    double wide = v.Shown(waist), far = beam.RayleighRange.Value.EvaluateDouble() * 1000;
    return LinePlot("beam radius (mm) over distance behind the lens (mm)", 0, 2 * v.Shown(focal),
        ("with the lens", d => narrow * Math.Sqrt(1 + Math.Pow((d - behind) / range, 2))),
        ("without", d => wide * Math.Sqrt(1 + Math.Pow(d / far, 2))));
})
```
