# Power electronics and machines
Converters, supply lines and motors, computed and drawn.

## Buck converter
A switch, a coil and a capacitor step a voltage down; lower the load until the coil current reaches zero.
level: first
kinds: interactive plot
tags: buck, converter, ripple
library: Circuits.SwitchedConverter
expect: panel "input, load, duty"

```csharp
var input = Number("input", 5m, 48m, 12m, unit: "V");
var load = Knob("load", 1m, 500m, 5m, 0, "Ω", log: true);
var duty = Slider("duty", 0.1m, 0.9m, 0.4m, 2);
Live([input, load, duty], v =>
{
    var buck = SwitchedConverter.Buck(v.Exact(input).Volts(), v.Exact(duty), 100.Kilohertz(), 100.Microhenries(), 10.Microfarads(), v.Exact(load).Ohms());
    var state = buck.SteadyState();
    Console.WriteLine($"{state.Mode}: mean {state.MeanVoltage.Value.Evaluate(8):F3} V, current ripple {state.CurrentRipple.Value.Evaluate(8):F3} A");
    Console.WriteLine($"critical load {buck.Analyze().CriticalLoad}");
    return Stack(Drawing(state.CurrentPlot().ToSvg()), Drawing(state.VoltagePlot().ToSvg()));
})
```

## Design of a boost converter
Ask for an output voltage and two ripple limits; duty cycle, coil and capacitor follow exactly.
level: further
kinds: interactive plot
tags: boost, converter, design
library: Circuits.SwitchedConverter, Core.NumberSystems.Rational
expect: panel "output wanted, current ripple of the mean, voltage ripple, load"

```csharp
var wanted = Number("output wanted", 15m, 48m, 24m, unit: "V");
var ripple = Slider("current ripple of the mean", 5m, 150m, 20m, 0, "%");
var voltage = Number("voltage ripple", 0.02m, 0.5m, 0.1m, unit: "V");
var load = Knob("load", 5m, 200m, 20m, 0, "Ω", log: true);
Live([wanted, ripple, voltage, load], v =>
{
    var boost = SwitchedConverter.Boost(12.Volts(), new Rational(1, 2), 100.Kilohertz(), 100.Microhenries(), 100.Microfarads(), v.Exact(load).Ohms());
    // the duty cycle of continuous conduction, found with a coil large enough for every load
    var design = boost.WithInductance(1.Henries()).DutyFor(v.Exact(wanted).Volts());
    var tuned = boost.WithDuty((Rational)design.Duty.Evaluate());
    // more than twice the mean current and the conduction would stop in every period, hence a share of the mean
    var mean = v.Exact(wanted) * v.Exact(wanted) / (12 * v.Exact(load));
    var l = tuned.InductanceFor((mean * v.Exact(ripple)).Amperes());
    var c = tuned.WithInductance(l).CapacitanceFor(v.Exact(voltage).Volts());
    Console.WriteLine($"duty cycle {design.Duty.Evaluate(8):F4} ({design.Mode})");
    Console.WriteLine($"inductance {l.Value.Evaluate(12) * 1_000_000:F1} µH");
    Console.WriteLine($"capacitance {c.Value.Evaluate(12) * 1_000_000:F1} µF");
    var built = tuned.WithInductance(l).WithCapacitance(c).SteadyState();
    return Stack(Drawing(built.CurrentPlot().ToSvg()), Drawing(built.VoltagePlot().ToSvg()));
})
```

## A load at the end of a line
The voltage at the load has two solutions up to the largest power the line can carry; raise the load past it.
level: further
kinds: interactive plot
tags: load flow, power grid, voltage collapse
library: Circuits.LoadFlow, Circuits.ComplexImpedance, Core.NumberSystems.Rational
expect: panel "load power, line resistance, line reactance"

