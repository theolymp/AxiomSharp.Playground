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

## Hertz are not radians per second
One number read in two units names two frequencies, a factor of two pi apart, and the low pass answers them differently.
level: first
kinds: interactive plot
tags: frequency response, hertz, angular frequency, units, low pass
library: Control.TransferFunction, Core.NumberSystems.RationalMath
expect: panel "corner, number"

```csharp
var corner = Knob("corner", 0.5, 10, 1, unit: "rad/s", step: 0.5);
var number = Knob("number", 0.1, 10, 1, step: 0.1);
Live([corner, number], v =>
{
    var plant = TransferFunction.Of([v.Exact(corner)], [1, v.Exact(corner)]);
    var (angular, cyclic) = (v.Exact(number).RadiansPerSecond(), v.Exact(number).Hertz());
    double slow = plant.MagnitudeAt(angular, 8).ToDouble(), fast = plant.MagnitudeAt(2 * RationalMath.Pi(12) * v.Exact(number), 8).ToDouble();
    Console.WriteLine($"{angular} gives {slow:F4}, {cyclic} gives {fast:F4}");
    // each mark is a level line that ends on the response at the frequency that was meant
    double n = v[number];
    return LogPlot("magnitude over angular frequency (rad/s)", 0.05, 100,
        ("response", w => plant.MagnitudeAt(w)),
        ("read as rad/s", w => w <= n ? slow : double.NaN),
        ("read as Hz", w => w <= 2 * Math.PI * n ? fast : double.NaN));
})
```

## Sample a plant every 100 ms
A computer sees the plant only at its ticks and holds its output in between, so the staircase meets the true step answer at every tick.
level: further
kinds: interactive plot
tags: sampling, zero order hold, step response, discretisation
library: Control.TransferFunction, Control.DiscreteTransferFunction
expect: panel "time constant, sample time"

```csharp
var constant = Knob("time constant", 100, 2000, 500, unit: "ms", step: 100);
var sample = Knob("sample time", 20, 500, 100, unit: "ms", step: 10);
Live([constant, sample], v =>
{
    var plant = TransferFunction.Of([1], [v.Exact(constant), 1]);
    var period = v.Exact(sample);
    var sampled = plant.ZeroOrderHold(v.Quantity(sample), 8);
    var held = sampled.StepResponse((int)(3 / period.ToDouble()) + 1).Select(value => value.ToDouble()).ToArray();
    Console.WriteLine($"one sample after the step the output is {held[1]:F4}");
    var smooth = Numeric(plant.StepResponse(t), t);
    double step = period.ToDouble();
    return LinePlot("output over time (s)", 0, 3,
        ("continuous", smooth), ("sampled and held", s => held[Math.Min(held.Length - 1, (int)(s / step + 1e-9))]));
})
```
