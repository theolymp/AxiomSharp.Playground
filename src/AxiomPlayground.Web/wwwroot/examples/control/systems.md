# Control systems
Frequency and time answers of linear systems, loops and stability.

## Bode diagram
Magnitude and phase of a resonant transfer function.
level: first
kinds: plot
tags: bode, frequency response
expect: plot "phase (degrees)"

```ask
bode 10/(s^2 + s + 10)
```

## Bode plot
Magnitude and phase of a resonant second-order system, with the exact corner frequencies setting the range.
level: further
kinds: plot
tags: bode, frequency response, transfer function
library: Core.Expressions.Expression, Control.TransferFunction
expect: plot "phase (degrees)"

```csharp
var s = Expression.Variable("s");
var g = TransferFunction.From(10 / (s * s + s + 10), s);
BodePlot(g)
```

## Step answer of a system
The exact response to a unit step, drawn.
level: first
kinds: plot
tags: step response, time response
expect: plot "step response y(t)"

```ask
step 10/(s^2 + s + 10) to 12
```

## Step response
The exact inverse Laplace transform of G(s)/s, drawn over time.
level: further
kinds: plot
tags: step response, transfer function
library: Core.Expressions.Expression, Control.TransferFunction
expect: plot "step response y(t)"

```csharp
var s = Expression.Variable("s");
var g = TransferFunction.From(10 / (s * s + 2 * s + 10), s);
StepPlot(g, 6)
```

## Loop gain and stability
Turn the gain of a closed loop and watch the step response until it starts to oscillate and grow.
level: further
kinds: interactive plot
tags: feedback, stability, gain margin, loop
library: Core.Expressions.Expression, Control.TransferFunction, Core.NumberSystems.Rational
expect: plot "step response y(t)"

```csharp
var gain = Knob("gain", 0.5, 40, 4, log: true);
var s = Expression.Variable("s");
var plant = TransferFunction.From(1 / (s * (s + 2) * (s + 3)), s);
Live(gain, v =>
{
    var loop = (TransferFunction.Gain(v.Exact(gain)) * plant).Feedback();
    Console.WriteLine(loop.IsStable ? "stable (the limit is a gain of 30)" : "unstable (the limit is a gain of 30)");
    return StepPlot(loop.Tustin(new Rational(1, 50)), 8);   // sampled 50 times a second
})
```

## Binet's formula by Z-transform
The Fibonacci recurrence y[n+2] = y[n+1] + y[n] solved in closed form.
level: advanced
tags: z-transform, recurrence, fibonacci
library: Calculus.Transforms, Calculus.Transforms+ZTransform, Core.Expressions.Solution-1
expect: math "\sqrt{5} + \frac{1}{2}\right)^{n} \cdot \sqrt{5}"

```csharp
var s = Transforms.ZTransform.SolveDifferenceEquation([-1, -1, 1], 0, [0, 1], n);
Console.WriteLine($"checked against the recurrence: {s.Verified}");
Console.WriteLine($"y[10] = {s.Solution.Evaluate(n.Is(10)).ToDouble():F0}");
s.Solution
```
