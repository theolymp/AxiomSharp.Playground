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

## Printing on a made-up press
A profile of an invented press turns a screen colour into four inks and shows what survives on paper.
level: advanced
kinds: interactive plot
tags: CMYK, soft proof, ink limit, ICC profile
library: Colors.IccProfile, Colors.IccHeader, Colors.IccLut16Data, Colors.IccColorTable, Colors.IccTableCurve, Colors.IccDevice, Colors.Srgb-1
expect: panel "red, green"

```csharp
var red = Knob("red", 0, 100, 80, unit: "%", step: 5);
var green = Knob("green", 0, 100, 50, unit: "%", step: 5);
var blue = Knob("blue", 0, 100, 20, unit: "%", step: 5);
var blackShare = Knob("gray as black", 0, 100, 60, unit: "%", step: 10);
var paperWhite = Knob("paper", 50, 100, 90, unit: "%", step: 5);
var inkLimit = Knob("ink limit", 100, 400, 220, unit: "%", step: 10);
// a press that exists only here: tables with three grid points per channel, filled by a formula
IccLut16Data PressTable(int inputs, int outputs, Func<double[], int, double> ink)
{
    var values = new List<ushort>();
    var point = new double[inputs];
    for (var node = 0; node < (int)Math.Pow(3, inputs); node++)
    {
        for (int i = inputs - 1, rest = node; i >= 0; i--, rest /= 3) point[i] = rest % 3 / 2.0;
        for (var o = 0; o < outputs; o++) values.Add((ushort)Math.Round(Math.Clamp(ink(point, o), 0, 1) * 65535));
    }
    var table = new IccColorTable([.. Enumerable.Repeat(3, inputs)], outputs, [.. values]);
    var straight = new IccTableCurve(0, 65535);
    return new([.. Enumerable.Repeat(straight, inputs)], table, [.. Enumerable.Repeat(straight, outputs)]);
}
Live([red, green, blue, blackShare, paperWhite, inkLimit], v =>
{
    double black = v[blackShare], paper = v[paperWhite];
    var press = new IccProfile
    {
        Header = new IccHeader { DeviceClass = "prtr", ColorSpace = "CMYK", ConnectionSpace = "Lab " },
        Tags =
        [
            // inks to lightness, a and b
            new("A2B0", PressTable(4, 3, (d, o) => o == 0 ? (1 - 0.3 * d[0] - 0.4 * d[1] - 0.1 * d[2]) * (1 - 0.9 * d[3]) * paper
                : o == 1 ? 0.5 + 0.25 * (d[1] - d[0]) : 0.5 + 0.25 * (d[2] - 0.5 * d[0] - 0.5 * d[1]))),
            // lightness, a and b back to inks: part of the gray moves to the black plate
            new("B2A0", PressTable(3, 4, (lab, o) =>
            {
                double gray = 1 - lab[0], key = black * gray;
                return o == 3 ? key : gray - key + (o == 0 ? 0.5 - lab[1] : o == 1 ? lab[1] - 0.5 : lab[2] - 0.5);
            })),
        ],
    }.ToDevice();
    var wanted = new Srgb<double>(v[red], v[green], v[blue]);
    var inks = IccDevice.Srgb.To(press).ToCmyk(wanted);
    var proof = IccDevice.Srgb.Proof(press).Convert(wanted);
    Console.WriteLine($"cyan {inks.C:P0}, magenta {inks.M:P0}, yellow {inks.Y:P0}, black {inks.K:P0}");
    Console.WriteLine($"total ink {inks.TotalInk():P0}: {(inks.IsWithinInkLimit(v[inkLimit]) ? "within" : "over")} the limit of {v[inkLimit]:P0}");
    return Stack(Swatches(("on the screen", wanted), ("soft proof", proof)),
        StemPlot("ink in percent (limit in orange)", ["cyan", "magenta", "yellow", "black", "total"],
            ("ink", [(1, 100 * inks.C), (2, 100 * inks.M), (3, 100 * inks.Y), (4, 100 * inks.K), (5, 100 * inks.TotalInk())]),
            ("limit", [(5.15, 100 * v[inkLimit])])));
})
```
