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
expect: text "Rational roots (exact)"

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
var rhs = Number("n", 1, 6, 3, step: 1);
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
Console.WriteLine(all.Description);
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

## Which number has this logarithm
Ask which number has a given logarithm, to base 2 or base 10.
level: first
kinds: interactive plot
tags: logarithm, inverse, base
library: Core.Expressions.Expression, Core.Expressions.Fn
expect: panel "base, logarithm"

```csharp
var number = Choice("base", "2", "10");
var side = Knob("logarithm", -3, 6, 3, step: 1);
Live([number, side], v =>
{
    var ten = v.Option(number) == "10";
    var f = (ten ? Fn.Log10(x) : Fn.Log2(x)) - v.Whole(side);
    var solved = f.Solve(x);
    Console.WriteLine($"x = {solved.Solutions[0]}");
    double end = 2 * solved.Solutions[0].Evaluate(30).ToDouble();
    return LinePlot("log x minus the chosen value", end / 100, end, ("difference", Numeric(f, x)), ("zero", _ => 0));
})
```

## A logarithm meets a line
Where does a logarithm meet the line c - x? The Lambert W function gives the exact answer.
level: advanced
kinds: interactive plot
tags: logarithm, Lambert W, line
library: Core.Expressions.Expression, Core.Expressions.Fn
expect: panel "base, c"

```csharp
var number = Choice("base", "2", "e");
var side = Knob("c", 1, 8, 3, step: 1);
Live([number, side], v =>
{
    var log = v.Option(number) == "e" ? Fn.Ln(x) : Fn.Log2(x);
    var f = log + x - v.Whole(side);
    var root = f.Solve(x).Solutions[0];
    Console.WriteLine($"x = {root}");
    Console.WriteLine($"about {root.Evaluate(30).ToDouble():F6}");
    return LinePlot("logarithm and c - x", 0.1, v[side] + 1, ("logarithm", Numeric(log, x)), ("line", s => v[side] - s));
})
```

## A quadratic in the logarithm
A quadratic whose unknown is the binary logarithm of x, so each root gives a power of two.
level: further
kinds: interactive plot
tags: logarithm, quadratic, substitution
library: Core.Expressions.Expression, Core.Expressions.Fn
expect: panel "first log, second log"

```csharp
var first = Knob("first log", -3, 4, 1, step: 1);
var second = Knob("second log", -3, 4, 2, step: 1);
Live([first, second], v =>
{
    var (m, n) = (v.Whole(first), v.Whole(second));
    var l = Fn.Log2(x);
    var f = l * l - (m + n) * l + m * n;
    var roots = f.Solve(x).Solutions.OrderBy(r => r.Evaluate(30).ToDouble()).ToArray();
    Console.WriteLine($"x = {string.Join(", ", roots.Select(r => r.ToString()))}");
    double end = 1.3 * Math.Pow(2, Math.Max(m, n));
    return LinePlot("the quadratic of log2 x", Math.Pow(2, Math.Min(m, n)) / 2, end, ("quadratic", Numeric(f, x)), ("zero", _ => 0));
})
```

## A logarithmic inequality
Which numbers have a logarithm below a bound? Only positive ones can.
level: further
kinds: interactive plot
tags: inequality, logarithm, domain
library: Core.Expressions.Expression, Core.Expressions.Fn, Core.Solving.InequalitySolver, Core.Solving.InequalityKind
expect: panel "base, bound"

```csharp
var number = Choice("base", "10", "2");
var bound = Knob("bound", -2, 4, 2, step: 1);
Live([number, bound], v =>
{
    var log = v.Option(number) == "10" ? Fn.Log10(x) : Fn.Log2(x);
    var set = InequalitySolver.Solve(log, InequalityKind.Less, v.Whole(bound), x).Solution;
    Console.WriteLine($"log x < {v.Whole(bound)} for x in {set}");
    double end = 1.5 * Math.Pow(v.Option(number) == "10" ? 10 : 2, v[bound]);
    return LinePlot("logarithm and bound", end / 200, end, ("logarithm", Numeric(log, x)), ("bound", _ => v[bound]));
})
```

## A term that is not nothing
ln x - ln x is zero only where ln x exists, so a negative root is dropped.
level: further
kinds: interactive plot
tags: logarithm, domain, extraneous solution
library: Core.Expressions.Expression, Core.Expressions.Fn
expect: panel "root, other root"

