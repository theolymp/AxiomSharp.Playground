# Linear algebra
Matrices, eigenvalues and factorisations with exact entries.

## Matrix
Determinant, inverse, eigenvalues, rank and more at once.
level: first
tags: matrix
expect: math "A^{T} = \begin{pmatrix} 2 & 1 \\ 1 & 2 \end{pmatrix}"

```ask
[[2, 1], [1, 2]]
```

## Determinant
det of a 2x2 matrix: 1*4 - 2*3 = -2.
level: first
tags: matrix, determinant
expect: math "A^{T} = \begin{pmatrix} 1 & 3 \\ 2 & 4 \end{pmatrix}"

```ask
det [[1, 2], [3, 4]]
```

## Inverse matrix
The inverse of [[1, 2], [3, 4]] with its steps.
level: first
kinds: steps
tags: matrix, inverse
expect: math "A^{T} = \begin{pmatrix} 1 & 3 \\ 2 & 4 \end{pmatrix}"

```ask
inverse [[1, 2], [3, 4]]
```

## Matrix arithmetic
Products, powers and inverses of matrix literals.
level: first
kinds: steps
tags: matrix, arithmetic
expect: math "pmatrix} = \begin{pmatrix} -1 \\ 3 \end{pmatrix}"

```ask
inverse([[2, 1], [1, 1]]) * [[1], [2]]
```

## Singular matrix
Rank 2 of 3, no inverse.
level: further
tags: matrix, rank, kernel
expect: math "& 4 & 7 \\ 2 & 5 & 8 \\ 3 & 6 & 9 \end{pmatrix}"

```ask
rank [[1, 2, 3], [4, 5, 6], [7, 8, 9]]
```

## Eigenvalues
The characteristic polynomial (2 - l)^2 - 1 has the roots 1 and 3.
level: first
tags: matrix, eigenvalues
expect: math "A^{T} = \begin{pmatrix} 2 & 1 \\ 1 & 2 \end{pmatrix}"

```ask
eigenvalues [[2, 1], [1, 2]]
```

## Irrational eigenvalues
The Fibonacci matrix: (1 - sqrt 5)/2 and (1 + sqrt 5)/2, exactly.
level: further
tags: matrix, eigenvalues, irrational
expect: math "A^{T} = \begin{pmatrix} 1 & 1 \\ 1 & 0 \end{pmatrix}"

```ask
eigenvalues [[1, 1], [1, 0]]
```

## Golden ratio as an eigenvalue
The Fibonacci matrix has the eigenvalues (1 ± √5)/2, exactly.
level: further
tags: matrix, eigenvalues, golden ratio
library: LinearAlgebra.Matrix, Core.Expressions.Expression, LinearAlgebra.Decompositions
expect: math "1}{2} \cdot \sqrt{5} + \frac{1}{2} \end{pmatrix}"

```csharp
var m = new Matrix(new Expression[,] { { 1, 1 }, { 1, 0 } });
Decompositions.Eigenvalues(m).Eigenvalues
```

## Complex eigenvalues
A rotation by a right angle has the eigenvalues i and -i.
level: further
tags: matrix, eigenvalues, complex numbers
expect: math "A^{T} = \begin{pmatrix} 0 & 1 \\ -1 & 0 \end{pmatrix}"

```ask
eigenvalues [[0, -1], [1, 0]]
```

## Exact Cholesky factor
A = L L^T for a symmetric positive definite matrix, without rounding.
level: further
tags: matrix, factorisation, cholesky
library: LinearAlgebra.Matrix, Core.Expressions.Expression, LinearAlgebra.Decompositions
expect: math "& 0 & 0 \\ 1 & 2 & 0 \\ 1 & 1 & 2 \end{pmatrix}"

```csharp
var a = new Matrix(new Expression[,] { { 4, 2, 2 }, { 2, 5, 3 }, { 2, 3, 6 } });
Decompositions.Cholesky(a)
```

## Symbolic eigenvalues
A tridiagonal matrix with a parameter: the eigenvalues are a and a ± sqrt 2.
level: advanced
tags: matrix, eigenvalues, symbolic
library: Core.Expressions.Expression, LinearAlgebra.Matrix, LinearAlgebra.Decompositions
expect: math "a \\ a - \sqrt{2} \\ a + \sqrt{2} \end{pmatrix}"

```csharp
var a = Expression.Variable("a");
var m = new Matrix(new Expression[,] { { a, 1, 0 }, { 1, a, 1 }, { 0, 1, a } });
Decompositions.Eigenvalues(m).Eigenvalues
```

## Symbolic eigenvalues, 4x4
A tridiagonal 4x4 with a parameter: the eigenvalues are a ± (1 ± sqrt 5)/2.
level: advanced
tags: matrix, eigenvalues, symbolic
library: Core.Expressions.Expression, LinearAlgebra.Matrix, LinearAlgebra.Decompositions
expect: math "1}{2} \cdot \sqrt{5} + \frac{1}{2} \end{pmatrix}"

```csharp
var a = Expression.Variable("a");
var m = new Matrix(new Expression[,] { { a, 1, 0, 0 }, { 1, a, 1, 0 }, { 0, 1, a, 1 }, { 0, 0, 1, a } });
Decompositions.Eigenvalues(m).Eigenvalues
```

## Exact singular values
The singular value decomposition of a rational matrix: 3 sqrt 5 and sqrt 5, without rounding.
level: advanced
tags: matrix, singular value decomposition
library: LinearAlgebra.Matrix, Core.NumberSystems.Rational
expect: math "\cdot \sqrt{5} & 0 \\ 0 & \sqrt{5} \end{pmatrix}"

```csharp
Matrix<Rational> a = [[3, 0], [4, 5]];
var (u, sigma, v) = a.SVD()!;
Console.WriteLine($"U = {u}");
Console.WriteLine($"V = {v}");
sigma
```

## Jordan normal form
A matrix with the triple eigenvalue 2 and only two eigenvectors.
level: advanced
tags: matrix, jordan form
library: LinearAlgebra.Spectral, LinearAlgebra.Matrix, Core.Expressions.Expression
expect: math "& 1 & 0 \\ 0 & 2 & 0 \\ 0 & 0 & 2 \end{pmatrix}"

```csharp
var j = Spectral.Jordan(new Matrix(new Expression[,] { { 3, 1, 0 }, { -1, 1, 0 }, { 1, 1, 2 } }));
foreach (var block in j.Blocks) Console.WriteLine($"eigenvalue {block.Exact}, block size {block.Size}");
j.J
```

## The matrix that ruins floating point
The Hilbert matrix is notorious for rounding errors; with fractions its inverse is exact.
level: further
kinds: plot
tags: Hilbert matrix, conditioning, inverse, exact
library: LinearAlgebra.Matrix, Core.NumberSystems.Rational
expect: console "last entry for size 6: 698544"

```csharp
var bars = new List<(double, double)>();
for (int k = 2; k <= 9; k++)
{
    var h = Matrix<Rational>.FromFunction(k, k, (i, j) => (Rational)1 / (i + j + 1));
    var inverse = h.Inverse();
    if (h * inverse != Matrix<Rational>.Identity(k)) Console.WriteLine("not the identity");
    var last = inverse[k - 1, k - 1];
    Console.WriteLine($"last entry for size {k}: {last}");
    bars.Add((k, Math.Log10(last.ToDouble())));
}
StemPlot("digits of the last entry of the inverse, over the size", ("digits", bars.ToArray()))
```
