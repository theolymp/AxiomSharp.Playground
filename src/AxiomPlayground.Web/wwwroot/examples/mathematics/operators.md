# Norms and operators
Lengths of vectors and linear maps on spaces.

## Three ways to measure a vector
The sum of the sizes, the largest size and the usual length of the same vector.
level: first
tags: norm, vector length, maximum norm
library: Core.NumberSystems.Rational, FunctionalAnalysis.EuclideanNorm
expect: console "sum norm 19"

```csharp
Rational[] v = [3, -4, 12];
Console.WriteLine($"sum norm {new PNorm(Rational.One).Compute([.. v])}, maximum norm {new MaximumNorm().Compute([.. v])}");
new EuclideanNorm().Compute([.. v])
```

## Inner product and right angles
The inner product of two vectors is zero exactly when they are perpendicular.
level: further
tags: inner product, orthogonal, hilbert space
library: FunctionalAnalysis.FiniteRealHilbertSpace, Core.NumberSystems.Rational, FunctionalAnalysis.InnerProduct-1
expect: text "0"

```csharp
var space = new FiniteRealHilbertSpace(3);
Rational[] u = [1, 2, 3], w = [3, 0, -1];
space.InnerProduct.Compute([.. u], [.. w])
```

## The second derivative as an operator
An operator takes a function and gives a function.
level: further
tags: differential operator, derivative
library: FunctionalAnalysis.DifferentialOperator
expect: text "6 * x"

```csharp
var second = new DifferentialOperator(order: 2);
second.Apply(x * x * x)
```


## Area under a curve, and the constant
The definite integral is an exact number, the indefinite one carries a free constant.
level: first
tags: integral, area, constant of integration
library: Formulas.Calculus.CalculusExtensions, Core.Expressions.Expression, Calculus.DefiniteIntegral
expect: text "9"

```csharp
Console.WriteLine(Expression.Pow(x, 2).IntegrateStrict("x"));
Expression.Pow(x, 2).DefiniteIntegral("x", 0, 3)
```
