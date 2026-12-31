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
