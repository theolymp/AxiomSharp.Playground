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
