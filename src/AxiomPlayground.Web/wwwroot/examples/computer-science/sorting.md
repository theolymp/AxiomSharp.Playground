# Sorting
Sorting methods that work for any number type.

## Sorting positions instead of values
The order of the positions says which entry comes first, and the largest two are picked directly.
level: first
tags: sorting, argsort, largest
library: Algorithms.NetworkSort
expect: console "order: 1, 3, 0, 2"

```csharp
double[] temperatures = [21.5, 18.0, 25.25, 19.75];
Console.WriteLine($"order: {string.Join(", ", NetworkSort.ArgSort<double>(temperatures))}");
NetworkSort.Largest<double>(temperatures, 2)
```

## Sorting fractions
Exact fractions are compared without rounding, so one third comes before one half.
level: first
tags: sorting, fractions, comparer
library: Core.NumberSystems.Rational, Algorithms.NetworkSort
expect: text "[2/7, 1/3, 1/2, 3/4]"

```csharp
Rational[] parts = [3.Over(4), 1.Over(3), 1.Over(2), 2.Over(7)];
NetworkSort.Sort(parts.AsSpan(), Comparer<Rational>.Default);
parts
```

## Choosing a method
Words are sorted with a named algorithm, here one that likes partly sorted input.
level: further
tags: sorting, algorithm, strings
library: Algorithms.SortAlgorithm
expect: text "[apple, date, fig, kiwi, pear]"

```csharp
string[] words = ["pear", "fig", "apple", "date", "kiwi"];
words.Sort(SortAlgorithm.Tim, StringComparer.Ordinal);
words
```

## Counting instead of comparing
Small whole numbers are sorted by counting how often each one occurs.
level: further
tags: counting sort, distribution sort, integers
library: Algorithms.DistributionSort
expect: text "[18, 21, 21, 34, 34, 34, 65]"

```csharp
int[] ages = [34, 21, 34, 18, 65, 21, 34];
DistributionSort.Counting(ages);
ages
```
