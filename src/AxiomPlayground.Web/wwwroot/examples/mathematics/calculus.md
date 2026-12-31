# Calculus
Derivatives, integrals, limits, series and sums, with worked steps.

## Derivative of a product
Product rule, chain rule, then simplification.
level: first
kinds: steps
tags: derivative, product rule
expect: math "right) = \cos x \cdot e^{x} - e^{x} \cdot \sin x"

```ask
derivative of e^x cos x
```

## Chain rule twice
A nested composition.
level: further
kinds: steps
tags: derivative, chain rule
expect: math "os\left(e^{x^{2}}\right) \cdot e^{x^{2}} \cdot x"

```ask
derivative of sin(e^(x^2))
```

## A definite integral
Bounds with exact constants.
level: first
kinds: steps
tags: integral, area
expect: math "\int_{0}^{\pi} \sin x\,dx = 2"

```ask
integrate sin x from 0 to pi
```

## An integral by parts
The antiderivative with the rule that produced each step.
level: further
kinds: steps
tags: integral, integration by parts
expect: math "2 \cdot \left(x \cdot \sin x + \cos x\right) + C"

```ask
integrate x^2 sin x
```

## A famous limit
sin x / x tends to 1 at 0.
level: first
kinds: steps
tags: limit
expect: text "L'Hôpital's rule"

```ask
limit sin(x)/x as x -> 0
```

## Taylor degree
One knob adds terms to the Taylor polynomial of the sine: each one buys a longer stretch of agreement.
level: first
kinds: interactive plot
tags: taylor, series, approximation
expect: plot "sine and its Taylor polynomial"

```csharp
var degree = Knob("degree", 1, 15, 5, step: 1);
Live(degree, v =>
{
    var polynomial = Sin(x).Taylor(x, 0, v.Whole(degree));
    Console.WriteLine(polynomial);
    var value = Numeric(polynomial, x);
    double Near(double t) => Math.Abs(value(t)) < 2.5 ? value(t) : double.NaN;
    return LinePlot("sine and its Taylor polynomial", -8, 8, ("sin x", Math.Sin), ("polynomial", Near));
})
```

## Taylor series
e^x around 0 up to x^5.
level: first
kinds: steps
tags: taylor, series
expect: math "frac{1}{120} \cdot x^{5} + O\left((x)^{6}\right)"

```ask
taylor series of e^x at 0 to order 5
```

## Series of a composition
Exact coefficients of e^(sin x); the x^3 term vanishes.
level: further
kinds: steps
tags: taylor, series, composition
expect: math "\frac{1}{15} \cdot x^{5} + O\left((x)^{6}\right)"

```ask
taylor series of e^(sin x) at 0 to order 5
```

## Finite sum
The first ten squares, added exactly.
level: first
tags: sum
expect: text "Added exactly, term by term (10 terms)."

```ask
sum k^2 from k = 1 to 10
```

## Sum up to n
A closed form, checked against the terms.
level: further
tags: sum, closed form
expect: text "hm, binomial identities or creative telescoping."

```ask
sum k^2 from k = 1 to n
```

## A finite product
Multiplied exactly, factor by factor.
level: further
tags: product, closed form
expect: text "Multiplied exactly, factor by factor (9 factors)."

```ask
product (1 - 1/k^2) from k = 2 to 10
```

## Infinite series
The Basel problem: the sum of 1/n^2 is pi^2/6.
level: further
tags: series, infinite sum
expect: text "Absolutely convergent (limit comparison with a p-series)."

```ask
sum 1/n^2 from n = 1 to infinity
```

## Series with factorials
The sum of 2^n/n! is e^2.
level: further
tags: series, factorial
expect: text "Absolutely convergent (ratio test)."

```ask
sum 2^n/n! from n = 0 to infinity
```

## Divergent series
The harmonic series has no sum.
level: further
tags: series, convergence
expect: text "The series diverges (limit comparison with a p-series)."

