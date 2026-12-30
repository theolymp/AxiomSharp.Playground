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
tags: root locus, breakaway, centroid
library: Core.Expressions.Expression, Control.TransferFunction
expect: console "asymptotes meet at -1"

```csharp
var s = Expression.Variable("s");
var info = TransferFunction.From(1 / (s * (s + 1) * (s + 2))).RootLocus();
Console.WriteLine($"asymptotes meet at {info.Centroid}");
info.Breakaways[0].Value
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
