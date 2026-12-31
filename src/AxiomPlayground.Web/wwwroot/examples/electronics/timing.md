# Gates and timing
Delays, glitches and clocks of logic circuits, and hardware code written from them.

## A clock from three inverters
An odd ring of inverters never rests, and its period is twice the sum of the delays.
level: first
kinds: interactive plot
tags: ring oscillator, inverter, delay, period
library: Circuits.GateNetwork, Circuits.Gate
expect: panel "gate delay"

```csharp
var delay = Knob("gate delay", 1, 5, 2, unit: "ns", step: 1);
Live(delay, v =>
{
    var d = v.Whole(delay).Nanoseconds();
    GateNetwork.Nets(out var a, out var b, out var c);
    GateNetwork ring = [new Gate(a, !c, d), new Gate(b, !a, d), new Gate(c, !b, d)];
    var run = ring.Simulate();
    Console.WriteLine($"period {(run.Period! * 1_000_000_000).Simplify()} ns");
    return run;
})
```

## A latch remembers a pulse
Two cross-coupled NOR gates keep what a short set pulse told them; a too short pulse is lost.
level: first
kinds: interactive plot
tags: latch, feedback, memory, NOR
library: Circuits.GateNetwork, Circuits.Gate, Circuits.Waveform
expect: panel "pulse width, gate delay"

```csharp
var width = Knob("pulse width", 1, 8, 6, unit: "ns", step: 1);
var delay = Knob("gate delay", 1, 4, 2, unit: "ns", step: 1);
Live([width, delay], v =>
{
    var d = v.Whole(delay).Nanoseconds();
    GateNetwork.Nets(out var set, out var reset, out var q, out var p);
    GateNetwork latch = [new Gate(q, !(reset | p), d), new Gate(p, !(set | q), d)];
    var run = latch.Simulate((set, Waveform.Pulse(10.Nanoseconds(), v.Whole(width).Nanoseconds())), (reset, Waveform.Constant(false)));
    Console.WriteLine($"kept: {run[q].At(100.Nanoseconds())}");
    return run;
})
```

## The glitch of a multiplexer
Switching the select line can drop the output for a moment although both data inputs are 1.
level: further
kinds: interactive plot
tags: hazard, glitch, multiplexer, karnaugh, timing diagram
library: Logic.BooleanExpression, Circuits.GateNetwork, Circuits.Gate, Circuits.Waveform
expect: console "add (a AND b)"

```csharp
var width = Knob("select pulse", 3, 12, 8, unit: "ns", step: 1);
var inverter = Knob("inverter delay", 1, 6, 3, unit: "ns", step: 1);
BooleanExpression choose = "a AND NOT s OR b AND s";
Console.WriteLine($"hazard: {choose.FindHazards()[0]}");
Console.WriteLine($"without it: {choose.RemoveStaticHazards()}");
Live([width, inverter], v =>
{
    GateNetwork.Nets(out var a, out var b, out var s, out var na, out var nb, out var ns, out var y);
    GateNetwork mux =
    [
        new Gate(ns, !s, v.Whole(inverter).Nanoseconds()), new Gate(na, a & ns, 2.Nanoseconds()),
        new Gate(nb, b & s, 2.Nanoseconds()), new Gate(y, na | nb, 2.Nanoseconds()),
    ];
    var run = mux.Simulate((s, Waveform.Pulse(10.Nanoseconds(), v.Whole(width).Nanoseconds())),
        (a, Waveform.Constant(true)), (b, Waveform.Constant(true)));
    Console.WriteLine($"changes of the output: {run[y].Changes.Length}");
    return run;
})
```

## Short pulses that a gate swallows
With inertial delay a pulse shorter than the delay disappears, with transport delay it gets through.
level: further
kinds: interactive plot
tags: inertial delay, transport delay, pulse, simulation
library: Circuits.GateNetwork, Circuits.Gate, Circuits.Waveform, Circuits.SimulationOptions, Circuits.DelayModel, Logic.BooleanVariable
expect: panel "pulse width, gate delay"

```csharp
var width = Knob("pulse width", 1, 8, 2, unit: "ns", step: 1);
var delay = Knob("gate delay", 1, 6, 3, unit: "ns", step: 1);
Live([width, delay], v =>
{
    GateNetwork.Nets(out var a, out var y);
    GateNetwork buffer = [new Gate(y, a, v.Whole(delay).Nanoseconds())];
    (BooleanVariable, Waveform) pulse = (a, Waveform.Pulse(1.Nanoseconds(), v.Whole(width).Nanoseconds()));
    Console.WriteLine($"inertial: {buffer.Simulate(pulse)[y]}");
    var transport = buffer.Simulate(new SimulationOptions { Model = DelayModel.Transport }, pulse);
    Console.WriteLine($"transport: {transport[y]}");
    return transport;
})
```

## A longest path that is never used
Two multiplexers share their select line, so the longest path of the drawing can never carry a change.
level: advanced
tags: false path, critical path, timing analysis
library: Circuits.GateNetwork, Circuits.Gate
expect: console "longest path of the drawing: 14 ns"

