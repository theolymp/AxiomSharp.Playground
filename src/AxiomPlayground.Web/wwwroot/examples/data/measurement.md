# Measurements
Uncertainties that follow a formula, fits with their doubt, and the choice between two laws.

## Which meter limits the resistance
A voltage from four readings and a current from a meter tolerance give a resistance; the bars say who is to blame for its uncertainty.
level: further
kinds: interactive plot
tags: uncertainty, budget, resistance, coverage factor, units
library: Statistics.Measured, Statistics.ToleranceShape, Statistics.UncertaintyPropagation, Statistics.PropagationResult, Core.Expressions.Var, Core.NumberSystems.Rational, Core.Expressions.VariableExpression, Statistics.NormalDistribution
expect: panel "meter tolerance, voltage scatter, level of confidence"

```csharp
var tolerance = Knob("meter tolerance", 1, 30, 10, unit: "mA", step: 1);
var scatter = Knob("voltage scatter", 5, 100, 20, unit: "mV", step: 5);
var level = Knob("level of confidence", 90, 99, 95, unit: "%", step: 1);
var u = Var.New();
var i = Var.New();

Live([tolerance, scatter, level], v =>
{
    var mean = 12.01m;                                  // volt
    var step = v.Exact(scatter);
    var voltage = Measured.FromReadings(((Rational)mean).Volts(), (mean - step).Volts(), (mean + step).Volts(), (mean + step / 2).Volts());
    var current = Measured.Within(2.000m.Amperes(), v.Quantity(tolerance), ToleranceShape.Rectangular);
    var r = (u / i).Propagate(u.Is(voltage), i.Is(current));
    // beyond 100 degrees of freedom the normal distribution stands for Student's t (within 1.2 %)
    var k = r.Result.DegreesOfFreedom is { } freedom && freedom > 100
        ? new NormalDistribution(0, 1).Quantile((1 + v.Exact(level)) / 2)
        : r.Result.CoverageFactor(v.Exact(level));
    Console.WriteLine($"R = {r.Result}");
    Console.WriteLine($"with coverage factor {k.ToDouble():F2}: plus or minus {r.Result.Expanded(k).Evaluate().ToDouble():F3} ohm");
    double Percent(VariableExpression letter) => 100 * r[letter].Share.Evaluate().ToDouble();
    return StemPlot("share of the uncertainty in percent", ["voltage", "current"], ("share", [(1, Percent(u)), (2, Percent(i))]));
})
```

## A spring, its points and its band
Noisy forces over the stretch of a spring: the fitted line, the band that holds it and the stiffness with its uncertainty in brackets.
level: further
kinds: interactive plot
tags: curve fit, confidence band, noise, spring, units
library: Statistics.CurveFit, Statistics.CurveFitResult, Statistics.FitData, Statistics.Measured, Core.Expressions.Var, Core.NumberSystems.Rational
expect: panel "noise, points, true stiffness"

```csharp
var noise = Knob("noise", 0.05, 0.5, 0.2, unit: "N", step: 0.05);
var count = Knob("points", 4, 16, 8, step: 1);
var truth = Knob("true stiffness", 10, 50, 30, unit: "N/m", step: 5);
var s = Var.New();
var stiffness = Var.New();
var offset = Var.New();

Live([noise, count, truth], v =>
{
    var random = new Random(3);                         // the same scatter for every setting
    double Scatter() => Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());
    var n = v.Whole(count);
    var stretch = Enumerable.Range(0, n).Select(j => new Rational(j, 10 * (n - 1))).ToArray();          // 0 to 0.1 m
    var force = stretch.Select(at => v.Exact(truth) * at + new Rational((int)Math.Round(1000 * v[noise] * Scatter()), 1000)).ToArray();
    var data = FitData.Of(stretch.Select(at => at.Meters()).ToArray(), force.Select(f => f.Newtons()).ToArray(), v.Quantity(noise));
    var fit = CurveFit.Of(offset + stiffness * s, s, [offset, stiffness], data);
    Console.WriteLine($"stiffness {fit[stiffness]}");
    Console.WriteLine($"force at zero stretch {fit[offset]}");

    var line = Enumerable.Range(0, 11).Select(j =>
    {
        var at = new Rational(j, 100);
        var p = fit.Predict(at.Meters());
        return (X: at.ToDouble(), Y: p.Value.Evaluate().ToDouble(), Half: 1.96 * p.StandardUncertainty.Evaluate().ToDouble());
    }).ToArray();
    var top = Math.Max(line.Max(p => p.Y + p.Half), force.Max(f => f.ToDouble()));
    var bottom = Math.Min(0, Math.Min(line.Min(p => p.Y - p.Half), force.Min(f => f.ToDouble())));
    ScenePoint At(double x, double y) => (3000 * x, 200 * (y - bottom) / (top - bottom));
    SceneShape[] shapes =
    [
        Path([At(0, top), At(0, bottom), At(0.1, bottom)], pale: true), Note(At(0.09, bottom - 0.08 * (top - bottom)), "0.1 m"), Note(At(0.012, top), $"{top:F1} N"),
        Path([.. line.Select(p => At(p.X, p.Y + p.Half))], Ink.Blue, true), Path([.. line.Select(p => At(p.X, p.Y - p.Half))], Ink.Blue, true),
        Path([.. line.Select(p => At(p.X, p.Y))], Ink.Blue),
        .. stretch.Zip(force, (x, f) => Mass(At(x.ToDouble(), f.ToDouble()), 3, Ink.Orange)),
    ];
    return Animate(1, _ => shapes, title: "force over stretch, fit and 95 % band", framesPerSecond: 1);
})
```

