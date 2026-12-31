# Number puzzles
Counting and number theory questions.

## Exact harmonic number
1 + 1/2 + ... + 1/60 as one exact fraction.
level: first
tags: harmonic number, fractions
library: Core.NumberSystems.Rational, Core.Expressions.Expression
expect: math "\frac{15117092380124150817026911}{3230237388259077233637600}"

```csharp
var h = Enumerable.Range(1, 60).Aggregate(Rational.Zero, (s, k) => s + new Rational(1, k));
Console.WriteLine($"{h.Numerator.ToString().Length}-digit numerator, about {h.ToDouble()}");
Expression.Constant(h)
```

## Ways to pay an amount
Coins of 1, 2 and 5: 541 ways to pay 100, and the generating function.
level: further
tags: counting, generating function, coins
library: Combinatorics.RestrictedPartitions, Statistics.GeneratingFunction
expect: math "eft(-x^{5} + 1\right) \cdot \left(-x + 1\right)}"

```csharp
Console.WriteLine($"{RestrictedPartitions.Count(100, [1, 2, 5])} ways");
RestrictedPartitions.GeneratingFunction([1, 2, 5], x)
```

## Largest number that cannot be made
With packs of 6, 9 and 20 every number above 43 can be made.
level: advanced
tags: frobenius, coins, number theory
library: NumberTheory.Representations
expect: text "43"

```csharp
Representations.FrobeniusNumber(6, 9, 20)
```

## An exact orbit of a chaotic map
At r = 3.5 the logistic map runs through four values, near 4 it never settles; as fractions its denominators about double in length at every step.
level: further
kinds: interactive plot
tags: chaos, logistic map, big numbers, fractions
library: Core.NumberSystems.Rational
expect: panel "r, start, steps"

```csharp
var r = Knob("r", 2.5, 4, 3.9, step: 0.05);
var start = Knob("start", 0.05, 0.95, 0.35, step: 0.05);
var steps = Knob("steps", 1, 60, 40, step: 1);
Live([r, start, steps], v =>
{
    var rate = v.Exact(r);
    var value = v.Exact(start);
    var last = 0.0;
    var orbit = new (double X, double Y)[v.Whole(steps)];
    for (int i = 0; i < orbit.Length; i++)
    {
        if (i < 14) { value = rate * value * (1 - value); last = value.ToDouble(); }
        else last = rate.ToDouble() * last * (1 - last);
        orbit[i] = (i + 1, last);
    }
    Console.WriteLine($"after {Math.Min(orbit.Length, 14)} exact steps the denominator needs {value.Denominator.GetBitLength()} bits");
    if (orbit.Length > 14) Console.WriteLine("beyond step 14 the picture goes on in floating point");
    return StemPlot("value after each step", ("x", orbit));
})
```

## Walking down the tree of fractions
Start between 0 and infinity and take the mediant until you hit 355/113, close to pi.
level: further
tags: Stern-Brocot tree, mediant, continued fraction, pi
library: Core.NumberSystems.Rational
expect: console "26 steps"

```csharp
var target = (Rational)355 / 113;
var (a, b, c, d) = (0, 1, 1, 0);          // the fractions a/b and c/d around the target
var path = "";
while (true)
{
    var middle = (Rational)(a + c) / (b + d);
    if (middle == target) break;
    if (middle < target) { (a, b) = (a + c, b + d); path += "R"; }
    else { (c, d) = (a + c, b + d); path += "L"; }
}
Console.WriteLine($"{path.Length + 1} steps, turns: {path}");
// the lengths of the runs are the continued fraction of 355/113
Console.WriteLine($"355/113 = 3 + 1/(7 + 1/16): {3 + 1 / (7 + (Rational)1 / 16) == target}");
```
