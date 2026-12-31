# Number puzzles
Counting and number theory questions.

## Exact harmonic number
1 + 1/2 + ... + 1/60 as one exact fraction.
level: first
tags: harmonic number, fractions
library: Core.NumberSystems.Rational, Core.Expressions.Expression, Core.Expressions.Condition+Constant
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
Fractions never round: the denominator of the logistic map doubles its length at every step.
level: further
kinds: interactive plot
tags: chaos, logistic map, big numbers, fractions
library: Core.NumberSystems.Rational
expect: panel "steps"

```csharp
var steps = Knob("steps", 1, 14, 8, step: 1);
Live(steps, v =>
{
    var value = (Rational)1 / 3;
    var bits = new (double X, double Y)[v.Whole(steps)];
    for (int i = 0; i < bits.Length; i++)
    {
        value = value * (1 - value) * 7 / 2;
        bits[i] = (i + 1, value.Denominator.GetBitLength());
    }
    Console.WriteLine($"after {bits.Length} steps the value is about {value.ToDouble():F6}");
    Console.WriteLine($"the exact denominator needs {bits[^1].Y} bits");
    return StemPlot("bits of the denominator after each step", ("bits", bits));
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
