# Decay and relativity
Radioactive chains and motion near the speed of light.

## A daughter that grows and fades
A parent decays into a daughter that decays again: drag the day and watch the amounts move along their curves.
level: further
kinds: interactive plot
tags: radioactive decay, decay chain, half-life, equilibrium
library: Physics.Nuclide, Physics.DecayChain, Physics.DecayRun
expect: panel "parent half-life, daughter half-life, day"

```csharp
var parentLife = Knob("parent half-life", 2, 60, 30, unit: "d", step: 1);     // example half-lives, not of real nuclides
var daughterLife = Knob("daughter half-life", 1, 60, 4, unit: "d", step: 1);
var day = Slider("day", 0, 90, 10, unit: "d", step: 1);

Live([parentLife, daughterLife, day], v =>
{
    var parent = Nuclide.WithHalfLife(v.Whole(parentLife).Days());
    var daughter = Nuclide.WithHalfLife(v.Whole(daughterLife).Days());
    var end = Nuclide.Stable();
    var chain = new DecayChain(parent >> daughter, daughter >> end);
    var run = chain.Starting((parent, 100));

    Func<double, double>[] amounts = [.. new[] { parent, daughter, end }.Select(n => Numeric(run[n], run.Time))];
    Ink[] inks = [Ink.Blue, Ink.Orange, Ink.Green];
    string[] names = ["parent", "daughter", "end"];
    var now = v.Whole(day);
    ScenePoint At(double days, double percent) => (3 * days, 1.6 * percent);
    var peak = run.Maximum(daughter);
    if (peak.Time is { } time)
        Console.WriteLine($"most daughter on day {time.Value.Evaluate(12).ToDouble() / 86400:F2}");
    Console.WriteLine($"{chain.Equilibrium(parent, daughter)} equilibrium");

    var shapes = new List<SceneShape>
    {
        Path([At(0, 0), At(90, 0)], pale: true), Path([At(0, 0), At(0, 100)], pale: true),
        Rod(At(now, 0), At(now, 100), pale: true), Note(At(90, -6), "90 d"), Note(At(0, 106), "100 %"),
    };
    for (var k = 0; k < 3; k++)
    {
        var f = amounts[k];
        shapes.Add(Path([.. Enumerable.Range(0, 91).Select(d => At(d, f(86400.0 * d)))], inks[k]));
        var value = f(86400.0 * now);
        shapes.Add(Mass(At(now, value), 4, inks[k]));
        shapes.Add(Note(At(20 + 25 * k, -14), $"{names[k]} {value:F0} %", inks[k]));
    }
    return Scene([.. shapes], title: "amounts of the three");
})
```

## Two boosts make a turn
Two pushes in different directions add up to one push and a rotation, which no two pushes along one line do.
level: advanced
kinds: interactive plot
tags: special relativity, Lorentz boost, Wigner rotation, velocity addition
library: Physics.LorentzTransformation, Physics.Relativity, Core.NumberSystems.Rational
expect: panel "first speed, second speed"

```csharp
var first = Knob("first speed", 0, 99, 60, unit: "%", step: 1);      // in units of the speed of light
var second = Knob("second speed", 0, 99, 80, unit: "%", step: 1);

Live([first, second], v =>
{
    var along = LorentzTransformation.Boost(v.Exact(first).OfLightSpeed());
    var across = LorentzTransformation.Boost(0, v.Exact(second).OfLightSpeed());
    var (_, beta, rotation, cosine) = (across * along).Decompose();

    var (bx, by) = (beta[0].EvaluateDouble(), beta[1].EvaluateDouble());
    var angle = Math.Atan2(rotation[2, 1].EvaluateDouble(), rotation[1, 1].EvaluateDouble());
    Console.WriteLine($"together {100 * Math.Sqrt(bx * bx + by * by):F1} % of light speed");
    Console.WriteLine($"cosine of the turn {cosine}, that is {Math.Abs(angle) * 180 / Math.PI:F1} degrees");

    ScenePoint At(double x, double y) => (100 * x, 100 * y);
    ScenePoint Turned(double x, double y) => At(-0.45 + x * Math.Cos(angle) - y * Math.Sin(angle), 0.6 + x * Math.Sin(angle) + y * Math.Cos(angle));
    (double X, double Y)[] square = [(-0.2, -0.2), (0.2, -0.2), (0.2, 0.2), (-0.2, 0.2), (-0.2, -0.2)];
    return Scene(
    [
        Path([.. Enumerable.Range(0, 73).Select(i => At(Math.Cos(i * Math.PI / 36), Math.Sin(i * Math.PI / 36)))], pale: true),
        Arrow(At(0, 0), At(v[first], 0), Ink.Blue), Arrow(At(v[first], 0), At(v[first], v[second]), Ink.Orange),
        Arrow(At(0, 0), At(bx, by), Ink.Violet), Note(At(0.75, -1.1), "circle: light"),
        Path([.. square.Select(p => At(-0.45 + p.X, 0.6 + p.Y))], pale: true), Path([.. square.Select(p => Turned(p.X, p.Y))], Ink.Violet),
    ], title: "velocities and the turn");
})
```
