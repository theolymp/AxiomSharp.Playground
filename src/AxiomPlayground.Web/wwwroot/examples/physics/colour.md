# Colour
Mixing, contrast, notations and pixel values. The colours are shown, the numbers behind them are exact.

## Two ways round the colour wheel
Red and blue meet in magenta or in green, depending on the way round the wheel.
level: first
kinds: plot
tags: mixing, hue, gradient, colour wheel
library: Colors.ColorMix, Colors.Srgb-1, Colors.MixSpace, Colors.HuePath
expect: plot "the long way"

```csharp
var red = new Srgb<double>(1, 0, 0);
var blue = new Srgb<double>(0, 0, 1);
ColorStrips(
    ("the short way", t => ColorMix.Mix(red, blue, t, MixSpace.Hsl, HuePath.Shorter)),
    ("the long way", t => ColorMix.Mix(red, blue, t, MixSpace.Hsl, HuePath.Longer)))
```

## Which gradient looks even
The same two colours, mixed in four colour spaces.
level: first
kinds: interactive plot
tags: gradient, oklab, linear light, mixing
library: Colors.ColorMix, Colors.Srgb-1, Colors.MixSpace, Colors.Oklch-1
expect: panel "hue"

```csharp
var hue = Knob("hue", 0, 360, 260, unit: "°", step: 5);
Live(hue, v =>
{
    var from = new Oklch<double>(0.45, 0.15, v.Shown(hue)).ToSrgb();
    var to = new Srgb<double>(1, 0.9, 0.2);
    return ColorStrips(
        ("the codes of the pixels", t => ColorMix.Mix(from, to, t, MixSpace.Srgb)),
        ("amounts of light", t => ColorMix.Mix(from, to, t, MixSpace.LinearRgb)),
        ("Lab", t => ColorMix.Mix(from, to, t, MixSpace.Lab)),
        ("Oklab", t => ColorMix.Mix(from, to, t, MixSpace.Oklab)));
})
```

## Half grey is not half the light
The middle between black and white is much lighter when light is mixed instead of pixel codes.
level: first
kinds: plot
tags: gamma, linear light, grey
library: Colors.ColorMix, Colors.Srgb-1, Colors.MixSpace
expect: plot "half the light"

```csharp
var black = new Srgb<double>(0, 0, 0);
var white = new Srgb<double>(1, 1, 1);
Swatches(("black", black),
    ("half the code", ColorMix.Mix(black, white, 0.5, MixSpace.Srgb)),
    ("half the light", ColorMix.Mix(black, white, 0.5, MixSpace.LinearRgb)),
    ("white", white))
```

## Why yellow text on white is unreadable
The contrast ratio of two colours is an exact fraction. Text needs at least 4.5.
level: first
tags: contrast, accessibility, WCAG, text
library: Colors.Contrast, Colors.Srgb-1, Core.NumberSystems.Rational
expect: text "5250/4889"

```csharp
var text = new Srgb<Rational>(1, 1, 0);
var paper = new Srgb<Rational>(1, 1, 1);
Contrast.Ratio(text, paper)
```

## How dark must the text be
Turn the lightness of blue text on white until it can be read.
level: first
kinds: interactive plot
tags: contrast, accessibility, WCAG, lightness
library: Colors.Contrast, Colors.Oklch-1, Colors.Srgb-1, Colors.Gamut
expect: panel "lightness"

```csharp
var lightness = Knob("lightness", 20, 95, 70, unit: "%", step: 1);
Live(lightness, v =>
{
    var white = new Srgb<double>(1, 1, 1);
    var ink = Gamut.ReduceChroma(new Oklch<double>(v[lightness], 0.15, 255)).ToSrgb();
    var ratio = Contrast.Ratio(ink, white);
    Console.WriteLine($"contrast {ratio:0.00}: {(ratio >= 7 ? "good for every text" : ratio >= 4.5 ? "enough for text" : ratio >= 3 ? "large text only" : "too weak")}");
    return Swatches(("text", ink), ("paper", white));
})
```

## The most colourful green the screen has
Lightness and hue stay, the colourfulness shrinks until the screen can show the colour.
level: further
kinds: interactive plot
tags: gamut, oklch, chroma, screen
library: Colors.Gamut, Colors.Oklch-1
expect: panel "hue"

```csharp
var hue = Knob("hue", 0, 360, 150, unit: "°", step: 5);
var lightness = Knob("lightness", 30, 90, 70, unit: "%", step: 5);
Live([hue, lightness], v =>
{
    var fitted = Gamut.ReduceChroma(new Oklch<double>(v[lightness], 0.4, v.Shown(hue)));
    Console.WriteLine($"largest chroma: {fitted.C:0.000}");
    var best = fitted.C;
    return ColorStrips(("from grey to the edge of the screen", t => new Oklch<double>(v[lightness], t * best, v.Shown(hue)).ToSrgb()));
})
```

## One colour, many notations
Style sheet notations are read as exact numbers and written in any other notation.
level: first
tags: css, hex, hsl, oklch, notation
library: Colors.CssColor
expect: text "hsl(270 50% 40%)"

```csharp
var c = CssColor.Parse("#663399");
(c.ToString("rgb"), c.ToString("hsl"), c.ToString("oklch:4"))
```

## How different do two colours look
The older formula sees twice the distance between these two blues that the newer one does.
level: advanced
tags: colour difference, CIEDE2000, Lab
library: Colors.ColorDifference, Colors.Lab-1
expect: text "2.04"

```csharp
var a = new Lab<double>(50, 2.6772, -79.7751);
var b = new Lab<double>(50, 0, -82.7485);
(ColorDifference.Cie76(a, b), ColorDifference.Ciede2000(a, b))
```

## What a translucent pixel forgets
A pixel stored with its opacity multiplied in keeps only a few levels when it is nearly transparent.
level: further
tags: alpha, transparency, quantisation, pixel
library: Colors.PremultipliedAlpha
expect: text "(1, 85, 4)"

```csharp
byte alpha = 3, channel = 100;
var stored = PremultipliedAlpha.Premultiply(channel, alpha);
PremultipliedAlpha.TryUnpremultiply(stored, alpha, out var back);
// the stored byte, what comes back instead of 100, and how many levels survive at all
(stored, back, PremultipliedAlpha.RecoverableLevels(alpha))
```

## Black is not zero in a video
Video keeps black at code 16 and white at 235; ten bits only multiply both by four.
level: first
tags: video, quantisation, limited range, bits
library: Colors.Quantization, Colors.ColorRange, Core.NumberSystems.Rational
expect: text "(502, 0)"

```csharp
var half = 1.Over(2);
var q = Quantization.Quantize(half, 10, ColorRange.Limited);
(q.Code, q.Error)
```
