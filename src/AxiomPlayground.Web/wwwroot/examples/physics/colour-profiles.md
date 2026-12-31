# Colour profiles
Why the same pixel looks different on two screens, and how an ICC profile puts it right.

## What is inside an ICC profile
Write the profile of a wide screen, read the bytes back and list what they hold.
level: first
tags: icc, profile, file format, display p3
library: Colors.IccProfile, Colors.RgbSpace, Colors.IccCurve
expect: console "Display P3"

```csharp
var made = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
var bytes = IccProfile.Create(RgbSpace.DisplayP3, IccCurve.Srgb, made, "Display P3").Write();
var profile = IccProfile.Read(bytes);
Console.WriteLine($"{profile.Description}, version {profile.Header.Version}, {bytes.Length} bytes");
string.Join(" ", profile.Tags.Select(t => t.Signature))
```

## The same pixel on two screens
One pixel, read once as sRGB and once as Adobe RGB.
level: first
kinds: interactive plot
tags: icc, pixel, adobe rgb, conversion
library: Colors.IccDevice, Colors.IccTransform, Colors.Srgb-1
expect: panel "green"

```csharp
var red = Knob("red", 0, 255, 40, step: 1);
var green = Knob("green", 0, 255, 200, step: 1);
var blue = Knob("blue", 0, 255, 90, step: 1);
Live([red, green, blue], v =>
{
    byte[] pixel = [(byte)v.Whole(red), (byte)v.Whole(green), (byte)v.Whole(blue)];
    var shown = new byte[3];
    IccDevice.AdobeRgb.To(IccDevice.Srgb).Convert(pixel, shown);
    Console.WriteLine($"the Adobe RGB pixel {string.Join(" ", pixel)} is the sRGB pixel {string.Join(" ", shown)}");
    Srgb<double> Colour(byte[] p) => new(p[0] / 255.0, p[1] / 255.0, p[2] / 255.0);
    return Swatches(("meant as sRGB", Colour(pixel)), ("meant as Adobe RGB", Colour(shown)));
})
```

## A red that sRGB cannot show
Turn up the saturation on a wide screen until the ordinary one gives up.
level: further
kinds: interactive plot
tags: icc, gamut, clipping, display p3
library: Colors.IccDevice, Colors.IccTransform, Core.NumberSystems.Rational
expect: panel "saturation"

```csharp
var saturation = Knob("saturation", 0, 100, 90, unit: "%", step: 5);
Live(saturation, v =>
{
    var rest = 1 - v.Exact(saturation);
    var toSrgb = IccDevice.DisplayP3.To(IccDevice.Srgb);
    var light = toSrgb.ToLinear(1, rest, rest);
    Console.WriteLine(toSrgb.IsInGamut(1, rest, rest) ? "sRGB can show it" : "outside sRGB: more than 1 or less than 0 is cut off");
    return StemPlot("light needed on an sRGB screen",
        ("red", [(1, light.R.ToDouble())]), ("green", [(2, light.G.ToDouble())]), ("blue", [(3, light.B.ToDouble())]));
})
```

## How a screen turns numbers into light
The curve of sRGB beside a plain power of the pixel value.
level: first
kinds: interactive plot
tags: icc, gamma, curve, light
library: Colors.IccCurve, Colors.IccGammaCurve, Core.NumberSystems.Rational
expect: panel "gamma"

```csharp
var gamma = Knob("gamma", 1, 3, 2.2, step: 0.1);
Live(gamma, v =>
{
    var power = new IccGammaCurve(v.Exact(gamma));
    return LinePlot("light over pixel value", 0, 1, ("sRGB", x => IccCurve.Srgb.Evaluate(x)), ("power", x => power.Evaluate(x)));
})
```

## White paper on a white screen
Three ways to convert keep the paper white, the fourth shows how dim it really is.
level: advanced
tags: icc, rendering intent, white point, paper
library: Colors.IccProfile, Colors.IccIntent, Colors.IccDevice, Core.NumberSystems.Rational, Colors.IccCurve, Colors.IccXyzData, Colors.IccXyz
expect: text "AbsoluteColorimetric: 1/2"

```csharp
var brightness = 1.Over(2);
var white = IccProfile.ConnectionWhite;
var made = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
var plain = IccProfile.CreateGray(IccCurve.Identity, made, "paper");
// a profile whose measured paper white has only half the light
var measured = new IccXyzData(new IccXyz(white.X * brightness, brightness, white.Z * brightness));
var paper = plain with
{
    Header = plain.Header with { DeviceClass = "scnr" },
    Tags = [.. plain.Tags.Where(t => t.Signature != "wtpt"), new("wtpt", measured)],
};
var screen = IccDevice.Gray(IccCurve.Identity);
string.Join("\n", Enum.GetValues<IccIntent>().Select(i => $"{i}: {paper.To(screen, i).Convert((Rational)1).R}"))
```
