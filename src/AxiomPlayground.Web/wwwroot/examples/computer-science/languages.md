# Machines and patterns
Finite automata and regular expressions: what they accept, how they count and when two of them agree.

## A word walks through the machine
Binary digits go in one by one; the state is the remainder, and the double ring says yes.
level: first
kinds: interactive plot
tags: finite automaton, divisibility, binary, state, time
library: Languages.AutomatonBuilder-1, Languages.FiniteAutomaton-1, Languages.State, Languages.AutomatonRun-1
expect: panel "divisor, number"

```csharp
var divisor = Knob("divisor", 2, 5, 3);
var number = Knob("number", 1, 63, 27);
Live([divisor, number], v =>
{
    int d = (int)v.Whole(divisor), value = (int)v.Whole(number);
    var builder = new AutomatonBuilder<char>('0', '1');
    var rest = Enumerable.Range(0, d).Select(r => builder.Add(accepting: r == 0, name: $"{r}")).ToList();
    builder.Start(rest[0]);
    for (var r = 0; r < d; r++)
    {
        builder[rest[r], '0'] = rest[2 * r % d];
        builder[rest[r], '1'] = rest[(2 * r + 1) % d];
    }
    var machine = builder.Build();
    var word = Convert.ToString(value, 2);
    var run = machine.Run(word);
    Console.WriteLine($"{value} is {word} in binary; {(run.Accepted ? "accepted" : "rejected")}, remainder {run.States[^1][0]}");

    ScenePoint At(int r, double radius = 1) => (radius * Math.Sin(2 * Math.PI * r / d), radius * Math.Cos(2 * Math.PI * r / d));
    var walk = run.States.Select(s => machine.States.IndexOf(s[0])).ToArray();
    var fixedShapes = new List<SceneShape>();
    foreach (var edge in machine.Transitions)
    {
        int from = machine.States.IndexOf(edge.From), to = machine.States.IndexOf(edge.To);
        var (a, b) = (At(from), At(to));
        if (from == to)
        {
            var c = At(from, 1.28);
            fixedShapes.Add(Path([.. Enumerable.Range(0, 25).Select(i => (ScenePoint)(c.X + 0.17 * Math.Cos(i * Math.PI / 12), c.Y + 0.17 * Math.Sin(i * Math.PI / 12)))], pale: true));
            var label = At(from, 1.58);
            fixedShapes.Add(Note(label, $"{edge.Symbol}"));
            continue;
        }
        double dx = b.X - a.X, dy = b.Y - a.Y, length = Math.Sqrt(dx * dx + dy * dy), ux = dx / length, uy = dy / length;
        // arrows to the right of the line, so that there and back stay apart
        ScenePoint start = (a.X + 0.2 * ux + 0.05 * uy, a.Y + 0.2 * uy - 0.05 * ux), end = (b.X - 0.2 * ux + 0.05 * uy, b.Y - 0.2 * uy - 0.05 * ux);
        fixedShapes.Add(Arrow(start, end));
        fixedShapes.Add(Note((a.X + 0.4 * dx + 0.17 * uy, a.Y + 0.4 * dy - 0.17 * ux), $"{edge.Symbol}"));
    }
    foreach (var state in machine.States)
    {
        var r = machine.States.IndexOf(state);
        fixedShapes.Add(Mass(At(r), 0.13, Ink.Plain, pale: true));
        if (machine.AcceptingStates.Contains(state))
            fixedShapes.Add(Path([.. Enumerable.Range(0, 33).Select(i => (ScenePoint)(At(r).X + 0.18 * Math.Cos(i * Math.PI / 16), At(r).Y + 0.18 * Math.Sin(i * Math.PI / 16)))]));
        fixedShapes.Add(Note(At(r), state.Name));
    }
    return Animate(word.Length + 1, t =>
    {
        var i = Math.Min(word.Length - 1, (int)t);
        var share = t >= word.Length ? 1 : Math.Min(1, (t - i) / 0.8);
        ScenePoint p = At(walk[i]), q = At(walk[i + 1]);
        return [.. fixedShapes, Mass((p.X + share * (q.X - p.X), p.Y + share * (q.Y - p.Y)), 0.08, Ink.Orange),
            Curve("digits read", Math.Min(word.Length, i + Math.Floor(share)))];
    }, title: $"reading {word}", framesPerSecond: 10);
})
```