```csharp
var left = Knob("root", -5, -1, -3, step: 1);
var right = Knob("other root", 1, 5, 1, step: 1);
Live([left, right], v =>
{
    var f = (x - v.Whole(left)) * (x - v.Whole(right)) + Fn.Ln(x) - Fn.Ln(x);
    var solved = f.Solve(x);
    Console.WriteLine($"x = {string.Join(", ", solved.Solutions)}");
    Console.WriteLine(string.Join("\n", solved.TransformationSteps));
    return LinePlot("the quadratic where the logarithm exists (x > 0)", 0.01, 6, ("f", s => (s - v[left]) * (s - v[right])));
})
```

## Two equations with logarithms
Two numbers a fixed distance apart whose binary logarithms add to a given value.
level: advanced
kinds: interactive plot
tags: system, logarithm, substitution
library: Core.Expressions.Expression, Core.Expressions.Fn, Core.Solving.EquationSolver, Core.Expressions.VariableList
expect: panel "sum of logs, x - y"

```csharp
var sum = Knob("sum of logs", 1, 6, 3, step: 1);
var gap = Knob("x - y", 0, 6, 2, step: 1);
Live([sum, gap], v =>
{
    var equations = new Expression[] { Fn.Log2(x) + Fn.Log2(y) - v.Whole(sum), x - y - v.Whole(gap) };
    var solved = new EquationSolver().SolveSystem(equations, VariableList.Of(x, y));
    var (first, second) = (solved.Solutions[0], solved.Solutions[1]);
    Console.WriteLine($"x = {first}, y = {second}");
    return LinePlot("both equations as curves, y over x", 1, 10, ("sum of logarithms", s => Math.Pow(2, v[sum]) / s), ("difference", s => s - v[gap]));
})
```

## A cusp without its parameter
Eliminating the parameter leaves one equation in x and y that every point of the path satisfies, the sharp tip included.
level: advanced
kinds: interactive plot
tags: elimination, groebner basis, implicit curve, cusp, parametric
library: AlgebraicStructures.PolynomialIdeal, Core.Algebra.MultivariatePolynomialRing, Core.Expressions.Expression
expect: panel "exponent"

```csharp
var exponent = Knob("exponent", 3, 9, 3, step: 2);
Live(exponent, v =>
{
    // the path x = t^2, y = t^n
    var ring = new MultivariatePolynomialRing(t, x, y);
    var path = new PolynomialIdeal(ring.FromExpression(x - t * t), ring.FromExpression(y - Expression.Pow(t, v.Whole(exponent))));
    Console.WriteLine($"0 = {path.Eliminate(t).GroebnerBasis[0]}");
    double half = v[exponent] / 2;
    return LinePlot("y over x", 0, 1.5, ("t > 0", u => Math.Pow(u, half)), ("t < 0", u => -Math.Pow(u, half)));
})
```

## Every place where a sine reaches a level
The solutions come as families with a whole number k; here they are, marked on the wave.
level: further
kinds: interactive plot
tags: trigonometric equation, solution families, periodic, sine
library: Core.Expressions.Expression, Core.Expressions.Fn, Core.Expressions.Var, Core.NumberSystems.Rational
expect: panel "level, waves"

```csharp
var level = Knob("level", -10, 10, 5, unit: "tenths", step: 1);
var waves = Knob("waves", 1, 4, 2, step: 1);
var x = Var.New();

Live([level, waves], v =>
{
    var height = new Rational(v.Whole(level), 10);
    var n = v.Whole(waves);
    var solved = (Fn.Sin(n * x) - height).Solve(x);
    foreach (var family in solved.Solutions)
        Console.WriteLine($"x = {family}");

    var shapes = new List<SceneShape>
    {
        Path([(0, 0), (2 * Math.PI, 0)], pale: true),
        Path([(0, height.ToDouble()), (2 * Math.PI, height.ToDouble())], Ink.Blue, pale: true),
        Path([.. Enumerable.Range(0, 161).Select(i => (ScenePoint)(i * Math.PI / 80, Math.Sin(n * i * Math.PI / 80)))]),
    };
    var hits = 0;
    foreach (var family in solved.Solutions)
        for (var k = -1; k <= n; k++)
        {
            var at = family.GetVariables().Count == 0 ? family.Evaluate().ToDouble()
                : family.Evaluate((family.GetVariables().First(), k)).ToDouble();
            if (at < 0 || at > 2 * Math.PI) continue;
            shapes.Add(Mass((at, height.ToDouble()), 0.09, Ink.Orange));
            hits++;
        }
    Console.WriteLine($"{hits} marks between 0 and 2 pi");
    return Scene([.. shapes], title: $"sin({n}x) = {height}");
})
```

