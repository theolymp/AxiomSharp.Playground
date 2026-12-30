# Topology
Spaces put together from pieces.

## Gluing sets: a pushout
Two finite sets glued along a shared point, from category theory.
level: advanced
tags: pushout, gluing
library: AlgebraicStructures.CategoryTheory.SetObject, AlgebraicStructures.CategoryTheory.SetMorphism, AlgebraicStructures.CategoryTheory.SetConstructions, AlgebraicStructures.CategoryTheory.Pushout-2
expect: text "(0, a1), (0, a2), (0, a3), (1, b2)"

```csharp
// namespaces outside the default imports are written in full
var C = AxiomSharp.AlgebraicStructures.CategoryTheory.SetObject.Finite("C", "C", new[] { "joint" });
var A = AxiomSharp.AlgebraicStructures.CategoryTheory.SetObject.Finite("A", "A", new[] { "a1", "a2", "a3" });
var B = AxiomSharp.AlgebraicStructures.CategoryTheory.SetObject.Finite("B", "B", new[] { "b1", "b2" });
var f = new AxiomSharp.AlgebraicStructures.CategoryTheory.SetMorphism("f", C, A, c => "a3");
var g = new AxiomSharp.AlgebraicStructures.CategoryTheory.SetMorphism("g", C, B, c => "b1");
var p = AxiomSharp.AlgebraicStructures.CategoryTheory.SetConstructions.Pushout(f, g);
Console.WriteLine($"3 + 2 - 1 = {p.PushoutObject.Elements.Count} elements");
string.Join(", ", p.PushoutObject.Elements)
```