```ask
sum 1/n from n = 1 to infinity
```

## Limit at infinity
The compound-interest limit gives e.
level: further
kinds: steps
tags: limit, infinity
expect: text "algebra of limits"

```ask
limit (1 + 1/x)^x as x -> infinity
```

## Limit from one side
1/x grows without bound from the right of 0.
level: first
kinds: steps
tags: limit, one-sided
expect: text "pole of a rational function"

```ask
limit 1/x as x -> 0 from the right
```

## Limit by repeated l'Hôpital
Three rounds of l'Hôpital's rule, shown step by step.
level: further
kinds: steps
tags: limit, hopital
expect: text "L'Hôpital's rule"

```ask
limit (tan x - sin x)/x^3 as x -> 0
```

## Two waves near zero
sin(ax)/sin(bx) near 0 is the ratio of the frequencies, as long as the lower wave is not flat.
level: further
tags: limit, letters, sine
library: Core.Expressions.Expression, Calculus.Limits, Calculus.ParameterCases-1
expect: console "(a / b) for b ≠ 0"

```csharp
var (a, b) = (Expression.Variable("a"), Expression.Variable("b"));
var answers = Limits.LimitCases(Sin(a * x) / Sin(b * x), x, 0);
foreach (var answer in answers) Console.WriteLine(answer);
```

## Which exponential wins
a^x against b^x for large x: three answers, each with its condition on a and b.
level: further
tags: limit, exponential, letters, cases
library: Core.Expressions.Expression, Calculus.Limits, Calculus.ParameterCases-1
expect: console "1 for a > 0, b > 0, a = b"

```csharp
var (a, b) = (Expression.Variable("a"), Expression.Variable("b"));
var answers = Limits.LimitAtInfinityCases(Pow(a, x) / Pow(b, x), x);
foreach (var answer in answers) Console.WriteLine(answer);
```

## A share that levels off
a^x/(1 + a^x) ends at 0, at one half or at 1, depending on a.
level: further
tags: limit, exponential, logistic, cases
library: Core.Expressions.Expression, Calculus.Limits, Calculus.ParameterCases-1
expect: console "1/2 for a > 0, a = 1"

```csharp
var a = Expression.Variable("a");
var answers = Limits.LimitAtInfinityCases(Pow(a, x) / (1 + Pow(a, x)), x);
foreach (var answer in answers) Console.WriteLine(answer);
```

## Every sign of two exponents
(x^a - 1)/(x^b + 1) for large x, with every combination of the signs of a and b.
level: advanced
tags: limit, powers, letters, cases
library: Core.Expressions.Expression, Calculus.Limits, Calculus.ParameterCases-1
expect: console "-1/2 for b = 0, a < 0"

```csharp
var (a, b) = (Expression.Variable("a"), Expression.Variable("b"));
var answers = Limits.LimitAtInfinityCases((Pow(x, a) - 1) / (Pow(x, b) + 1), x);
foreach (var answer in answers) Console.WriteLine(answer);
```

## Worked steps in C#
Steps.Capture records the derivation.
level: first
kinds: steps
tags: derivative, steps, csharp
library: Core.Expressions.Steps
expect: math "3 \cdot x^{2} \cdot \sin x + x^{3} \cdot \cos x"

```csharp
var s = Steps.Capture(() => (x * x * x * Sin(x)).Differentiate(x));
s
```

## Partial fractions
A rational function split into logarithms and an arctangent.
level: further
kinds: steps
tags: integral, partial fractions
expect: math "\arctan\left(\frac{2 x - 1}{\sqrt{3}}\right) + C"

```ask
integrate 1/(x^3 + 1)
```

## An integral over a box
Exact iterated integral, with a quasi-Monte Carlo check.
level: further
kinds: steps
tags: integral, multiple integral
expect: text "at randomly shifted Halton points (fixed seed)."

```ask
integrate x^2 y over [0,1] x [0,2]
```