## From a pattern to the smallest machine
The k-th letter from the end: easy to guess for a machine with choices, expensive without them.
level: further
kinds: interactive plot
tags: regular expression, subset construction, minimisation, state diagram
library: Languages.Regular, Languages.RegularExpression-1, Languages.FiniteAutomaton-1, Languages.Minimization-1
expect: panel "from the end"

```csharp
var place = Knob("from the end", 1, 5, 2);
var (zero, one) = (Regular.Letter('0'), Regular.Letter('1'));
var any = zero + one;
Live(place, v =>
{
    var k = (int)v.Whole(place);
    var pattern = any.Star() * one * any.Power(k - 1);
    var guessing = pattern.ToAutomaton();
    var smallest = guessing.Minimize().Automaton;
    Console.WriteLine($"pattern {pattern}");
    Console.WriteLine($"{guessing.States.Length} states with choices, {smallest.States.Length} without: it has to remember the last {k} digits");
    return StateDiagram(k <= 3 ? smallest : guessing);
})
```

## Are two patterns the same?
If not, the machine names the shortest word that only one of them accepts.
level: further
kinds: interactive plot
tags: regular expression, equivalence, counterexample
library: Languages.Regular, Languages.RegularExpression-1, Languages.FiniteAutomaton-1, Languages.LanguageComparison-1
expect: panel "left, right"

```csharp
var (a, b) = (Regular.Letter('a'), Regular.Letter('b'));
var patterns = new[] { (a * b).Star() * a, a * (b * a).Star(), (a.Star() * b).Star() * a.Star(), (a + b).Star(), (a.Star() * b.Star()).Star(), (a * a + b).Star() };
string[] names = [.. patterns.Select(p => p.ToString())];
var left = Choice("left", names);
var right = Choice("right", [names[1], names[0], names[2], names[3], names[4], names[5]]);
Live([left, right], v =>
{
    var one = patterns[Array.IndexOf(names, v.Option(left))].ToAutomaton();
    var two = patterns[Array.IndexOf(names, v.Option(right))].ToAutomaton();
    var comparison = one.EquivalentTo(two);
    if (comparison.Holds)
        Console.WriteLine("the same language");
    else
    {
        var word = string.Concat(comparison.Counterexample!.Value);
        Console.WriteLine($"different: \"{word}\" is accepted only by the {(one.Accepts(word) ? "left" : "right")} one");
    }
    return StateDiagram(one.Minimize().Automaton);
})
```

## Words without a long run of ones
Count them exactly, however long, and see by which factor they grow with every letter.
level: further
kinds: interactive plot
tags: counting words, Fibonacci, generating function, growth rate
library: Languages.AutomatonBuilder-1, Languages.FiniteAutomaton-1, Languages.State, Languages.WordGeneratingFunction, Core.Expressions.Expression
expect: panel "longest run, length"

```csharp
var run = Knob("longest run", 1, 4, 1);
var letters = Knob("length", 1, 300, 100);
var x = Expression.Variable("x");
Live([run, letters], v =>
{
    int k = (int)v.Whole(run), n = (int)v.Whole(letters);
    var builder = new AutomatonBuilder<char>('0', '1');
    var ones = Enumerable.Range(0, k + 1).Select(i => builder.Add(accepting: true, name: $"{i}")).ToList();
    builder.Start(ones[0]);
    for (var i = 0; i <= k; i++)
    {
        builder[ones[i], '0'] = ones[0];
        if (i < k) builder[ones[i], '1'] = ones[i + 1];
    }
    var machine = builder.Build();
    Console.WriteLine($"{machine.CountWords(n)} words of length {n}");
    Console.WriteLine($"generating function {machine.GeneratingFunction().Value(x)}");
    var growth = machine.GrowthRate();
    Console.WriteLine($"growth per letter {growth.EvaluateDouble():0.000000}");
    return StateDiagram(machine);
})
```

