# High frequencies
Waves at two ports: matching a load and reading a filter by its scattering parameters.

## Matching a load on the Smith chart
Two lossless elements or a piece of line with a stub bring a load to the middle of the chart.
level: advanced
kinds: interactive plot
tags: matching, Smith chart, L-section, stub, reflection
library: Circuits.Matching, Circuits.SmithChart, Circuits.ComplexImpedance, Circuits.MatchingStatus, Circuits.StubEnd, Circuits.MatchingNetwork, Core.Expressions.Fn, Core.NumberSystems.Rational
expect: panel "load R, load X, frequency, network"

```csharp
var resistance = Knob("load R", 5, 250, 10, unit: "ohm", step: 5);
var reactance = Knob("load X", -150, 150, 30, unit: "ohm", step: 5);
var frequency = Knob("frequency", 1, 1000, 100, unit: "MHz", step: 1);
var way = Choice("network", "first L-section", "second L-section", "open stub", "shorted stub");

Live([resistance, reactance, frequency, way], v =>
{
    var load = ComplexImpedance.Of(v.Quantity(resistance), v.Quantity(reactance));
    var chart = new SmithChart(50.Ohms());
    var chosen = v.Option(way);
    if (chosen.EndsWith("L-section"))
    {
        var match = Matching.LSections(2 * Fn.Pi * v.Exact(frequency), load, 50.Ohms());
        if (match.Solutions.IsEmpty) { Console.WriteLine($"{match.Status}"); return chart.AddImpedances([load, load], "load"); }
        var network = match.Solutions[chosen.StartsWith("first") ? 0 : match.Solutions.Length - 1];
        foreach (var e in network.Elements)
            Console.WriteLine(e.Capacitance is { } c
                ? $"{e.Position} capacitor {1e12 * c.EvaluateDouble():G4} pF"
                : $"{e.Position} inductor {1e9 * e.Inductance!.EvaluateDouble():G4} nH");
        Console.WriteLine($"reflection left: {network.Reflection.SquaredMagnitude}");
        return chart.AddMatching(network, chosen);
    }

    var stubs = Matching.SingleStub(load, 50.Ohms(), chosen == "open stub" ? StubEnd.Open : StubEnd.Shorted);
    if (stubs.Solutions.IsEmpty) { Console.WriteLine($"{stubs.Status}"); return chart.AddImpedances([load, load], "load"); }
    var stub = stubs.Solutions[0];
    var distance = stub.Distance.EvaluateDouble();
    Console.WriteLine($"stub {distance:F4} wavelengths from the load, {stub.Length.EvaluateDouble():F4} long");

    // the two paths are drawn in floating point: along the line, then at constant conductance to the middle
    static Rational Near(double value) => new((long)Math.Round(1e6 * value), 1_000_000);
    ComplexImpedance Drawn(System.Numerics.Complex z) => ComplexImpedance.Of(Near(z.Real), Near(z.Imaginary));
    var far = new System.Numerics.Complex(v[resistance], v[reactance]);
    System.Numerics.Complex Along(double wavelengths)
    {
        var (sin, cos) = Math.SinCos(2 * Math.PI * wavelengths);
        return 50 * (far * cos + new System.Numerics.Complex(0, 50 * sin)) / (50 * cos + System.Numerics.Complex.ImaginaryOne * far * sin);
    }
    var at = Along(distance);
    var b = stub.StubSusceptance.EvaluateDouble();
    chart.AddImpedances(Enumerable.Range(0, 61).Select(i => Drawn(Along(distance * i / 60))), "line");
    return chart.AddImpedances(Enumerable.Range(0, 31).Select(i => Drawn(1 / (1 / at + new System.Numerics.Complex(0, b * i / 30)))), "stub");
})
```

## A low pass seen from its ports
What a filter lets through and what it sends back, over frequency, from one solution with the frequency as a letter.
level: further
kinds: interactive plot
tags: S-parameters, low pass, two-port, filter, insertion loss
library: Circuits.Circuit, Circuits.CircuitNode, Circuits.Part, Circuits.ScatteringParameters, Core.Expressions.Var, Core.Expressions.Expression, Calculus.ComplexExpression
expect: panel "C1, L, C2, reference"

```csharp
var first = Knob("C1", 5, 100, 30, unit: "pF", step: 5);
var coil = Knob("L", 20, 300, 160, unit: "nH", step: 10);
var last = Knob("C2", 5, 100, 30, unit: "pF", step: 5);
var reference = Knob("reference", 25, 100, 50, unit: "ohm", step: 5);
var w = Var.New();

Live([first, coil, last, reference], v =>
{
    Circuit.Nodes(out var a, out var b);
    Circuit filter =
    [
        a & Part.Capacitor(v.Quantity(first)) & Ground,
        a & Part.Inductor(v.Quantity(coil)) & b,
        b & Part.Capacitor(v.Quantity(last)) & Ground,
    ];
    var s = filter.Scattering((Expression)w, v.Quantity(reference), (a, Ground), (b, Ground));

    Func<double, double> Decibel(ComplexExpression wave)
    {
        var re = Numeric(wave.Real, w);
        var im = Numeric(wave.Imaginary, w);
        return megahertz =>
        {
            var omega = 2e6 * Math.PI * megahertz;
            return Math.Max(-40, 10 * Math.Log10(re(omega) * re(omega) + im(omega) * im(omega)));
        };
    }
    var through = Decibel(s.S21);
    var back = Decibel(s.S11);
    double Percent(double decibels) => 100 * Math.Pow(10, decibels / 10);
    Console.WriteLine($"at 100 MHz: {through(100):F2} dB get through");
    // nothing is lost in coils and capacitors: the two shares of the power make up all of it
    Console.WriteLine($"power: {Percent(through(100)):F1} % through, {Percent(back(100)):F1} % back");
    return LogPlot("dB over MHz", 1, 1000, ("S21", through), ("S11", back));
})
```