## The Gaussian integral
An improper integral with an exact value.
level: advanced
kinds: steps
tags: integral, improper, gauss
expect: math "\approx 1.772453851"

```ask
integrate e^(-x^2) from -infinity to infinity
```

## A famous series value
The area under 1/(1 + x^2) over the whole line is pi.
level: further
kinds: steps
tags: integral, improper
expect: math "\approx 3.141592654"

```ask
integrate 1/(1 + x^2) from -infinity to infinity
```

## Factorials as integrals
The integral of x^3 e^(-x) over the half-line is 3! = 6.
level: advanced
kinds: steps
tags: integral, improper, gamma function
expect: math "\int_{0}^{\infty} x^{3} \cdot e^{-x}\,dx = 6"

```ask
integrate x^3 e^(-x) from 0 to infinity
```

## Dirichlet integral
sin x / x over the half-line, with an exact value.
level: advanced
kinds: steps
tags: integral, improper
expect: math "\approx 1.570796327"

```ask
integrate sin(x)/x from 0 to infinity
```

## A logarithm over the half-line
The integral of ln x / (1 + x^2) from 0 to infinity vanishes.
level: advanced
kinds: steps
tags: integral, improper, logarithm
expect: math "\int_{0}^{\infty} \frac{\ln x}{1 + x^{2}}\,dx = 0"

```ask
integrate ln(x)/(1 + x^2) from 0 to infinity
```

## A binomial sum
The sum of k binom(n,k) has a closed form.
level: further
tags: sum, binomial
expect: text "hm, binomial identities or creative telescoping."

```ask
sum k binom(n,k) from k = 0 to n
```

## An integral over a period
1/(2 + cos x) from 0 to 2 pi by residues on the unit circle: 2 pi / sqrt 3.
level: advanced
tags: integral, trigonometric
library: Calculus.ComplexAnalysis, Calculus.ComplexAnalysis+ResidueCalculus
expect: math "\frac{2 \cdot \sqrt{3} \cdot \pi}{3}"

```csharp
ComplexAnalysis.ResidueCalculus.PeriodicIntegral(1 / (2 + Cos(x)), x)
```

## Cauchy principal value
1/((x - 1)(x^2 + 1)) over the whole line: the pole at 1 cancels symmetrically and leaves -pi/2.
level: advanced
tags: integral, principal value, singularity
library: Calculus.ComplexAnalysis, Calculus.ComplexAnalysis+ResidueCalculus
expect: math "-\frac{1}{2} \cdot \pi"

```csharp
ComplexAnalysis.ResidueCalculus.CauchyPrincipalValue(1 / ((x - 1) * (x * x + 1)), x)
```

## A real integral by residues
1/(1 + x^4) over the whole line from the poles in the upper half-plane.
level: advanced
kinds: steps
tags: integral, residues, complex analysis
library: Core.Expressions.Steps, Calculus.ComplexAnalysis, Calculus.ComplexAnalysis+ResidueCalculus
expect: math "t \pi}{2} = \frac{1}{2} \cdot \sqrt{2} \cdot \pi"

```csharp
var solved = Steps.Capture(() => ComplexAnalysis.ResidueCalculus.RealIntegral(1 / (1 + Pow(x, 4)), x));
solved
```

## e hidden in a residue
e^(1/z)/(1 - z) has an essential singularity at 0; its residue is the sum 1 + 1/2! + 1/3! + ... = e - 1.
level: advanced
tags: residue, essential singularity, complex analysis
library: Calculus.ComplexAnalysis, Calculus.ComplexAnalysis+ResidueCalculus
expect: math "e - 1"

```csharp
ComplexAnalysis.ResidueCalculus.ResidueAt(Exp(1 / z) / (1 - z), z, 0)
```

## The residue of cos(z/(z - 1))
With z/(z - 1) = 1 + 1/(z - 1) the addition theorem leaves -sin 1.
level: advanced
tags: residue, trigonometric, complex analysis
library: Calculus.ComplexAnalysis, Calculus.ComplexAnalysis+ResidueCalculus
expect: math "-\sin 1"

