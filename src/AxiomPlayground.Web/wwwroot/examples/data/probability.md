# Probability
Random walks, queues and hidden states.

## Gambler's ruin
A random walk on 0, 1, 2, 3 stops at both ends: the exact chance to reach 3 from every start.
level: further
kinds:
tags: random walk, markov chain
library: Core.NumberSystems.Rational, Statistics.MarkovChain
expect: text "0, 1/3, 2/3, 1"

```csharp
var h = new Rational(1, 2);
var walk = new MarkovChain(new Rational[,] { { 1, 0, 0, 0 }, { h, 0, h, 0 }, { 0, h, 0, h }, { 0, 0, 0, 1 } });
Console.WriteLine($"expected steps: {string.Join(", ", walk.ExpectedAbsorptionTimes())}");
string.Join(", ", walk.HittingProbabilities(3))
```

## Waiting line with three counters
Five customers an hour, each counter serves two an hour: the exact mean number of people waiting.
level: advanced
tags: queue, waiting time
library: Statistics.Queues
expect: text "625/178"

```csharp
var queue = Queues.MMc(arrivalRate: 5, serviceRate: 2, servers: 3);
Console.WriteLine($"nobody there: {queue.EmptyProbability}");
queue.MeanInQueue
```

## Hidden states
A hidden Markov model: the most likely path behind the observations 0, 0, 1, 1 and their exact probability.
level: advanced
tags: hidden markov model
library: Core.NumberSystems.Rational, Statistics.HiddenMarkovModel
expect: text "11341/250000"

```csharp
Rational half = new(1, 2), tenth = new(1, 10);
var model = new HiddenMarkovModel([half, half], new[,] { { 9 * tenth, tenth }, { tenth, 9 * tenth } },
    new[,] { { 8 * tenth, 2 * tenth }, { 2 * tenth, 8 * tenth } });
int[] observed = [0, 0, 1, 1];
Console.WriteLine($"path: {string.Join(" ", model.Viterbi(observed).Path)}");
model.Likelihood(observed)
```
