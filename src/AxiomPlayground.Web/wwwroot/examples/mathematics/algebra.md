# Algebra and equations
Exact arithmetic, polynomials, radicals and equations.

## Exact arithmetic
Rational numbers stay exact.
level: first
tags: fractions, rational numbers
expect: math "\approx 0.7833333333"

```ask
1/3 + 1/4 + 1/5
```

## Big exact numbers
Large integers and fractions without rounding.
level: first
tags: big integers, powers
expect: math "\approx 3.635586416 \times 10^{20}"

```ask
2^100 / 3^20
```

## Quadratic equation
Exact solutions with a numerical check.
level: first
kinds: steps
tags: equation, roots, polynomial
expect: text "Quadratic formula (exact)"

```ask
solve x^2 - 5x + 6 = 0
```

## Linear system
Two equations, two unknowns: x = 2, y = 1.
level: first
kinds: steps
tags: equations, system, unknowns
expect: text "Gaussian elimination"

```ask
solve x + y = 3, x - y = 1
```

## Factor a polynomial
Factorisation over the rationals.
level: first
tags: factorisation, polynomial
expect: math "right) \left(x + 1\right) \left(x^{2} + 1\right)"

```ask
factor x^4 - 1
```

## Expand a power
Binomial expansion.
level: first
tags: binomial, polynomial
expect: math "x^{5} + 5 x^{4} + 10 x^{3} + 10 x^{2} + 5 x + 1"

```ask
expand (x + 1)^5
```

## A trigonometric identity
cos^4 x - sin^4 x collapses to a double angle.
level: further
kinds: steps
tags: trigonometry, identity, simplify
expect: math "- \left(\sin x\right)^{4} = \cos\left(2 x\right)"

```ask
simplify cos(x)^4 - sin(x)^4
```

## Triple angle
sin 3x as a polynomial in sin x and cos x.
level: further
tags: trigonometry, identity
expect: math "ight)^{2} \cdot \sin x - \left(\sin x\right)^{3}"

```ask
expand sin(3x)
```

## Irrational roots
Square roots stay exact.
level: first
kinds: steps
tags: equation, square root
expect: text "Quadratic formula (exact)"

```ask
solve x^2 - 2x - 1 = 0
```

## Cubic with three roots
One root is found among the rational candidates, the other two from the quadratic that is left.
level: further
kinds: steps
tags: equation, cubic, roots
expect: text "Cubic formula (exact)"

```ask
solve x^3 - 6x^2 + 11x - 6 = 0
```

## Denesting a radical
sqrt(5 + 2 sqrt 6) simplifies to sqrt 3 + sqrt 2.
level: advanced
kinds: steps
tags: radicals, simplify
expect: math "\approx 3.14626437"

```ask
simplify sqrt(5 + 2 sqrt(6))
```

## Power to multiple angles
sin^4 x as a sum of cosines of multiple angles.
level: further
tags: trigonometry, power reduction
expect: math "c{1}{8} \cdot \cos\left(4 x\right) + \frac{3}{8}"

```ask
reduce sin(x)^4
```

## Build an expression in C#
Operators on expressions, typeset result.
level: first
tags: expression, csharp
expect: math "2 \cdot x \cdot \sin x + x^{2} \cdot \cos x"

```csharp
var f = x * x * Sin(x);
f.Differentiate(x)
```

## Read plain math text
The function P reads plain math text with the formula-line parser and returns the expression.
level: first
tags: parse, text input
expect: math "\frac{1}{2} \cdot e^{x} \cdot \left(\cos x + \sin x\right)"

```csharp
var g = P("e^x cos x");
g.Integrate(x)
```

## Solve and print
Console output appears below the cell.
level: first
tags: equation, csharp
library: Core.Solving.EquationSolver
expect: math "1,\quad 3,\quad 2"

```csharp
var r = new EquationSolver().Solve(x * x * x - 6 * x * x + 11 * x - 6, x);
foreach (var s in r.Solutions) Console.WriteLine($"x = {s}");
r
```

## Units in an equation
Solve v t = s for t with v and s in different units; the unit of t follows.
level: further
tags: units, quantities, equation
library: Core.Expressions.SymbolScope, Core.Solving.Solver
expect: math "1800\,\text{s}"