## Steady or accelerating
A line and a parabola are fitted to the same positions of a cart; Akaike's criterion charges the extra parameter.
level: further
kinds: interactive plot
tags: model selection, Akaike criterion, curve fit, acceleration, units
library: Statistics.CurveFit, Statistics.CurveFitResult, Statistics.FitData, Core.Expressions.Var, Core.NumberSystems.Rational
expect: panel "acceleration, noise, points"

```csharp
var acceleration = Knob("acceleration", 0, 0.6, 0.2, unit: "m/s^2", step: 0.05);
var noise = Knob("noise", 0.02, 0.5, 0.1, unit: "m", step: 0.02);
var count = Knob("points", 6, 16, 10, step: 1);
var t = Var.New();
var start = Var.New();
var speed = Var.New();
var bend = Var.New();

Live([acceleration, noise, count], v =>
{
    var random = new Random(5);
    double Scatter() => Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());
    var n = v.Whole(count);
    var times = Enumerable.Range(0, n).Select(j => new Rational(4 * j, n - 1)).ToArray();                // 0 to 4 s
    var places = times.Select(at => at + v.Exact(acceleration) * at * at / 2 + new Rational((int)Math.Round(1000 * v[noise] * Scatter()), 1000)).ToArray();
    var data = FitData.Of(times.Select(at => at.Seconds()).ToArray(), places.Select(p => p.Meters()).ToArray(), v.Quantity(noise));
    var line = CurveFit.Of(start + speed * t, t, [start, speed], data);
    var parabola = CurveFit.Of(start + speed * t + bend * t * t, t, [start, speed, bend], data);
    double steady = line.Aic!.Value.ToDouble(), curved = parabola.Aic!.Value.ToDouble();
    Console.WriteLine($"AIC: line {steady:F1}, parabola {curved:F1}; the smaller wins: {(steady < curved ? "line" : "parabola")}");
    Console.WriteLine($"half the acceleration {parabola[bend]}");

    var first = Numeric(line.Model, t);
    var second = Numeric(parabola.Model, t);
    var top = Math.Max(places.Max(p => p.ToDouble()), second(4));
    var bottom = Math.Min(0, places.Min(p => p.ToDouble()));
    ScenePoint At(double x, double y) => (75 * x, 200 * (y - bottom) / (top - bottom));
    SceneShape Curve(Func<double, double> f, Ink ink) => Path([.. Enumerable.Range(0, 41).Select(j => At(j / 10.0, f(j / 10.0)))], ink);
    SceneShape[] shapes =
    [
        Path([At(0, top), At(0, bottom), At(4, bottom)], pale: true), Note(At(3.8, bottom - 0.08 * (top - bottom)), "4 s"), Note(At(0.4, top), $"{top:F1} m"),
        Curve(first, Ink.Blue), Curve(second, Ink.Orange),
        .. times.Zip(places, (x, p) => Mass(At(x.ToDouble(), p.ToDouble()), 3)),
        Note(At(2.9, bottom + 0.2 * (top - bottom)), "line", Ink.Blue), Note(At(2.9, bottom + 0.08 * (top - bottom)), "parabola", Ink.Orange),
    ];
    return Animate(1, _ => shapes, title: "position over time, two laws", framesPerSecond: 1);
})
```

## Energy of a body at rest on average
Where the speed is zero on average the linear formula claims no uncertainty at all; the second order and Monte Carlo disagree with it.
level: further
kinds: interactive plot
tags: uncertainty, Monte Carlo, second order, kinetic energy, units
library: Statistics.Measured, Statistics.UncertaintyPropagation, Statistics.PropagationResult, Statistics.SecondOrderUncertainty, Statistics.MonteCarloUncertainty, Statistics.PropagationStatus, Core.Expressions.Var
expect: panel "mean speed, spread of the speed, mass"

```csharp
var mean = Knob("mean speed", 0, 2, 0, unit: "m/s", step: 0.1);
var spread = Knob("spread of the speed", 0.1, 1, 0.5, unit: "m/s", step: 0.1);
var mass = Knob("mass", 0.5, 5, 2, unit: "kg", step: 0.5);
var m = Var.New();
var s = Var.New();

Live([mean, spread, mass], v =>
{
    var speed = Measured.Of(v.Quantity(mean), v.Quantity(spread));
    var weighed = Measured.Of(v.Quantity(mass), 1.Grams());
    var result = (m * s * s / 2).Propagate(m.Is(weighed), s.Is(speed));
    // where all first derivatives vanish there is no linear result; its formula would say 0
    var linear = result.Status == PropagationStatus.FirstDerivativesVanish ? 0 : result.Result.StandardUncertainty.Evaluate().ToDouble();
    var second = result.SecondOrder.StandardUncertainty.Evaluate().ToDouble();
    var sampled = result.MonteCarlo(2000, seed: 1).StandardDeviation.ToDouble();
    Console.WriteLine($"{result.Status}");
    Console.WriteLine($"uncertainty in J: linear {linear:F3}, second order {second:F3}, Monte Carlo {sampled:F3}");
    return StemPlot("uncertainty of the energy in J", ["linear", "second order", "Monte Carlo"], ("J", [(1, linear), (2, second), (3, sampled)]));
})
```