## When is the harbour deep enough
The water level rises and falls every twelve hours; the inequality has one answer that repeats for ever, and a window cuts it down.
level: further
kinds: interactive plot
tags: periodic inequality, tide, sine, intervals
library: Core.Solving.PeriodicIntervalSet, Core.Solving.RealInterval, Core.Expressions.Expression, Core.Expressions.Fn, Core.Expressions.Var, Core.NumberSystems.Rational
expect: panel "depth needed, hours shown"

```csharp
var depth = Knob("depth needed", 3.5, 6.5, 6, unit: "m", step: 0.5);
var shown = Knob("hours shown", 12, 48, 24, unit: "h", step: 6);
var x = Var.New();

Live([depth, shown], v =>
{
    var needed = v.Exact(depth);                 // metres
    var end = v.Whole(shown);                    // hours
    var level = 5 + 2 * Fn.Sin(Expression.Pi * x / 6);
    var open = (level >= needed).Solve(x);
    Console.WriteLine($"open: {open}");
    var windows = open.Periodic!.Intersect(RealInterval.Closed(0, end));
    Console.WriteLine($"in the first {end} hours: {windows}");
    var water = Numeric(level, x);
    return LinePlot("water level in metres over the hours", 0, end, ("water", water), ("needed", _ => needed.ToDouble()));
})
```

## Two signals at once
Each condition alone repeats; where both hold, where one holds and where none holds repeat too, and stay exact.
level: further
kinds: interactive plot
tags: periodic sets, intersection, union, complement, trigonometry
library: Core.Solving.PeriodicIntervalSet, Core.Solving.RealInterval, Core.Expressions.Fn, Core.Expressions.Var, Core.Expressions.Expression, Core.NumberSystems.Rational
expect: panel "sine above, cosine above"

```csharp
var sine = Knob("sine above", -9, 9, 5, unit: "tenths", step: 1);
var cosine = Knob("cosine above", -9, 9, 0, unit: "tenths", step: 1);
var x = Var.New();

Live([sine, cosine], v =>
{
    var a = new Rational(v.Whole(sine), 10);
    var b = new Rational(v.Whole(cosine), 10);
    var first = (Fn.Sin(x) > a).Solve(x).Periodic!;
    var second = (Fn.Cos(2 * x) > b).Solve(x).Periodic!;
    var both = first.Intersect(second);
    var either = first.Union(second);
    Console.WriteLine($"both: {both}");
    Console.WriteLine($"at least one: {either}");
    Console.WriteLine($"neither: {either.Complement()}");

    // one period of cells, repeated over two turns; doubles are enough for the drawing
    IEnumerable<SceneShape> Bars(PeriodicIntervalSet set, double row, Ink ink)
    {
        var period = set.Period.EvaluateDouble();
        var cells = set.Cells.Intervals.Where(i => !i.IsPoint)
            .Select(i => (From: i.Lower!.EvaluateDouble(), To: i.Upper!.EvaluateDouble())).ToArray();
        return from k in Enumerable.Range(-1, 7)
               from cell in cells
               let shift = k * period
               let start = Math.Max(cell.From + shift, 0)
               let end = Math.Min(cell.To + shift, 4 * Math.PI)
               where end - start > 1e-9
               select Path([(start, row), (end, row)], ink);
    }
    SceneShape[] shapes =
    [
        .. Bars(first, 2.4, Ink.Blue), .. Bars(second, 1.2, Ink.Orange), .. Bars(both, 0, Ink.Plain),
        Note((2 * Math.PI, 2.9), "sine", Ink.Blue), Note((2 * Math.PI, 1.7), "cosine of 2x", Ink.Orange), Note((2 * Math.PI, 0.5), "both"),
        Path([(0, -0.5), (4 * Math.PI, -0.5)], pale: true), Note((0, -1.1), "0"), Note((4 * Math.PI, -1.1), "4 pi"),
    ];
    return Scene([.. shapes], title: "where each condition holds");
})
```

## Where a secant exceeds a level
The secant has poles: the solution is a family of arcs that stop exactly there.
level: further
kinds: interactive plot
tags: periodic inequality, secant, poles, intervals
library: Core.Solving.PeriodicIntervalSet, Core.Solving.RealInterval, Core.Expressions.Fn, Core.Expressions.Var, Core.NumberSystems.Rational
expect: panel "level, turns shown"

