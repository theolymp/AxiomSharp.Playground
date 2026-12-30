# Sets
Finite sets, intervals, relations and sets with degrees of membership.

## Counting a union
Two sets are joined, and the common element counts once.
level: first
tags: sets, union, cardinality
library: Core.Expressions.Expression
expect: console "common: 1"

```csharp
var a = Expression.FiniteSet(1, 2, 3);
var b = Expression.FiniteSet(3, 4);
Console.WriteLine($"common: {(a & b).Evaluate()}");
(a | b).Evaluate()
```

## Intervals with open ends
Union and intersection keep track of which ends belong to the set.
level: further
tags: intervals, open, closed
library: Sets.IntervalAlgebra, Sets.IntervalAlgebra+Interval
expect: console "union [0,5)"

```csharp
var closed = IntervalAlgebra.Interval.Closed(0, 2);
var rightOpen = IntervalAlgebra.Interval.ClosedOpen(1, 5);
Console.WriteLine($"union {closed | rightOpen}");
closed & rightOpen
```

## Remainders make classes
Numbers with the same remainder form an equivalence relation that splits the set.
level: advanced
tags: relation, equivalence, classes, modulo
expect: text "0,3,6"

```csharp
var domain = new HashSet<int>(Enumerable.Range(0, 9));
var same = new HashSet<(int, int)>(from a in domain from b in domain where (a - b) % 3 == 0 select (a, b));
Console.WriteLine($"equivalence: {RelationAlgebra.IsEquivalenceRelation(same, domain)}");
string.Join(" | ", domain.GroupBy(a => a % 3).Select(c => string.Join(",", c)))
```

## A little bit warm
In a fuzzy set an element belongs to a degree between 0 and 1.
level: further
tags: fuzzy set, membership, union
library: Sets.FuzzySet-1
expect: console "autumn: warm or sunny 1"

```csharp
var warm = new FuzzySet<string>(new Dictionary<string, decimal> { ["spring"] = 0.2m, ["summer"] = 0.8m });
var sunny = new FuzzySet<string>(new Dictionary<string, decimal> { ["summer"] = 0.5m, ["autumn"] = 1m });
foreach (var season in new[] { "spring", "summer", "autumn" }) Console.WriteLine($"{season}: warm or sunny {(warm | sunny).MembershipDegree(season)}");
```