```csharp
GateNetwork.Nets(out var a, out var s, out var slow, out var m, out var late, out var y);
GateNetwork net =
[
    new Gate(slow, a, 6.Nanoseconds()), new Gate(m, slow & s | a & !s, 1.Nanoseconds()),
    new Gate(late, m, 6.Nanoseconds()), new Gate(y, m & s | late & !s, 1.Nanoseconds()),
];
Console.WriteLine($"longest path of the drawing: {net.AnalyzeTiming().Delay.ToDuration().ToUnit(DurationUnit.Nanosecond).Value} ns");
net.TrueDelay()
```

## Critical path with letters
With letters as delays the longest path stays a maximum until numbers are inserted.
level: further
tags: critical path, propagation delay, slack
library: Core.Expressions.Expression, Circuits.GateNetwork, Circuits.Gate
expect: text "max(d + 1, e + 1)"

```csharp
var (d, e) = (Expression.Variable("d"), Expression.Variable("e"));
GateNetwork.Nets(out var a, out var b, out var u, out var w, out var y);
GateNetwork net = [new Gate(u, a, d), new Gate(w, b, e), new Gate(y, u & w, 1)];
var report = net.AnalyzeTiming();
Console.WriteLine($"for d = 2 and e = 5: {report.Delay.For(d.Is(2), e.Is(5))}");
report.Delay
```

## How fast may the clock be
Clock to output, logic delay and setup time add up to the smallest clock period.
level: further
kinds: interactive plot
tags: clock period, setup, hold, register
library: Circuits.GateNetwork, Circuits.Gate, Circuits.Register
expect: panel "setup, logic"

```csharp
var setup = Knob("setup", 0, 4, 1, unit: "ns", step: 1);
var logic = Knob("logic", 1, 8, 4, unit: "ns", step: 1);
Live([setup, logic], v =>
{
    GateNetwork.Nets(out var q, out var d);
    GateNetwork net = [new Gate(d, !q, v.Whole(logic).Nanoseconds())];
    var register = new Register("r", d, q) { ClockToOutput = 2.Nanoseconds() }
        .WithTiming(setup: v.Whole(setup).Nanoseconds(), hold: 1.Nanoseconds());
    var clock = net.AnalyzeClock(register);
    Console.WriteLine($"smallest period {(clock.MinimumPeriod.Value * 1_000_000_000).Simplify()} ns");
    Console.WriteLine($"highest frequency {(clock.MaximumFrequency! / 1_000_000).Simplify()} MHz");
    return LinePlot("smallest period (ns) over the logic delay (ns)", 1, 8, ("period", gate => 2 + gate + v.Whole(setup)), ("chosen", _ => 2 + v.Whole(logic) + v.Whole(setup)));
})
```

## A multiplexer in Verilog
The gates and their delays become a model that a hardware simulator can run.
level: first
tags: verilog, export, gates, hardware
library: Circuits.GateNetwork, Circuits.Gate
expect: text "module mux"

```csharp
GateNetwork.Nets(out var a, out var b, out var s, out var n, out var u, out var w, out var y);
GateNetwork mux = [new Gate(n, !s, 1.Nanoseconds()), new Gate(u, a & s, 2.Nanoseconds()), new Gate(w, b & n, 2.Nanoseconds()), new Gate(y, u | w, 1.Nanoseconds())];
mux.ToVerilog(new() { ModuleName = "mux", Delays = true }).Code
```

## A counter in VHDL
Two registers and their next state logic become one clocked process.
level: further
tags: VHDL, counter, registers, export
library: Circuits.GateNetwork, Circuits.Gate, Circuits.Register
expect: text "entity counter"

```csharp
GateNetwork.Nets(out var en, out var q0, out var q1, out var d0, out var d1);
GateNetwork next = [new Gate(d0, q0 ^ en, 1.Nanoseconds()), new Gate(d1, q1 ^ (q0 & en), 2.Nanoseconds())];
next.ToVhdl(new()
{
    ModuleName = "counter",
    Registers = [new Register("r0", d0, q0), new Register("r1", d1, q1)],
    Outputs = [q0.Name, q1.Name],
    Reset = "rst",
}).Code
```

## A test bench from the simulation
The expected values of the bench are the events that the exact simulation computes.
level: advanced
tags: test bench, VHDL, simulation
library: Circuits.GateNetwork, Circuits.Gate, Logic.HdlLanguage, Circuits.Waveform
expect: text "entity mux_tb"

```csharp
GateNetwork.Nets(out var a, out var b, out var s, out var n, out var u, out var w, out var y);
GateNetwork mux = [new Gate(n, !s, 1.Nanoseconds()), new Gate(u, a & s, 2.Nanoseconds()), new Gate(w, b & n, 2.Nanoseconds()), new Gate(y, u | w, 1.Nanoseconds())];
mux.ToTestBench(HdlLanguage.Vhdl, new() { ModuleName = "mux", Delays = true },
    (a, Waveform.Constant(true)), (b, Waveform.Constant(true)), (s, Waveform.Toggle(true, 10.Nanoseconds(), 20.Nanoseconds()))).Code
```