## A random word that never stutters
Every word of the wanted length is equally likely: the machine counts before it chooses.
level: first
kinds: interactive plot
tags: random word, password, uniform, counting
library: Languages.AutomatonBuilder-1, Languages.FiniteAutomaton-1, Languages.State
expect: panel "length, seed"

```csharp
var length = Knob("length", 4, 40, 12);
var seed = Knob("seed", 0, 100, 7);
const string letters = "abc";
var builder = new AutomatonBuilder<char>(letters);
var start = builder.Add(accepting: true, name: "-");
var after = letters.Select(c => builder.Add(accepting: true, name: $"{c}")).ToList();
builder.Start(start);
for (var i = 0; i < letters.Length; i++)
{
    builder[start, letters[i]] = after[i];
    for (var j = 0; j < letters.Length; j++)
        if (i != j) builder[after[i], letters[j]] = after[j];
}
var machine = builder.Build();
Live([length, seed], v =>
{
    int n = (int)v.Whole(length);
    var word = string.Concat(machine.RandomWord(n, new Random((int)v.Whole(seed)))!.Value);
    Console.WriteLine(word);
    Console.WriteLine($"one of {machine.CountWords(n)} words without a doubled letter");
    return StateDiagram(machine);
})
```

## A grammar draws the tree
The same word, read once with an ambiguous grammar and once with terms and factors: only the second has one tree.
level: further
kinds: interactive plot
tags: context-free grammar, derivation tree, ambiguity, precedence, parsing
library: Languages.Nonterminal, Languages.GrammarBuilder-1, Languages.Grammar-1, Languages.ParseTree-1
expect: panel "grammar, word"

```csharp
var grammar = Choice("grammar", "precedence", "ambiguous");
var word = Choice("word", "x+x*x", "x*x+x", "(x+x)*x", "x+x+x+x", "x*(x+x*x)");
var (sum, term, factor) = (Nonterminal.New("E"), Nonterminal.New("T"), Nonterminal.New("F"));
var layered = new GrammarBuilder<char>();
layered[sum] = [[sum, '+', term], [term]];
layered[term] = [[term, '*', factor], [factor]];
layered[factor] = [['(', sum, ')'], ['x']];
var flat = new GrammarBuilder<char>();
flat[sum] = [[sum, '+', sum], [sum, '*', sum], ['(', sum, ')'], ['x']];
var (ordered, loose) = (layered.Build(sum), flat.Build(sum));

Live([grammar, word], v =>
{
    var parsed = (v.Option(grammar) == "precedence" ? ordered : loose).Parse(v.Option(word));
    Console.WriteLine($"{v.Option(word)}: {parsed.Trees} derivation tree(s)");
    return TreePlot(parsed.Tree!);
})
```

## A Turing machine counts
The head walks to the end of a binary number and carries or borrows on the way back; scrub through the steps.
level: further
kinds: interactive plot
tags: Turing machine, tape, binary, increment, computability
library: Languages.TuringBuilder-1, Languages.TuringMachine-1, Languages.State, Languages.HeadMove, Languages.TuringConfiguration-1
expect: panel "task, number"

