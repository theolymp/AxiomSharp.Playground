# Digital logic
Truth tables and minimal circuits.

## Karnaugh map from minterms
Groups, the minimal sum of products and product of sums.
level: first
kinds: plot
tags: karnaugh, boolean, minterms
expect: plot "((NOT(a) AND NOT(c)) AND d)"

```ask
karnaugh 0,1,2,5,8,9,10 vars a,b,c,d
```

## Karnaugh map
The minimal sum of products of a four-variable function, drawn with its groups; Typst and LaTeX source to copy.
level: further
kinds: plot
tags: karnaugh, boolean, minimisation
library: Logic.KarnaughMap
expect: plot "((NOT(a) AND NOT(c)) AND d)"

```csharp
var map = KarnaughMap.From([0, 1, 2, 5, 8, 9, 10], variables: ["a", "b", "c", "d"]);
Console.WriteLine($"DNF: {map.MinimalDnf}");
Console.WriteLine($"CNF: {map.MinimalCnf}");
map
```
