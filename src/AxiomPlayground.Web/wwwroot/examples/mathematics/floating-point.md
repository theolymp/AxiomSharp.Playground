# Exact against floating point
Where double loses digits and exact values keep them.

## A difference that vanishes
The square root of k² + 1 minus k is tiny; double loses it as k grows.
level: first
kinds: interactive plot
tags: precision, cancellation, double
library: Core.Expressions.Expression, Core.Expressions.Var, Core.Expressions.Fn, Core.NumberSystems.Rational
expect: panel "k = 10 to the power"

```csharp
var exponent = Slider("k = 10 to the power", 1, 12, 8, step: 1);
var argument = Var.New();
var root = Fn.Sqrt(argument * argument + 1) - argument;
Live(exponent, v =>
{
    var k = Rational.Pow(10, v.Whole(exponent));
    var d = k.ToDouble();
    Console.WriteLine($"double:  {Math.Sqrt(d * d + 1) - d}");
    Console.WriteLine($"exact:   {root.Evaluate(40, argument.Is(k)):E15}");
    return LinePlot("error of double in percent, k = 10^e", 1, 12, ("error in %", e =>
    {
        var big = Rational.Pow(10, (int)Math.Floor(e));
        var truth = root.Evaluate(40, argument.Is(big)).ToDouble();
        var b = big.ToDouble();
        return Math.Abs(Math.Sqrt(b * b + 1) - b - truth) / truth * 100;
    }));
})
```

## The sine of a huge angle
A double cannot even hold ten to the thirtieth; its sine belongs to a different number.
level: further
kinds: interactive plot
tags: precision, sine, argument reduction
library: Core.Expressions.Expression, Core.NumberSystems.Rational, Core.Expressions.Fn
expect: panel "sine of 10 to the power"

```csharp
var tens = Slider("sine of 10 to the power", 0, 40, 30, step: 1);
Live(tens, v =>
{
    var big = Rational.Pow(10, v.Whole(tens));
    Console.WriteLine($"a double holds {(BigInteger)big.ToDouble()}");
    Console.WriteLine($"double sine: {Math.Sin(big.ToDouble()):F16}");
    Console.WriteLine($"exact sine:  {Fn.Sin(big).Evaluate(20):F16}");
    var exponents = Enumerable.Range(0, 41).ToArray();
    return ScatterPlot("sine of 10^k over k", ("exact", [.. exponents.Select(k => ((double)k, Fn.Sin(Rational.Pow(10, k)).Evaluate(8).ToDouble()))]),
        ("double", [.. exponents.Select(k => ((double)k, Math.Sin(Rational.Pow(10, k).ToDouble())))]));
})
```

## Almost whole numbers
e to the π times the root of 163 misses a whole number only far behind the point; add decimals.
level: further
kinds: interactive plot
tags: precision, pi, almost integers
library: Core.Expressions.Expression, Core.Expressions.Fn, Core.NumberSystems.Rational
expect: panel "n, decimals shown"

```csharp
var pick = Choice("n", "163", "67", "43", "19");
var decimals = Slider("decimals shown", 1, 30, 14, step: 1);
Live([pick, decimals], v =>
{
    var n = int.Parse(v.Option(pick));
    var value = Fn.Exp(Fn.Pi * Fn.Sqrt(n));
    Console.WriteLine($"double: {Math.Exp(Math.PI * Math.Sqrt(n)):F12}");
    Console.WriteLine($"exact:  {value.Evaluate(60).ToString("F" + v.Whole(decimals), null)}");
    // how far each of the four numbers stays from the nearest whole number, as a power of ten
    var gaps = new[] { 163, 67, 43, 19 }.Select((d, i) =>
    {
        var x = Fn.Exp(Fn.Pi * Fn.Sqrt(d)).Evaluate(40);
        return (i + 1.0, Math.Log10(Math.Abs((x - Rational.Round(x, MidpointRounding.ToEven)).ToDouble())));
    }).ToArray();
    return StemPlot("distance to a whole number, power of ten", ["163", "67", "43", "19"], ("log10", gaps));
})
```

## One length in every unit
Conversions are exact fractions wherever the unit is defined by one.
level: first
kinds: interactive plot
tags: units, conversion, exact
library: Units.Core.PhysicalUnit, Units.Core.Dimensions
expect: panel "length"

```csharp
var length = Number("length", 0.001m, 1000m, 1m, unit: "m");
Live(length, v =>
{
    var given = v.Quantity(length);
    var names = new List<string>();
    var powers = new List<(double, double)>();
    foreach (var unit in PhysicalUnit.Known(Dimensions.LengthDimension))
    {
        var there = given.ConvertTo(unit.Unit);
        names.Add(unit.Unit.Symbol);
        powers.Add((names.Count, Math.Log10(there.Value.ToDouble())));
        var value = unit.IsExactInSi ? there.Value.ToString() : there.Value.ToDouble().ToString("G10");
        Console.WriteLine($"{value} {unit.Unit.Symbol}{(unit.IsExactInSi ? "" : " (has pi, rounded)")}");
    }
    return StemPlot("power of ten of the number in each unit", [.. names], ("log10", [.. powers]));
})
```
