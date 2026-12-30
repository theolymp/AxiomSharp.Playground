# Triangles, circles and polygons
Exact lengths, areas and tests for points and lines.

## The area from three sides
A triangle with sides 3, 4 and 5 is right-angled, and its area needs no angle.
level: first
tags: triangle, heron, pythagoras
library: Geometry.Triangle
expect: console "right angled: True"

```csharp
var triangle = new AxiomSharp.Geometry.Triangle(3, 4, 5);
Console.WriteLine($"right angled: {triangle.IsRightAngled()}, half perimeter {triangle.SemiPerimeter}");
triangle.AreaHeron()
```

## Triples of whole numbers
Three parameters produce whole-numbered right triangles.
level: first
tags: pythagorean triple, integers
library: Geometry.Triangle
expect: console "(8, 15, 17)"

```csharp
for (var r = 2; r <= 5; r++) Console.WriteLine(AxiomSharp.Geometry.Triangle.GeneratePythagoreanTriple(k: 1, r: r, s: 1));
```

## Area that keeps pi
The area of a circle stays a multiple of pi until a number is asked for.
level: first
tags: circle, pi, sector, exact
library: Geometry.Circle, Units.Quantities.Area-1
expect: text "pi * 4"

```csharp
var circle = new AxiomSharp.Geometry.Circle(2);
Console.WriteLine($"sector of one radian: {circle.SectorArea(1)}");
circle.Area()
```

## Is the point inside
A polygon answers exactly whether a point lies in it.
level: first
kinds: interactive plot
tags: polygon, containment, slider
library: Geometry.Shapes.Polygon, Geometry.Shapes.Point, Geometry.Shapes.PredicateExpression, Core.NumberSystems.Rational
expect: panel "x of the point, y of the point"

```csharp
var (px, py) = (Knob("x of the point", -1, 7, 2, step: 1), Knob("y of the point", -1, 5, 1, step: 1));
Live([px, py], v =>
{
    var shape = new Polygon([AxiomSharp.Geometry.Shapes.Point.Create2D(0, 0), AxiomSharp.Geometry.Shapes.Point.Create2D(6, 0), AxiomSharp.Geometry.Shapes.Point.Create2D(3, 4)]);
    var hit = ((AxiomSharp.Geometry.Shapes.PredicateExpression)shape.Contains(AxiomSharp.Geometry.Shapes.Point.Create2D(v.Whole(px), v.Whole(py)))).Holds(new Dictionary<string, Rational>());
    Console.WriteLine(hit ? "inside" : "outside");
    return LinePlot("triangle and point", -1, 7, ("outline", s => s < 0 || s > 6 ? 0 : s < 3 ? 4 * s / 3 : 8 - 4 * s / 3), ("height of the point", _ => v[py]));
})
```

## Area and perimeter of a rectangle with letters
The sides may be letters, and the results are formulas.
level: further
tags: rectangle, letters, formula
library: Core.Expressions.Expression, Geometry.Rectangle, Geometry.Shapes.Point, Units.Quantities.Area-1
expect: console "perimeter"

```csharp
var (a, b) = (Expression.Variable("a"), Expression.Variable("b"));
var rectangle = new Rectangle(AxiomSharp.Geometry.Shapes.Point.Create2D(0, 0), a, b);
Console.WriteLine($"perimeter {rectangle.Perimeter}");
rectangle.Area
```

## A tilted square in space
A quadrilateral in three dimensions is tested for flatness and for a point inside.
level: advanced
tags: space, planar, containment, 3d
library: Geometry.Shapes.Polygon, Geometry.Shapes.Point, Core.NumberSystems.Rational, Core.Expressions.Expression, Core.Expressions.Condition+Constant
expect: console "middle inside: True"

```csharp
var tilted = new Polygon([AxiomSharp.Geometry.Shapes.Point.Create3D(0, 0, 0), AxiomSharp.Geometry.Shapes.Point.Create3D(1, 0, 1), AxiomSharp.Geometry.Shapes.Point.Create3D(1, 1, 2), AxiomSharp.Geometry.Shapes.Point.Create3D(0, 1, 1)]);
var none = new Dictionary<string, Rational>();
var middle = new AxiomSharp.Geometry.Shapes.Point(Expression.Constant(1.Over(2)), Expression.Constant(1.Over(2)), Expression.Constant(1));
Console.WriteLine($"flat: {tilted.IsPlanar.Holds(none)}");
Console.WriteLine($"middle inside: {((AxiomSharp.Geometry.Shapes.PredicateExpression)tilted.Contains(middle)).Holds(none)}");
```