```csharp
var level = Knob("level", -4, 4, 2, step: 0.5);
var turns = Knob("turns shown", 1, 3, 2, step: 1);
var x = Var.New();

Live([level, turns], v =>
{
    var height = v.Exact(level);
    var above = (Fn.Sec(x) > height).Solve(x);
    Console.WriteLine($"sec x > {height} for x in {above}");

    var set = above.Periodic!;
    var period = set.Period.EvaluateDouble();
    var end = 2 * Math.PI * v.Whole(turns);
    ScenePoint At(double t, double y) => (300 * t / end, 20 * y);
    var cells = set.Cells.Intervals.Where(i => !i.IsPoint).Select(i => (From: i.Lower!.EvaluateDouble(), To: i.Upper!.EvaluateDouble())).ToArray();
    // one branch between two poles, cut off where it leaves the window
    IEnumerable<SceneShape> Secant() =>
        from k in Enumerable.Range(0, 2 * v.Whole(turns) + 1)
        let points = Enumerable.Range(0, 81).Select(j => Math.PI * (k - 0.5) + Math.PI * (j + 0.5) / 82)
            .Where(t => t >= 0 && t <= end && Math.Abs(1 / Math.Cos(t)) <= 5).Select(t => At(t, 1 / Math.Cos(t))).ToArray()
        where points.Length > 1
        select Path(points, Ink.Blue);
    IEnumerable<SceneShape> Solutions() =>
        from k in Enumerable.Range(-1, v.Whole(turns) + 2)
        from cell in cells
        let start = Math.Max(cell.From + k * period, 0)
        let stop = Math.Min(cell.To + k * period, end)
        where stop - start > 1e-9
        select Path([At(start, -6), At(stop, -6)], Ink.Orange);
    SceneShape[] shapes =
    [
        Path([At(0, 0), At(end, 0)], pale: true), Path([At(0, -5), At(0, 5)], pale: true), Path([At(0, v[level]), At(end, v[level])]),
        .. Secant(), .. Solutions(),
        Note(At(0.1 * end, -7), "solutions", Ink.Orange), Note(At(0.92 * end, -7), $"{2 * v.Whole(turns)} pi"),
    ];
    return Scene([.. shapes], title: "secant and the level");
})
```

## Waves that crowd towards zero
The zeros of sine and cosine of one over x come ever closer; three families with their own whole numbers list them all.
level: further
kinds: interactive plot
tags: periodic families, zeros, sine of one over x, whole numbers
library: Core.Expressions.Fn, Core.Expressions.Var, Core.Expressions.Expression
expect: panel "left end, right end"

```csharp
var left = Knob("left end", 2, 20, 6, step: 1);       // in hundredths
var right = Knob("right end", 30, 100, 50, step: 5);
var x = Var.New();
var zeros = (Fn.Sin(1 / x).EqualTo(0) | Fn.Cos(1 / x).EqualTo(0)).Solve(x);

Live([left, right], v =>
{
    double from = v.Whole(left) / 100.0, to = v.Whole(right) / 100.0;
    Console.WriteLine($"{zeros}");
    ScenePoint At(double t, double y) => (300 * (t - from) / (to - from), 60 * y);
    // even steps in 1/x, so that every wave gets the same number of points
    var wave = Enumerable.Range(0, 601).Select(j => 1 / (1 / from - (1 / from - 1 / to) * j / 600)).Select(t => At(t, Math.Sin(1 / t))).ToArray();
    // the zeros of both lie at x = 2 / (k pi)
    var marks = Enumerable.Range(1, 200).Select(k => (K: k, X: 2 / (k * Math.PI))).Where(z => z.X >= from && z.X <= to).ToArray();
    Console.WriteLine($"{marks.Length} zeros of one of the two in the window");
    SceneShape[] shapes =
    [
        Path([At(from, 0), At(to, 0)], pale: true), Path(wave, Ink.Blue),
        .. marks.Select(z => Mass(At(z.X, 0), 2, z.K % 2 == 0 ? Ink.Orange : Ink.Plain)),
        Note(At(from + 0.05 * (to - from), -1.4), $"{from:F2}"), Note(At(to - 0.05 * (to - from), -1.4), $"{to:F2}"),
    ];
    return Scene([.. shapes], title: "sin(1/x): orange zeros of sine, dark of cosine");
})
```

## A periodic set beside a half-line
Joined with a half-line the answers stay partly periodic; cut to a window they are a plain list of intervals.
level: further
kinds: interactive plot
tags: periodic sets, half-line, window, union, intersection
library: Core.Solving.PeriodicMixture, Core.Solving.PeriodicIntervalSet, Core.Solving.IntervalSet, Core.Solving.RealInterval, Core.Expressions.Fn, Core.Expressions.Var, Core.NumberSystems.Rational
expect: panel "sine above, beyond, window start"