```csharp
var scope = new SymbolScope();
scope.Variable(out var s); scope.Variable(out var v); scope.Variable(out var time);
var r = Solver.Solve(v * time - s, time, v.Is(72.KilometersPerHour()), s.Is(36.Kilometers()));
r[time]
```

## LaTeX, Typst and MathML
One expression in three notations.
level: first
tags: export, typesetting
expect: math "\frac{\sqrt{x + 1}}{2 x} + \sin\left(x^{2}\right)"

```csharp
var f = Sqrt(x + 1) / (2 * x) + Sin(Pow(x, 2));
Console.WriteLine("LaTeX:  " + f.ToLatex());
Console.WriteLine("Typst:  " + f.ToTypst());
Console.WriteLine("MathML: " + f.ToMathMl());
f
```

## Cyclotomic factors
x^12 - 1 splits into six irreducible factors.
level: further
tags: factorisation, polynomial
expect: math "2} + x + 1\right) \left(x^{4} - x^{2} + 1\right)"

```ask
factor x^12 - 1
```

## Sophie Germain identity
x^4 + 4 has no rational roots but still splits over the rationals.
level: further
tags: factorisation, identity
expect: math "2} - 2 x + 2\right) \left(x^{2} + 2 x + 2\right)"

```ask
factor x^4 + 4
```

## A cubic with trigonometric roots
x^3 - 3x + 1 has three real roots, 2 cos(2 pi/9) and its companions.
level: advanced
kinds: steps
tags: equation, cubic, trigonometry
expect: text "Cubic formula (exact)"

```ask
solve x^3 - 3x + 1 = 0
```

## Certified roots
All real roots of e^x = 3x, with a proof that there are no others; ln x = x has none.
level: advanced
kinds: proof
tags: roots, numerical, interval
library: Core.Solving.CertifiedRoots
expect: text "{≈ 0.6190612867359451, ≈ 1.5121345516578424}"

```csharp
Console.WriteLine("ln x = x: " + CertifiedRoots.Find(Ln(x) - x, x));
CertifiedRoots.Find(Exp(x) - 3 * x, x)
```

## A logarithm to base two
An equation with a quotient inside the logarithm, solved exactly.
level: further
tags: equation, logarithm, domain
library: Core.Expressions.Expression, Core.Expressions.Fn
expect: text "1/2"

```csharp
Fn.Log((1 - x) / x, 2).Solve(x)
```

## The root that is not one
Combining two logarithms gives a second candidate outside their domain, and the solver discards it.
level: further
kinds: interactive
tags: equation, logarithm, extraneous solution, domain
library: Core.Expressions.Expression, Core.Expressions.Fn
expect: panel "n"

```csharp
var rhs = Knob("n", 1, 6, 3, step: 1);
Live(rhs, v =>
{
    var f = Fn.Log(x, 2) + Fn.Log(x - 2, 2) - v.Whole(rhs);
    var solved = f.Solve(x);
    Console.WriteLine($"x = {string.Join(", ", solved.Solutions)}");
    Console.WriteLine(string.Join("\n", solved.TransformationSteps));
    var end = 1.5 * solved.Solutions[0].Evaluate(30).ToDouble();
    return LinePlot("log2 x + log2(x - 2) - n", 2.01, end, ("left side", Numeric(f, x)), ("zero", _ => 0));
})
```

## True for every positive x
ln(x^2) equals 2 ln x wherever both sides exist, and the answer lists that condition.
level: further
tags: equation, logarithm, identity, domain
library: Core.Expressions.Expression
expect: console "Identity"

```csharp
var all = (Ln(x * x) - 2 * Ln(x)).Solve(x);
Console.WriteLine(all.Method);
Console.WriteLine(all.TransformationSteps[^1]);
```

## Logarithms that cancel
ln 6 - ln 2 - ln 3 is not merely close to zero: Simplify proves it.
level: further
tags: logarithm, simplify, exact zero test
library: Core.Expressions.Expression
expect: math "0"

```csharp
(Ln(6) - Ln(2) - Ln(3)).Simplify()
```

## A shorter sum of logarithms
ln 8 + ln 3 - 3 ln 2 is rewritten because the result is shorter.
level: further
tags: logarithm, simplify
library: Core.Expressions.Expression
expect: math "\ln 3"

```csharp
(Ln(8) + Ln(3) - 3 * Ln(2)).Simplify()
```
