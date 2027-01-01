# Nerve cells
How a membrane turns a steady current into a train of spikes, and how far a signal gets along a thin fibre.

## A nerve cell starts to fire
Push a current through the membrane of Hodgkin and Huxley: too little does nothing, enough gives spikes, and blocking sodium silences them.
level: further
kinds: interactive plot
tags: Hodgkin-Huxley, action potential, spikes, sodium channel, current
library: Biology.HodgkinHuxley, Biology.HodgkinHuxleyRun-1, Core.NumberSystems.Rational
expect: panel "current, sodium channels"

```csharp
var current = Knob("current", 0, 30, 10, unit: "uA/cm^2", step: 1);
var sodium = Knob("sodium channels", 0, 100, 100, unit: "%", step: 5);

Live([current, sodium], v =>
{
    var squid = HodgkinHuxley.SquidAxonSample;
    var cell = squid with { SodiumConductance = 12 * v.Whole(sodium) };      // S/m^2, 1200 when all channels work
    var run = cell.Simulate(v.Whole(current).MicroamperesPerSquareCentimeter(), 40.Milliseconds());
    Console.WriteLine($"{run.SpikeCount} spikes in 40 ms, the highest point is {1000 * run.Voltage.Max():F0} mV");
    if (run.SpikeCount > 1)
        Console.WriteLine($"one spike every {1000 * (run.SpikeTimes[^1] - run.SpikeTimes[0]) / (run.SpikeCount - 1):F1} ms");

    double Millivolts(double ms)
    {
        var i = run.Times.AsSpan().BinarySearch(ms / 1000);
        if (i >= 0) return 1000 * run.Voltage[i];
        var next = Math.Clamp(~i, 1, run.Times.Length - 1);
        var part = (ms / 1000 - run.Times[next - 1]) / (run.Times[next] - run.Times[next - 1]);
        return 1000 * (run.Voltage[next - 1] + part * (run.Voltage[next] - run.Voltage[next - 1]));
    }
    return LinePlot("membrane voltage in mV over the milliseconds", 0, 40, ("voltage", Millivolts));
})
```

## A nerve cell in two variables
The FitzHugh-Nagumo model keeps only voltage and recovery: inside a window of currents the resting point gives way to a loop.
level: advanced
kinds: interactive plot
tags: FitzHugh-Nagumo, phase portrait, Hopf bifurcation, excitable cell, oscillation
library: Biology.FitzHughNagumo, Biology.HopfWindow, Biology.HopfPoint, Dynamics.DynamicalSystem, Dynamics.CompiledFlow-1, Core.NumberSystems.Rational
expect: panel "current, recovery speed"

```csharp
var current = Knob("current", 0, 1.8, 0.5, step: 0.05);
var speed = Knob("recovery speed", 0.02, 0.2, 0.08, step: 0.01);

Live([current, speed], v =>
{
    var model = new FitzHughNagumo(new Rational(7, 10), new Rational(4, 5), v.Exact(speed));
    var window = model.Hopf();
    var from = window.Onset!.Current.EvaluateDouble();
    var to = window.Offset!.Current.EvaluateDouble();
    var input = v[current];
    Console.WriteLine($"fires again and again between the currents {from:F3} and {to:F3}");
    Console.WriteLine(input > from && input < to ? "this current: a loop of spikes" : "this current: the cell settles at rest");

    var run = model.System(v.Exact(current)).Compile<double>().Trajectory(100, (model.V, -1), (model.W, 1));
    ScenePoint At(double time) => (run.At(time, model.V), run.At(time, model.W));
    ScenePoint[] way = [.. Enumerable.Range(0, 251).Select(i => At(i / 2.5))];
    // the two curves where one of the variables stands still
    var cubic = Path([.. Enumerable.Range(0, 81).Select(i => -2.3 + i * 4.6 / 80).Select(u => (ScenePoint)(u, Math.Clamp(u - u * u * u / 3 + input, -0.6, 2.8)))], Ink.Orange);
    var line = Path([(-1.2, -0.625), (1.5, 2.75)], pale: true);
    return Animate(10, t =>
    [
        Path([(-2.4, -0.8), (2.4, -0.8)], pale: true), Note((2.2, -1.05), "voltage v"), Note((-1.9, 2.9), "recovery w"),
        cubic, line, Path(way, Ink.Blue), Mass(At(10 * t), 0.09, Ink.Orange),
        Curve("voltage over the time", run.At(10 * t, model.V), Ink.Blue),
    ], title: "voltage and recovery", framesPerSecond: 20);
})
```

## How far a signal gets along a nerve fibre
A thin fibre leaks: the voltage falls off with a length that grows with the square root of the radius.
level: further
kinds: interactive plot
tags: cable equation, length constant, dendrite, attenuation
library: Biology.NerveCable, Biology.CableEnd, Core.Expressions.Var, Units.Quantities.Si-1, Units.Quantities.Length
expect: panel "radius, membrane resistance, fibre length"

```csharp
var radius = Knob("radius", 0.5, 10, 2, unit: "um", step: 0.5);
var membrane = Knob("membrane resistance", 2, 50, 20, unit: "kohm cm^2", step: 2);
var length = Knob("fibre length", 0.5, 4, 2, unit: "mm", step: 0.5);
var x = Var.New();

Live([radius, membrane, length], v =>
{
    var cable = new NerveCable(v.Exact(radius).Meters(), (10000 * v.Exact(membrane)).OhmSquareCentimeters(),
        100.OhmCentimeters(), 1.MicrofaradsPerSquareCentimeter());
    Si<Length> whole = v.Exact(length).Meters();
    var lambda = cable.LengthConstant.Value.EvaluateDouble();
    var end = cable.Attenuation(whole, whole, CableEnd.Sealed).EvaluateDouble();
    Console.WriteLine($"length constant: {1000 * lambda:F2} mm, time constant: {1000 * cable.TimeConstant.Value.EvaluateDouble():F0} ms");
    Console.WriteLine($"left at the sealed end: {100 * end:F0} %");

    var endless = Numeric(cable.Attenuation((Si<Length>)x), x);
    double Sealed(double mm) => Math.Cosh((v[length] - mm / 1000) / lambda) / Math.Cosh(v[length] / lambda);
    return LinePlot("share of the voltage left, over the distance in mm", 0, 1000 * v[length],
        ("endless fibre", mm => endless(mm / 1000)), ("sealed at the end", Sealed));
})
```
