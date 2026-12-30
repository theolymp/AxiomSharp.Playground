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
var delay = Knob("gate delay", 1, 5, 2, step: 1);
Live(delay, v =>
{
    var d = v.Whole(delay);
    GateNetwork ring = [new Gate("a", "NOT c", d), new Gate("b", "NOT a", d), new Gate("c", "NOT b", d)];
    var run = ring.Simulate();
    Console.WriteLine($"period {run.Period}");
    return run;
})
```

## The glitch of a multiplexer
Switching the select line can drop the output for a moment although both data inputs are 1.
level: further
tags: hazard, glitch, multiplexer, karnaugh
library: Logic.BooleanExpression
expect: console "add (a AND b)"

```csharp
BooleanExpression mux = "a AND NOT s OR b AND s";
Console.WriteLine($"hazard: {mux.FindHazards()[0]}");
mux.RemoveStaticHazards()
```

## Short pulses that a gate swallows
With inertial delay a pulse shorter than the delay disappears, with transport delay it gets through.
level: further
kinds: interactive plot
tags: inertial delay, transport delay, pulse, simulation
library: Circuits.GateNetwork, Circuits.Gate, Circuits.Waveform, Circuits.SimulationOptions, Circuits.DelayModel
expect: panel "pulse width"

```csharp
var width = Knob("pulse width", 1, 6, 2, step: 1);
Live(width, v =>
{
    GateNetwork buffer = [new Gate("y", "a", 3)];
    var pulse = Waveform.Pulse(1, v.Whole(width));
    Console.WriteLine($"inertial: {buffer.Simulate(("a", pulse))["y"]}");
    var transport = buffer.Simulate(new SimulationOptions { Model = DelayModel.Transport }, ("a", pulse));
    Console.WriteLine($"transport: {transport["y"]}");
    return transport;
})
```

## A longest path that is never used
Two multiplexers share their select line, so the longest path of the drawing can never carry a change.
level: advanced
tags: false path, critical path, timing analysis
library: Circuits.GateNetwork, Circuits.Gate
expect: console "longest path of the drawing: 14"

```csharp
GateNetwork net =
[
    new Gate("slow", "a", 6), new Gate("m", "slow AND s OR a AND NOT s", 1),
    new Gate("late", "m", 6), new Gate("y", "m AND s OR late AND NOT s", 1),
];
Console.WriteLine($"longest path of the drawing: {net.AnalyzeTiming().Delay}");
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
GateNetwork net = [new Gate("u", "a", d), new Gate("v", "b", e), new Gate("y", "u AND v", 1)];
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
var setup = Knob("setup", 0, 4, 1, step: 1);
var logic = Knob("logic", 1, 8, 4, step: 1);
Live([setup, logic], v =>
{
    GateNetwork net = [new Gate("d", "NOT q", v.Whole(logic))];
    var clock = net.AnalyzeClock(new Register("r", "d", "q") { Setup = v.Whole(setup), Hold = 1, ClockToOutput = 2 });
    Console.WriteLine($"smallest period {clock.MinimumPeriod}");
    return LinePlot("smallest period over the logic delay", 1, 8, ("period", gate => 2 + gate + v[setup]), ("chosen", _ => 2 + v[logic] + v[setup]));
})
```

## A multiplexer in Verilog
The gates and their delays become a model that a hardware simulator can run.
level: first
tags: verilog, export, gates, hardware
library: Circuits.GateNetwork, Circuits.Gate
expect: text "module mux"

```csharp
GateNetwork mux = [new Gate("n", "NOT s", 1), new Gate("u", "a AND s", 2), new Gate("v", "b AND n", 2), new Gate("y", "u OR v", 1)];
mux.ToVerilog(new() { ModuleName = "mux", Delays = true }).Code
```

## A counter in VHDL
Two registers and their next state logic become one clocked process.
level: further
tags: VHDL, counter, registers, export
library: Circuits.GateNetwork, Circuits.Gate, Circuits.Register
expect: text "entity counter"

```csharp
GateNetwork next = [new Gate("d0", "q0 XOR en", 1), new Gate("d1", "q1 XOR (q0 AND en)", 2)];
next.ToVhdl(new() { ModuleName = "counter", Registers = [new Register("r0", "d0", "q0"), new Register("r1", "d1", "q1")], Outputs = ["q0", "q1"], Reset = "rst" }).Code
```

## A test bench from the simulation
The expected values of the bench are the events that the exact simulation computes.
level: advanced
tags: test bench, VHDL, simulation
library: Circuits.GateNetwork, Circuits.Gate, Logic.HdlLanguage, Circuits.Waveform, Core.Expressions.Condition+Constant
expect: text "entity mux_tb"

```csharp
GateNetwork mux = [new Gate("n", "NOT s", 1), new Gate("u", "a AND s", 2), new Gate("v", "b AND n", 2), new Gate("y", "u OR v", 1)];
mux.ToTestBench(HdlLanguage.Vhdl, new() { ModuleName = "mux", Delays = true },
    ("a", Waveform.Constant(true)), ("b", Waveform.Constant(true)), ("s", Waveform.Toggle(true, 10, 20))).Code
```
