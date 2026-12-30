# Polygons and curves
Polygons and curves computed exactly.

## Subtract one polygon from another
A square minus a smaller square leaves a ring with a hole and area 12.
level: further
tags: polygon, area, clipping
library: Geometry.Shapes.Point, Geometry.PolygonBoolean, Units.Quantities.Area-1
expect: text "12"

```csharp
Point Pt(int x, int y) => Point.Create2D(x, y);
var ring = PolygonBoolean.Difference([Pt(0, 0), Pt(4, 0), Pt(4, 4), Pt(0, 4)], [Pt(1, 1), Pt(3, 1), Pt(3, 3), Pt(1, 3)]);
foreach (var region in ring) Console.WriteLine($"holes: {region.Holes.Count}");
ring[0].Area
```

## Implicit equation of a Bezier curve
The Bezier curve with the control points (-1, 1), (0, -1), (1, 1) lies on the parabola y = x^2.
level: advanced
tags: bezier, implicit curve
library: Core.Expressions.Expression, Geometry.BezierCurve, Geometry.Shapes.Point
expect: math "x^{2} - y"

```csharp
var y = Expression.Variable("y");
var curve = new BezierCurve([Point.Create2D(-1, 1), Point.Create2D(0, -1), Point.Create2D(1, 1)]);
curve.ImplicitEquation(x, y)
```