```csharp
var task = Choice("task", "add one", "subtract one");
var number = Knob("number", 1, 63, 23, step: 1);

Live([task, number], v =>
{
    var adding = v.Option(task) == "add one";
    var builder = new TuringBuilder<char>('_');
    var (walk, back, done) = (builder.Add(name: "walk"), builder.Add(name: adding ? "carry" : "borrow"), builder.Add(accepting: true, name: "done"));
    foreach (var digit in "01")
        builder[walk, digit] = (digit, HeadMove.Right, walk);
    builder[walk, '_'] = ('_', HeadMove.Left, back);
    var (passes, stops) = adding ? ('1', '0') : ('0', '1');
    builder[back, passes] = (stops, HeadMove.Left, back);
    builder[back, stops] = (passes, HeadMove.Stay, done);
    if (adding) builder[back, '_'] = ('1', HeadMove.Stay, done);

    var input = Convert.ToString(v.Whole(number), 2);
    var steps = builder.Build(walk).Trace(input).ToArray();
    var result = string.Concat(steps[^1].Tape).Trim('_');
    Console.WriteLine($"{input} becomes {result}: {Convert.ToInt32(result, 2)}, after {steps.Length - 1} steps");

    // the digits are drawn as lines, nine points each, so that a cell can change; a blank shrinks to its middle
    ScenePoint[] Digit(char symbol, int cell) => [.. Enumerable.Range(0, 9).Select(i => symbol switch
    {
        '0' => (ScenePoint)(cell + 0.2 * Math.Sin(i * Math.PI / 4), 0.28 * Math.Cos(i * Math.PI / 4)),
        '1' => i == 0 ? (cell - 0.14, 0.12) : (cell + 0.04, i == 1 ? 0.3 : i == 2 ? 0.3 - 0.58 : -0.28),
        _ => (cell, 0.0),
    })];
    var states = new[] { walk, back, done };

    var first = steps.Min(s => s.Start);
    var last = steps.Max(s => s.Start + s.Tape.Length - 1);
    return Animate(steps.Length, t =>
    {
        var now = steps[Math.Min((int)t, steps.Length - 1)];
        var shapes = new List<SceneShape>();
        for (var cell = first; cell <= last; cell++)
        {
            var at = cell - now.Start;
            var symbol = at >= 0 && at < now.Tape.Length ? now.Tape[at] : '_';
            shapes.Add(Path([(cell - 0.45, -0.45), (cell + 0.45, -0.45), (cell + 0.45, 0.45), (cell - 0.45, 0.45), (cell - 0.45, -0.45)], pale: true));
            shapes.Add(Path(Digit(symbol, cell), Ink.Blue));
        }
        shapes.Add(Arrow((now.Head, 1.5), (now.Head, 0.6), Ink.Orange));
        for (var i = 0; i < states.Length; i++)
            shapes.Add(Note((first + 2.0 * i + 0.5, -1.3), states[i].Name));
        shapes.Add(Mass((first + 2.0 * Array.IndexOf(states, now.State) + 0.5, -1.75), 0.14, Ink.Orange));
        shapes.Add(Curve("steps", Math.Min((int)t, steps.Length - 1)));
        return [.. shapes];
    }, title: $"{input}, {v.Option(task)}", framesPerSecond: 4);
})
```

## How many ways to read a sum
Without rules of precedence every order of carrying out the signs is a tree of its own: the count depends only on how many signs there are.
level: first
kinds: interactive plot
tags: ambiguity, Catalan numbers, parsing, derivation tree, context-free grammar
library: Languages.Nonterminal, Languages.GrammarBuilder-1, Languages.Grammar-1, Languages.ParseTree-1
expect: panel "plus signs, times signs"

```csharp
var plus = Knob("plus signs", 0, 4, 2, step: 1);
var times = Knob("times signs", 0, 3, 1, step: 1);
var sum = Nonterminal.New("E");
var rules = new GrammarBuilder<char>();
rules[sum] = [[sum, '+', sum], [sum, '*', sum], ['1']];
var grammar = rules.Build(sum);

Live([plus, times], v =>
{
    var word = "1" + string.Concat(Enumerable.Repeat("+1", v.Whole(plus))) + string.Concat(Enumerable.Repeat("*1", v.Whole(times)));
    var parsed = grammar.Parse(word);
    Console.WriteLine($"{word} can be read in {parsed.Trees} way(s); one of them:");
    return TreePlot(parsed.Tree!);
})
```
