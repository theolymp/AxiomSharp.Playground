# Games and matching
Stable matchings and equilibria.

## Stable matching
Three doctors, two clinics with places: nobody has a reason to swap.
level: further
tags: matching, assignment
library: GraphTheory.GraphAlgorithms
expect: text "(a, City), (b, Lake), (c, City)"

```csharp
var doctors = new Dictionary<string, IReadOnlyList<string>> { ["a"] = ["City"], ["b"] = ["City", "Lake"], ["c"] = ["City", "Lake"] };
var clinics = new Dictionary<string, IReadOnlyList<string>> { ["City"] = ["c", "a", "b"], ["Lake"] = ["b", "c"] };
var places = new Dictionary<string, int> { ["City"] = 2 };
string.Join(", ", GraphAlgorithms.StableMatching(doctors, clinics, places))
```

## Nash equilibria
Battle of the sexes: two pure equilibria and a mixed one, all exact.
level: further
tags: game theory, equilibrium
library: Optimization.GameTheory, Core.NumberSystems.Rational, Units.Quantities.Length-1
expect: text "3"

```csharp
var equilibria = GameTheory.NashEquilibria(
    new Rational[,] { { 2, 0 }, { 0, 1 } },
    new Rational[,] { { 1, 0 }, { 0, 2 } });
foreach (var e in equilibria.Equilibria) Console.WriteLine($"row ({string.Join(", ", e.Row)}), column ({string.Join(", ", e.Column)}): payoffs {e.RowPayoff} and {e.ColumnPayoff}");
equilibria.Equilibria.Length
```