```csharp
var level = Knob("sine above", -9, 9, 5, unit: "tenths", step: 1);
var beyond = Knob("beyond", 6, 22, 10, step: 1);
var start = Knob("window start", 0, 12, 3, step: 1);
var x = Var.New();

Live([level, beyond, start], v =>
{
    var height = new Rational(v.Whole(level), 10);
    var (far, from) = (v.Whole(beyond), v.Whole(start));
    var wave = (Fn.Sin(x) > height).Solve(x);
    var either = ((Fn.Sin(x) > height) | (x > far)).Solve(x);
    var window = ((Fn.Sin(x) > height) & (x > from) & (x < far)).Solve(x);
    Console.WriteLine($"sine or beyond: {either}");
    Console.WriteLine($"sine between {from} and {far}: {window}");

    const double end = 24;
    ScenePoint At(double t, double row) => (25 * t, row);
    IEnumerable<SceneShape> Bars(double row, Ink ink, Func<Rational, bool> holds)
    {
        // exact membership, asked at the middle of each of 480 short pieces; neighbours become one rod
        for (var (i, first) = (0, -1); i <= 480; i++)
        {
            if (i < 480 && holds(new Rational(2 * i + 1, 40))) { if (first < 0) first = i; continue; }
            if (first >= 0) yield return Rod(At(first / 20.0, row), At(i / 20.0, row), ink);
            first = -1;
        }
    }
    return Scene(
    [
        Path([At(0, 0), At(end, 0)], pale: true),
        // the window is marked beside the bars only, so that no line runs through a caption
        .. new[] { 150, 90, 30, 0 }.SelectMany(row => new[] { Path([At(from, row - 10), At(from, row + 10)], pale: true), Path([At(far, row - 10), At(far, row + 10)], pale: true) }),
        .. Bars(150, Ink.Blue, wave.Contains), .. Bars(90, Ink.Orange, either.Contains), .. Bars(30, Ink.Green, window.Contains),
        Note(At(12, 172), "sine above the level", Ink.Blue), Note(At(12, 112), "or beyond", Ink.Orange), Note(At(12, 52), "and inside the window", Ink.Green),
        Note(At(from, -35), $"{from}"), Note(At(far, -35), $"{far}"),
    ], title: "three sets on one axis");
})
```

## Where the factors of x^n - 1 have their roots
Every irreducible factor of x^n - 1 takes its own set of points on the unit circle, one for each divisor of n.
level: further
kinds: interactive plot
tags: cyclotomic, factorisation, unit circle, polynomial
library: Core.Solving.PolynomialRoots, Core.Expressions.Var, Core.Expressions.Expression
expect: panel "n"

```csharp
var exponent = Number("n", 1, 30, 12, step: 1);
var x = Var.New();

Live([exponent], v =>
{
    var degree = v.Whole(exponent);
    var factored = PolynomialRoots.Factor(Expression.Pow(x, degree) - 1, x);
    Console.WriteLine($"{factored.Factors.Count} factors");

    Ink[] inks = [Ink.Blue, Ink.Orange, Ink.Green, Ink.Violet, Ink.Amber, Ink.Teal];
    var roots = Enumerable.Range(0, degree).Select(k => System.Numerics.Complex.FromPolarCoordinates(1, 2 * Math.PI * k / degree)).ToArray();
    var shapes = new List<SceneShape> { Path([.. Enumerable.Range(0, 73).Select(i => (ScenePoint)(100 * Math.Cos(i * Math.PI / 36), 100 * Math.Sin(i * Math.PI / 36)))], pale: true) };
    var number = 0;
    foreach (var factor in factored.Factors)
    {
        var coefficients = factor.Factor.Coefficients.Select(c => c.ToDouble()).ToArray();
        var ink = inks[number++ % inks.Length];
        var own = roots.Where(z => coefficients.Reverse<double>().Aggregate(System.Numerics.Complex.Zero, (sum, c) => sum * z + c).Magnitude < 1e-6).ToArray();
        shapes.AddRange(own.Select(z => Mass((100 * z.Real, 100 * z.Imaginary), 5, ink)));
        Console.WriteLine($"{factor.Factor}   ({own.Length} roots)");
    }
    return Scene([.. shapes], title: "roots coloured by factor");
})
```