```csharp
var power = Number("load power", 0m, 3000m, 1600m, unit: "W", step: 100m);
var resistance = Slider("line resistance", 0.5m, 3m, 1m, 1, "Ω");
var reactance = Slider("line reactance", 0m, 3m, 0m, 1, "Ω");
Live([power, resistance, reactance], v =>
{
    var line = ComplexImpedance.Of(v.Exact(resistance), v.Exact(reactance));
    var result = LoadFlow.TwoBus(100.Volts(), line, v.Exact(power).Watts());
    var limit = LoadFlow.MaximumLoad(100.Volts(), line, 1);
    Console.WriteLine($"{result.Status}: {string.Join(" and ", result.Solutions.Select(s => s.Magnitude.Value.Evaluate(8).ToString("F2", null) + " V"))}");
    Console.WriteLine($"largest load {limit.Value.Evaluate(8):F1} W");
    var max = limit.Value.Evaluate(12).ToDouble();
    // exact voltages at a few powers, closer together towards the nose, joined by straight pieces
    var points = Enumerable.Range(0, 17).Select(i => Math.Round((decimal)(max * (1 - Math.Pow(1 - i / 16.0, 2))), 3))
        .Select(p => (P: (double)p, V: LoadFlow.TwoBus(100.Volts(), line, ((Rational)p).Watts()).Solutions
            .Select(s => s.Magnitude.Value.Evaluate(6).ToDouble()).ToArray()))
        .Where(point => point.V.Length > 0).ToArray();
    Func<double, double> Branch(int which) => power =>
    {
        var i = Math.Clamp(Array.FindIndex(points, point => point.P >= power), 1, points.Length - 1);
        var (left, right) = (points[i - 1], points[i]);
        double At((double P, double[] V) point) => point.V[Math.Min(which, point.V.Length - 1)];
        return At(left) + (At(right) - At(left)) * (power - left.P) / (right.P - left.P);
    };
    return LinePlot("voltage at the load (V) over load power (W)", 0, points[^1].P, ("upper solution", Branch(0)), ("lower solution", Branch(1)));
})
```

## Starting a DC motor
Current and speed after switching on; the rotor waits until its torque beats load and friction.
level: first
kinds: interactive plot
tags: motor, start, torque
library: Circuits.DcMotor
expect: panel "voltage, inertia, load torque, friction torque"

```csharp
var voltage = Number("voltage", 6m, 48m, 24m, unit: "V");
var inertia = Knob("inertia", 0.002m, 0.2m, 0.02m, 3, log: true);
var load = Slider("load torque", 0m, 10m, 2m, 1);
var friction = Slider("friction torque", 0m, 2m, 0.5m, 2);
Live([voltage, inertia, load, friction], v =>
{
    var motor = DcMotor.PermanentMagnet(1.Ohms(), 0.5, inductance: 10.Millihenries(), inertia: v.Exact(inertia), friction: v.Exact(friction));
    var start = motor.StartUp(v.Exact(voltage).Volts(), v.Exact(load));
    Console.WriteLine($"{start.Status}, {start.Damping}");
    Console.WriteLine($"breakaway after {start.BreakawayTime?.Value.Evaluate(8).ToDouble() * 1000:F2} ms, final speed {start.FinalSpeed.Value.Evaluate(8):F1} rad/s");
    var plots = start.Plots(0.5.Seconds());
    return Stack(Drawing(plots.Current.ToSvg()), Drawing(plots.Speed.ToSvg()));
})
```

## Induction motor and fan
The torque curve of the motor crosses the curve of the fan where the drive runs; raise the rotor resistance.
level: advanced
kinds: interactive plot
tags: induction machine, slip, breakdown torque
library: Circuits.InductionMachine, Circuits.StatorWinding, Circuits.RotorWinding, Circuits.LoadLine
expect: panel "phase voltage, rotor resistance, fan torque at 150 rad/s"

```csharp
var voltage = Number("phase voltage", 100m, 260m, 230m, unit: "V");
var rotor = Knob("rotor resistance", 0.5m, 4m, 1m, 1, "Ω");
var fan = Slider("fan torque at 150 rad/s", 5m, 60m, 20m, 0);
Live([voltage, rotor, fan], v =>
{
    var machine = new InductionMachine(v.Exact(voltage).Volts(), 50.Hertz(), 2, new StatorWinding(1.5.Ohms(), 2.Ohms()), 60.Ohms(), new RotorWinding(v.Exact(rotor).Ohms(), 2.5.Ohms()));
    var line = LoadLine.Fan(v.Exact(fan), 150);
    var top = machine.Breakdown();
    Console.WriteLine($"breakdown {top.Torque.Value.Evaluate(5):F1} N m at slip {top.Slip.Evaluate(4):F3}");
    Console.WriteLine($"starting torque {machine.StartingTorque.Value.Evaluate(5):F1} N m");
    foreach (var p in machine.OperatingPoints(line))
        Console.WriteLine($"{p.Stability}: slip {p.Point.Slip.ToDouble():0.0000}, {p.Point.Speed}, {p.Point.Torque}");
    return Drawing(machine.TorquePlot(0, 1, line).ToSvg());
})
```