```csharp
ComplexAnalysis.ResidueCalculus.ResidueAt(Cos(z / (z - 1)), z, 1)
```

## Risch algorithm
An exponential integrand decided by the Risch algorithm: e^x - ln(e^x + 1).
level: advanced
kinds: steps
tags: integral, risch, algorithm
expect: math "{x} - \ln\left(\left|e^{x} + 1\right|\right) + C"

```ask
integrate e^(2x)/(e^x + 1)
```

## Proven non-elementary
The Risch algorithm proves that e^(x^2) has no elementary antiderivative.
level: advanced
kinds: steps proof
tags: integral, elementary, proof
expect: text "and trigonometric functions has this derivative."

```ask
integrate e^(x^2)
```

## A square root of a cubic
An integral of elliptic type that turns out to be elementary.
level: advanced
kinds: steps
tags: integral, algebraic function, square root
expect: math "x^{3} + 1}}\,dx = \frac{\sqrt{x^{3} + 1}}{x} + C"

```ask
integrate (x^3 - 2)/(2x^2 sqrt(x^3 + 1))
```

## An antiderivative with one logarithm
1/(x sqrt(x^3 + 1)) integrates to a single logarithm.
level: advanced
kinds: steps
tags: integral, algebraic function, logarithm
expect: math "1} - 1}{\sqrt{x^{3} + 1} + 1}\right|\right) + C"

```ask
integrate 1/(x sqrt(x^3 + 1))
```

## Sum over the roots of a quintic
x^5 - x + 1 has no roots in radicals; the antiderivative sums over them.
level: advanced
kinds: steps
tags: integral, rational function, roots
expect: math "}{5 \cdot \alpha^{4} - 1} + C"

```ask
integrate 1/(x^5 - x + 1)
```

## A power series with a letter
The sum of x^n/(3n + 1) in closed form, with the condition on x.
level: advanced
tags: power series, sum
library: Calculus.SeriesAnalysis
expect: math "}{2} \cdot \sqrt[3]{x} + 1}\right)}{\sqrt[3]{x}}"

```csharp
var sum = SeriesAnalysis.SumCases(Pow(x, n) / (3 * n + 1), n, 0)!;
foreach (var condition in sum.Requirements) Console.WriteLine($"condition: {condition}");
sum.Value
```

## Product of cosines
cos(x/2) cos(x/4) cos(x/8) ... telescopes to sin(x)/x, with the conditions on x.
level: further
tags: product, infinite product
library: Core.Expressions.Expression, Combinatorics.InfiniteProducts
expect: math "\frac{\sin x}{x}"

```csharp
var k = Expression.Variable("k");
var product = InfiniteProducts.Evaluate(Cos(x / Pow(2, k)), k, 1)!;
foreach (var condition in product.Requirements) Console.WriteLine($"condition: {condition}");
product.Value
```

## A recurrence for a binomial sum
Creative telescoping: the Franel numbers satisfy a recurrence of order two.
level: advanced
tags: recurrence, binomial, sum
expect: text "er all integers k, with 1/m! = 0 for negative m."

```ask
recurrence binom(n,k)^3
```

## An elliptic integral
The Legendre form: the integral of 1/sqrt((1 - x^2)(1 - k^2 x^2)) is F(arcsin x, k); 1/sqrt(1 - x^4) reduces to F as well.
level: advanced
tags: integral, elliptic, special functions
library: Core.Expressions.Expression
expect: math "F\left(\arcsin x, k\right)"

```csharp
var k = Expression.Variable("k");
Console.WriteLine("1/sqrt(1 - x^4): " + (1 / Sqrt(1 - x * x * x * x)).Integrate(x));
(1 / Sqrt((1 - x * x) * (1 - k * k * x * x))).Integrate(x)
```

