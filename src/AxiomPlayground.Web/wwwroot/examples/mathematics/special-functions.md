# Special functions
Gamma, zeta, Bessel and their relatives, written with typed members.

## Gamma at one half
The factorial of minus one half is the square root of pi, to as many digits as wanted.
level: first
tags: gamma function, pi, digits
library: AdvancedFunctions.RationalSpecialFunctions, Calculus.SpecialFunctions+Gamma
expect: text "1.772453850905516"

```csharp
AxiomSharp.AdvancedFunctions.RationalSpecialFunctions.Gamma(1.Over(2), digits: 40).ToDecimal()
```

## A sum that knows pi
The squares of the reciprocals add up to pi squared over six.
level: first
tags: zeta, basel problem, series
library: AdvancedFunctions.RationalSpecialFunctions
expect: console "B1 = -1/2"

```csharp
Console.WriteLine($"Bernoulli number B1 = {AxiomSharp.AdvancedFunctions.RationalSpecialFunctions.Bernoulli(1)}");
AxiomSharp.AdvancedFunctions.RationalSpecialFunctions.Zeta(2, digits: 30).ToDecimal()
```

## Derivatives of known functions
Gamma, error function and Bessel function are differentiated like any other function.
level: further
tags: derivative, gamma, erf, bessel
library: Core.Expressions.Fn, Calculus.SpecialFunctions+Gamma
expect: console "digamma"

```csharp
Console.WriteLine(Fn.Erf(x).Differentiate(x));
Console.WriteLine(Fn.Gamma(x).Differentiate(x));
Fn.BesselJ(0, x).Differentiate(x)
```

## Ripples of a drum
Bessel functions oscillate and fade, and their zeros are the tones of a round drum.
level: further
kinds: interactive plot
tags: bessel, plot, drum, order
library: AdvancedFunctions.SpecialFunctions
expect: panel "order"

```csharp
var order = Knob("order", 0, 5, 1, step: 1);
var computed = new Dictionary<int, double[]>();      // every order is computed once, at 101 points
Live(order, v =>
{
    var n = v.Whole(order);
    if (!computed.TryGetValue(n, out var j))
        computed[n] = j = [.. Enumerable.Range(0, 101).Select(i => AxiomSharp.AdvancedFunctions.SpecialFunctions.BesselJ(n, i / 5.0))];
    return LinePlot("Bessel function J", 0, 20, ("J", s =>
    {
        var i = Math.Min((int)(5 * s), 99);
        return j[i] + (5 * s - i) * (j[i + 1] - j[i]);     // straight between two neighbours
    }));
})
```

## Polynomials that are orthogonal
The Legendre polynomials wiggle more with each degree and stay between -1 and 1.
level: further
kinds: interactive plot
tags: legendre, orthogonal polynomials, plot
library: AdvancedFunctions.SpecialFunctions
expect: panel "degree"

```csharp
var degree = Knob("degree", 0, 8, 3, step: 1);
Live(degree, v =>
{
    Console.WriteLine($"value at 0.5: {AxiomSharp.AdvancedFunctions.SpecialFunctions.LegendreP(v.Whole(degree), 0.5)}");
    return LinePlot("Legendre polynomial", -1, 1, ("P", s => AxiomSharp.AdvancedFunctions.SpecialFunctions.LegendreP(v.Whole(degree), s)));
})
```
