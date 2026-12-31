# Stability and design
Poles, gains and controllers computed exactly.

## Poles of two systems in a row
Transfer functions add and multiply like fractions.
level: first
tags: transfer function, poles, parallel
library: Core.Expressions.Expression, Control.TransferFunction
expect: console "poles of the sum: -2, -1"

```csharp
var s = Expression.Variable("s");
var (g, h) = (TransferFunction.From(1 / (s + 2)), TransferFunction.From(1 / (s + 1)));
Console.WriteLine($"poles of the sum: {string.Join(", ", (g + h).Poles.Select(p => p.Exact))}");
g + h
```

## Which gains keep the loop stable
The Routh table gives the whole range of gains, without trying values.
level: further
tags: routh, stability, gain range
library: Core.Expressions.Expression, Control.Routh
expect: text "(0, 6)"

```csharp
var (s, k) = (Expression.Variable("s"), Expression.Variable("k"));
Routh.StabilityRange(s * s * s + 3 * s * s + 2 * s + k, s, k)
```

## Turn up the gain
The step answer starts to ring and at gain 6 no longer settles.
level: further
kinds: interactive plot
tags: closed loop, gain, step response, slider
library: Core.Expressions.Expression, Control.TransferFunction, Core.NumberSystems.Rational
expect: panel "gain"

```csharp
var gain = Knob("gain", 0.5, 7, 2, step: 0.5);
Live(gain, v =>
{
    var s = Expression.Variable("s");
    var loop = TransferFunction.From(v.Exact(gain) / (s * (s + 1) * (s + 2)));
    var closed = loop.Feedback();
    Console.WriteLine($"stable: {v[gain] < 6}");
    // sampled for the drawing: the formula of the answer takes long to find in the browser
    return StepPlot(closed.Tustin(new Rational(1, 10)), 30);
})
```

## How much margin is left
The gain margin says by which factor the gain may still grow.
level: further
tags: gain margin, phase, loop
library: Core.Expressions.Expression, Control.TransferFunction
expect: text "Exact = 6"

```csharp
var s = Expression.Variable("s");
var loop = TransferFunction.From(1 / (s * (s + 1) * (s + 2)));
var margin = loop.GainMargin()!;
margin
```

## Where the root locus leaves the axis
The branches meet on the real axis and leave it at a point with a square root.
level: advanced
kinds: interactive plot
tags: root locus, breakaway, centroid
library: Core.Expressions.Expression, Control.TransferFunction
expect: panel "K"

```csharp
var s = Expression.Variable("s");
var info = TransferFunction.From(1 / (s * (s + 1) * (s + 2))).RootLocus();
var gain = Knob("K", 0.05, 50, 1, log: true, step: 0.05);
Live(gain, v =>
{
    Console.WriteLine($"asymptotes meet at {info.Centroid}, the branches leave the axis at s = {info.Breakaways[0].Value}");
    var k = v.Exact(gain);
    Console.WriteLine($"K = {k}: {(k < 6 ? "stable" : k == 6 ? "on the edge" : "unstable")}, the loop is stable for K < 6");
    // the three closed-loop poles are the roots of s(s+1)(s+2) + K; their real parts add to -3
    double First(double K)
    {
        var (low, high) = (-10.0, -2.0);
        for (int i = 0; i < 60; i++)
        {
            var mid = (low + high) / 2;
            if (mid * (mid + 1) * (mid + 2) + K > 0) high = mid; else low = mid;
        }
        return low;
    }
    double Pair(double K, int sign)
    {
        var p = First(K);
        var square = (3 + p) * (3 + p) - 4 * (p * (p + 3) + 2);
        return (-(3 + p) + sign * Math.Sqrt(Math.Max(0, square))) / 2;
    }
    // y''' + 3 y'' + 2 y' + K y = K, stepped in floating point for the picture
    Func<double, double> Answer(double K)
    {
        var path = new double[3001];
        var (y, dy, ddy) = (0.0, 0.0, 0.0);
        for (int i = 0; i < path.Length; i++)
        {
            path[i] = y;
            for (int step = 0; step < 4; step++)
            {
                const double h = 0.0025;
                ddy += h * (K * (1 - y) - 2 * dy - 3 * ddy);
                dy += h * ddy;
                y += h * dy;
            }
        }
        return time => path[(int)Math.Round(time * 100)];
    }
    return Stack(
        LinePlot("real parts of the closed-loop poles over K", 0, 50, ("first", First), ("second", K => Pair(K, 1)),
            ("third", K => Pair(K, -1)), ("chosen K", K => Math.Abs(K - v[gain]) < 0.3 ? 0 : double.NaN)),
        LinePlot("step answer of the closed loop", 0, 30, ("output", Answer(v[gain]))));
})
```

## Choosing where the observer looks
The observer gain is computed so that the error poles sit at -3 and -4.
level: advanced
tags: observer, state space, pole placement
library: Control.StateSpace, LinearAlgebra.Matrix
expect: console "controllable: True"

```csharp
var plant = new StateSpace(Matrix.Parse("[[0,1],[0,0]]"), Matrix.Parse("[[0],[1]]"), Matrix.Parse("[[1,0]]"));
Console.WriteLine($"controllable: {plant.IsControllable}");
plant.PlaceObserver([-3, -4])
```

## The same controller in samples
A continuous lag becomes a discrete filter by the Tustin substitution, and its step answer follows by recursion.
level: advanced
tags: discrete time, tustin, difference equation
library: Control.TransferFunction
expect: console "stable: True"

```csharp
var lag = TransferFunction.Of([1], [1, 1]);
var digital = lag.Tustin(1);
Console.WriteLine($"stable: {digital.IsStable}");
digital.StepResponse(6)
```
