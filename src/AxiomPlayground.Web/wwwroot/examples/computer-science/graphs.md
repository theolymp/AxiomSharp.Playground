# Graphs
Weighted graphs, trees and graph polynomials.

## Weighted graph
An edge list, drawn with its minimum spanning tree.
level: first
kinds: plot
tags: graph, network, weights
expect: plot "4"

```ask
graph A-B:4, A-C:1, C-B:2, B-D:5, C-D:8, D-E:3, C-E:9
```

## Minimum spanning tree
A weighted graph drawn with the tree of Kruskal's algorithm highlighted.
level: further
kinds: plot
tags: spanning tree, network
library: GraphTheory.Graph-1, GraphTheory.GraphAlgorithms
expect: plot "10"

```csharp
var g = Graph<string>.Undirected(
    ("A", "B", 4), ("A", "C", 1), ("C", "B", 2), ("B", "D", 5),
    ("C", "D", 8), ("C", "E", 10), ("D", "E", 2), ("D", "F", 6), ("E", "F", 3));
var tree = GraphAlgorithms.KruskalMST(g);
Console.WriteLine($"total weight {tree.Aggregate(Rational.Zero, (sum, e) => sum + e.Weight)}");
GraphPlot(g, tree)
```

## Tutte polynomial
One polynomial of the complete graph K4 counts its spanning trees, forests and acyclic orientations.
level: advanced
tags: tutte polynomial, graph invariant
library: GraphTheory.Graph-1, GraphTheory.GraphAlgorithms, GraphTheory.TuttePolynomial
expect: text "x^3 + y^3 + 3*x^2 + 4*x*y + 3*y^2 + 2*x + 2*y"

```csharp
var k4 = Graph<int>.Undirected((0, 1), (0, 2), (0, 3), (1, 2), (1, 3), (2, 3));
var tutte = GraphAlgorithms.TuttePolynomial(k4);
Console.WriteLine($"{tutte.SpanningTreeCount} spanning trees, {tutte.ForestCount} forests, {tutte.AcyclicOrientationCount} acyclic orientations");
tutte.ToString()
```
