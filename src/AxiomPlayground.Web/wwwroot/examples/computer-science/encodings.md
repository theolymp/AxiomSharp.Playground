# Number formats
Other bases, old numerals and what a computer really stores.

## The same number in any base
Forty three and three eighths has a finite expansion in base two.
level: first
tags: binary, base conversion, fraction
library: NumberSystems.Conversion.PolyadicNumber
expect: console "2B.6"

```csharp
var bits = PolyadicNumber.FromDecimal(43.375, 2);
Console.WriteLine($"and in base 16: {PolyadicNumber.FromDecimal(43.375, 16)}");
bits
```

## Roman numerals
Years in Roman letters, with one accepted spelling for each number.
level: first
kinds: interactive plot
tags: roman numerals, parsing
library: NumberSystems.Conversion.RomanNumeral
expect: panel "year"

```csharp
var year = Knob("year", 1, 3999, 1994, step: 1);
Live(year, v =>
{
    var roman = new RomanNumeral(v.Whole(year));
    Console.WriteLine($"{v.Whole(year)} = {roman}, IIII accepted: {RomanNumeral.TryParse("IIII", out _)}");
    return StemPlot("letters of the numeral", ("value", roman.ToString().Select((c, i) => ((double)i, Math.Log10("IVXLCDM".IndexOf(c) switch { 0 => 1, 1 => 5, 2 => 10, 3 => 50, 4 => 100, 5 => 500, _ => 1000 }) + 0.2)).ToArray()));
})
```

## Decimal digits in four bits
Each decimal digit is stored on its own, which wastes some patterns but keeps decimals exact.
level: further
tags: BCD, bits, decimal
library: NumberSystems.Conversion.BCDNumber
expect: console "101001001000"

```csharp
var bcd = BCDNumber.FromDecimal(125);
Console.WriteLine($"bits from the lowest: {string.Join("", bcd.ToBinary().Digits)}");
bcd
```

## What 0.1 really is
A 32-bit floating point number holds the nearest binary fraction, not one tenth.
level: first
tags: floating point, rounding, bits
library: NumberSystems.Conversion.MachineNumber, NumberSystems.Conversion.FloatFormat
expect: text "13421773/134217728"

```csharp
var tenth = MachineNumber.FromDouble(0.1, FloatFormat.Single);
Console.WriteLine(tenth.ToBitString());
tenth.ToRational()
```

## Adding in two arithmetics
In binary arithmetic 0.1 + 0.2 misses 0.3, exact fractions hit it.
level: first
tags: rounding error, exactness, double
expect: console "double: False"

```csharp
Console.WriteLine($"double: {0.1 + 0.2 == 0.3}");
Console.WriteLine($"fraction: {1.Over(10) + 2.Over(10) == 3.Over(10)}");
```
