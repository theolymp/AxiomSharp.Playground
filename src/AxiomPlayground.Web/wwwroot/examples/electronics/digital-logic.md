# Digital logic
Truth tables and minimal circuits.

## Karnaugh map from minterms
Groups, the minimal sum of products and product of sums.
level: first
kinds: plot
tags: karnaugh, boolean, minterms
expect: plot "((NOT(a) AND NOT(c)) AND d)"

```ask
karnaugh 0,1,2,5,8,9,10 vars a,b,c,d
```

## Karnaugh map
The minimal sum of products of a four-variable function, drawn with its groups; Typst and LaTeX source to copy.
level: further
kinds: plot
tags: karnaugh, boolean, minimisation
library: Logic.KarnaughMap
expect: plot "((NOT(a) AND NOT(c)) AND d)"

```csharp
var map = KarnaughMap.From([0, 1, 2, 5, 8, 9, 10], variables: ["a", "b", "c", "d"]);
Console.WriteLine($"DNF: {map.MinimalDnf}");
Console.WriteLine($"CNF: {map.MinimalCnf}");
map
```

## A traffic light with a fault input
Move the step through the input word; the marked state and arrow follow. A fault makes yellow blink until repair.
level: first
kinds: interactive plot
tags: state machine, moore, traffic light
library: Logic.StateMachine
expect: panel "step, fault at step, repair at step"

```csharp
var step = Slider("step", 0, 9, 0, step: 1);
var failsAt = Slider("fault at step", 1, 9, 6, step: 1);
var repairedAt = Slider("repair at step", 2, 10, 8, step: 1);
var lamps = StateMachine.Moore(Stage.Stop,
    [(Stage.Stop, Light.Red), (Stage.Ready, Light.RedYellow), (Stage.Go, Light.Green), (Stage.Warn, Light.Yellow), (Stage.Blink, Light.Yellow), (Stage.Dark, Light.Off)],
    (Stage.Stop, Event.Tick, Stage.Ready), (Stage.Ready, Event.Tick, Stage.Go), (Stage.Go, Event.Tick, Stage.Warn), (Stage.Warn, Event.Tick, Stage.Stop),
    (Stage.Stop, Event.Fault, Stage.Blink), (Stage.Ready, Event.Fault, Stage.Blink), (Stage.Go, Event.Fault, Stage.Blink), (Stage.Warn, Event.Fault, Stage.Blink),
    (Stage.Blink, Event.Fault, Stage.Dark), (Stage.Dark, Event.Fault, Stage.Blink), (Stage.Blink, Event.Tick, Stage.Dark), (Stage.Dark, Event.Tick, Stage.Blink),
    (Stage.Blink, Event.Repair, Stage.Stop), (Stage.Dark, Event.Repair, Stage.Stop),
    (Stage.Stop, Event.Repair, Stage.Stop), (Stage.Ready, Event.Repair, Stage.Ready), (Stage.Go, Event.Repair, Stage.Go), (Stage.Warn, Event.Repair, Stage.Warn));
Live([step, failsAt, repairedAt], v =>
{
    var word = Enumerable.Range(1, 10).Select(i => i == v.Whole(repairedAt) ? Event.Repair : i == v.Whole(failsAt) ? Event.Fault : Event.Tick).ToArray();
    var run = lamps.Run(word);
    var now = v.Whole(step);
    Console.WriteLine($"input word: {string.Join(" ", word)}");
    Console.WriteLine($"after {now} steps: {run.States[now]}, shows {lamps.Output(run.States[now])}");
    return StateDiagram(lamps, run, now);
})
enum Stage { Stop, Ready, Go, Warn, Blink, Dark }
enum Light { Red, RedYellow, Green, Yellow, Off }
enum Event { Tick, Fault, Repair }
```

## From a state machine to flip-flops
A turnstile becomes equations and Verilog; change the encoding and the flip-flop.
level: further
kinds: interactive plot
tags: synthesis, flip-flop, verilog, encoding
library: Circuits.StateMachineSynthesis, Logic.StateEncoding, Logic.FlipFlop, Logic.StateMachine
expect: panel "encoding, flip-flop"

```csharp
var encoding = Choice<StateEncoding>("encoding");
var flipFlop = Choice<FlipFlop>("flip-flop");
var turnstile = StateMachine.Mealy(Arm.Locked,
    (Arm.Locked, Visitor.Coin, Arm.Open, Action.Unlock), (Arm.Locked, Visitor.Push, Arm.Locked, Action.Nothing),
    (Arm.Open, Visitor.Coin, Arm.Open, Action.Refund), (Arm.Open, Visitor.Push, Arm.Locked, Action.Lock));
Live([encoding, flipFlop], v =>
{
    var design = turnstile.Synthesize(v.Chosen<StateEncoding>(encoding), v.Chosen<FlipFlop>(flipFlop));
    Console.WriteLine(design.Equations);
    Console.WriteLine($"registers {design.Registers.Length}, unused codes {design.Equations.UnusedCodes.Length}");
    Console.WriteLine(design.ToVerilog().Code);
    return StateDiagram(turnstile);
})
enum Arm { Locked, Open }
enum Visitor { Coin, Push }
enum Action { Nothing, Unlock, Lock, Refund }
```

## Counting with a decision diagram
How many of six switches must be on? The diagram counts the assignments without listing them.
level: advanced
kinds: interactive plot
tags: bdd, counting, boolean
library: Logic.Bdd, Logic.BooleanVariable, Logic.BddSpace
expect: panel "switches that must be on"

```csharp
var need = Slider("switches that must be on", 1, 5, 3, step: 1);
var bits = new BooleanVariable[6];
for (var i = 0; i < 6; i++) bits[i] = new BooleanVariable("x" + (i + 1));
Live(need, v =>
{
    var atLeast = new Bdd[7];
    var space = new BddSpace(bits);
    atLeast[0] = space.True;
    for (var k = 1; k < 7; k++) atLeast[k] = space.False;
    foreach (var one in bits)
        for (var k = 6; k > 0; k--) atLeast[k] |= space.Of(one) & atLeast[k - 1];
    var f = atLeast[v.Whole(need)];
    Console.WriteLine($"{f.CountModels()} of 64 assignments, {f.NodeCount} nodes");
    return Drawing(f.ToSvg());
})
```

## A fault no test can find
The consensus term removes a glitch but hides one fault from every test pattern; switch it off.
level: advanced
kinds: interactive plot
tags: testing, stuck-at, redundancy
library: Circuits.GateNetwork, Logic.BooleanVariable, Circuits.Waveform
expect: panel "consensus term b c"

```csharp
var consensus = Switch("consensus term b c", true);
var first = new BooleanVariable("a"); var second = new BooleanVariable("b"); var third = new BooleanVariable("c"); var result = new BooleanVariable("y");
Live(consensus, v =>
{
    var net = GateNetwork.From(v.On(consensus) ? (first & second) | (!first & third) | (second & third) : (first & second) | (!first & third), result, 0);
    var set = net.TestSet();
    Console.WriteLine($"coverage {set.Coverage}, {set.Redundant.Length} faults no pattern can show");
    foreach (var fault in set.Redundant) Console.WriteLine($"redundant: {fault}");
    foreach (var pattern in set.Patterns) Console.WriteLine($"pattern: {pattern}");
    return net.Simulate((first, Waveform.Toggle(false, 40.Nanoseconds(), 80.Nanoseconds())), (second, Waveform.Constant(true)), (third, Waveform.Constant(true)));
})
```