## Fourier transform with a double pole
1/(1 + t^2)^2 gives (pi/2)(1 + |w|) e^(-|w|); 1/t^2 has the Hadamard finite part -pi |w|.
level: advanced
tags: fourier transform, integral
library: Core.Expressions.Expression, Calculus.Transforms, Calculus.Transforms+Fourier
expect: math "i \cdot \left|w\right| \cdot e^{-\left|w\right|}"

```csharp
var w = Expression.Variable("w");
Console.WriteLine("1/t^2: " + Transforms.Fourier.Transform(1 / (t * t), t, w));
Transforms.Fourier.Transform(1 / Pow(1 + t * t, 2), t, w)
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

## From secant to tangent
The difference quotient, computed exactly, closes in on the derivative as the step h shrinks.
level: first
kinds: interactive plot
tags: derivative, limit, secant, tangent, difference quotient
library: Core.NumberSystems.Rational
expect: panel "h, x0"

```csharp
var step = Knob("h", 0.01, 2, 1, log: true, step: 0.01);
var place = Knob("x0", -2, 2, 0.5, step: 0.1);
Rational F(Rational a) => a * a * a / 3 - a;
Live([step, place], v =>
{
    var (h, a) = (v.Exact(step), v.Exact(place));
    var quotient = (F(a + h) - F(a)) / h;
    var slope = a * a - 1;
    Console.WriteLine($"difference quotient {quotient}, derivative {slope}, off by {quotient - slope}");
    double Line(Rational m, double s) => F(a).ToDouble() + m.ToDouble() * (s - a.ToDouble());
    return LinePlot("x^3/3 - x with secant and tangent", -3, 3, ("curve", s => s * s * s / 3 - s),
        ("secant", s => Line(quotient, s)), ("tangent", s => Line(slope, s)));
})
```

## Riemann sums
Bars under x squared add up to an exact fraction that approaches the area 8/3.
level: first
kinds: interactive plot
tags: integral, Riemann sum, area, limit
library: Core.NumberSystems.Rational
expect: panel "n, height at"

```csharp
var bars = Knob("n", 1, 100, 8, step: 1);
var side = Choice("height at", "left", "middle", "right");
Live([bars, side], v =>
{
    var n = v.Whole(bars);
    var shift = v.Option(side) switch { "left" => Rational.Zero, "middle" => 1.Over(2), _ => Rational.One };
    var width = 2.Over(n);
    var sum = Enumerable.Range(0, n).Aggregate(Rational.Zero, (total, i) => total + width * (i + shift) * width * (i + shift) * width);
    Console.WriteLine($"sum {sum}, area 8/3, off by {sum - 8.Over(3)}");
    return LinePlot("x squared and the bars from 0 to 2", 0, 2, ("x squared", s => s * s), ("bars", s =>
    {
        var height = (Math.Min((int)(s * n / 2), n - 1) + shift.ToDouble()) * 2 / n;
        return height * height;
    }));
})
```

## Where may the pole lie?
An integral with a letter for the pole says for which values its formula holds.
level: further
kinds: interactive plot
tags: definite integral, pole, condition, logarithm
library: Calculus.DefiniteIntegral, Core.Expressions.Var
expect: panel "from, to"

```csharp
var lowerEnd = Knob("from", -2, 0, 0, step: 1);
var upperEnd = Knob("to", 1, 4, 1, step: 1);
Live([lowerEnd, upperEnd], v =>
{
    var moving = Var.New();
    var singular = Var.New();
    int from = v.Whole(lowerEnd), to = v.Whole(upperEnd);
    var integral = new DefiniteIntegral(1 / (moving - singular), moving, from, to);
    Console.WriteLine($"value: {integral.Compute()}");
    Console.WriteLine($"needed: {integral.Continuity().Requirements[0].Condition}");
    return LinePlot("integral over position of the pole", from - 2, to + 2,
        ("integral", p => p > from && p < to ? double.NaN : Math.Log(Math.Abs(to - p)) - Math.Log(Math.Abs(from - p))));
})
```
