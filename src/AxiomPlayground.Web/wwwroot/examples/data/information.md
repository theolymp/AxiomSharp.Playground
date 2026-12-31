# Information and coding
Entropy, channels and error correction.

## Entropy and Huffman code
For the probabilities 1/2, 1/4, 1/4 the Huffman code reaches the entropy of 3/2 bits exactly.
level: further
tags: entropy, huffman, compression
library: Core.NumberSystems.Rational, Statistics.InformationMeasures
expect: text "3/2"

```csharp
Rational[] p = [new(1, 2), new(1, 4), new(1, 4)];
Console.WriteLine($"entropy: {InformationMeasures.Entropy(p).Evaluate(EvaluationContext.Empty)} bits");
InformationMeasures.HuffmanCode(p).ExpectedLength
```

## Capacity of a noisy channel
A Z-channel that loses every second 1 still carries log2(5/4) bits per symbol.
level: further
tags: channel capacity, noise
library: Statistics.ChannelCapacity, Core.NumberSystems.Rational
expect: math "\frac{\ln\left(\frac{5}{4}\right)}{\ln 2}"

```csharp
ChannelCapacity.ZChannel(new Rational(1, 2))
```

## Repair a transmission error
The Hamming code [7, 4] finds and corrects one flipped bit.
level: further
tags: error correction, hamming code
library: AlgebraicStructures.LinearCode-1, AlgebraicStructures.FiniteField
expect: text "1 0 1 1 0 1 0"

```csharp
var code = LinearCode<int>.Hamming(new FiniteField(2), 3);
var received = code.Encode([1, 0, 1, 1]).ToArray();
Console.WriteLine($"sent:     {string.Join(" ", received)}");
received[2] ^= 1;
Console.WriteLine($"received: {string.Join(" ", received)}");
Console.WriteLine($"minimum distance: {code.MinimumDistance()}");
string.Join(" ", code.SyndromeDecode(received).Codeword)
```

## How much does an answer tell
One answer is right a times as often as the other: the entropy stays exact, with its logarithms.
level: further
tags: entropy, bits, logarithm
library: Core.NumberSystems.Rational, Statistics.InformationMeasures
expect: math "\frac{\ln 3}{\ln 2} - \frac{2}{3}"

```csharp
var a = 2;                                     // try 1: a fair coin, one whole bit
var h = InformationMeasures.Entropy([new Rational(a, a + 1), new Rational(1, a + 1)]);
Console.WriteLine($"about {h.Evaluate(30):F6} bits");
h
```

## Coding two readings at once
One of k readings is rare: coding pairs brings the mean length per reading down towards the entropy.
level: further
tags: source coding, blocks, huffman, entropy
library: Core.NumberSystems.Rational, Statistics.InformationMeasures
expect: text "53/72"

```csharp
var k = 6;
var rare = 1.Over(k);
Rational[] one = [1 - rare, rare];
Rational[] two = [.. from first in one from second in one select first * second];
Console.WriteLine($"one at a time: {InformationMeasures.HuffmanCode(one).ExpectedLength} bit per reading");
Console.WriteLine($"entropy: about {InformationMeasures.Entropy(one).Evaluate(30):F6} bits");
InformationMeasures.HuffmanCode(two).ExpectedLength / 2
```

## The best input for a noisy channel
A channel flips one bit in m: the curve of the mutual information peaks where both inputs are equally likely.
level: advanced
kinds: interactive
tags: channel capacity, mutual information, derivative, logarithm
library: Core.Expressions.Expression, Core.Expressions.Fn, Core.NumberSystems.Rational, Statistics.ChannelCapacity
expect: panel "m"

```csharp
var flips = Knob("m", 3, 50, 12, step: 1);
Live(flips, v =>
{
    var p = 1.Over(v.Whole(flips));
    var r = Expression.Variable("r");              // how often a 1 is sent
    var q = r * (1 - p) + (1 - r) * p;             // how often a 1 arrives
    var output = -q * Fn.Log2(q) - (1 - q) * Fn.Log2(1 - q);
    var capacity = ChannelCapacity.BinarySymmetric(p);
    var noise = 1 - capacity.Evaluate(30);         // the entropy of the noise does not depend on r
    // the derivative of output - noise in r is (1 - 2p) log2((1 - q)/q)
    var best = Fn.Log((1 - q) / q, 2).Solve(r);
    Console.WriteLine($"best input: r = {string.Join(", ", best.Solutions)}");
    Console.WriteLine($"capacity: about {capacity.Evaluate(30):F6} bits per symbol");
    var information = Numeric(output - noise, r);
    return LinePlot("mutual information in bits over the share r of ones", 0.001, 0.999, ("I(r)", information));
})
```

## A wider band has a ceiling
With noise in proportion to the bandwidth W, the capacity of a channel stays finite as W grows.
level: advanced
tags: channel capacity, gaussian noise, bandwidth, limit
library: Core.Expressions.Expression, Core.Expressions.Fn, Core.NumberSystems.Rational, Calculus.Limits
expect: console "2705053"

```csharp
var W = Expression.Variable("W");
Rational density = 1_875_000;                      // signal power over noise density, in hertz
var limit = Limits.LimitAtInfinity(W * Fn.Log2(1 + density / W), W);
Console.WriteLine($"about {limit.Symbolic!.Evaluate(30):F1} bits per second");
limit.Symbolic
```

## Words of the Hamming code by weight
Counting the code words by their number of ones gives one polynomial, and no word other than zero has fewer than three ones.
level: advanced
kinds: interactive plot
tags: hamming code, weight enumerator, error correcting code, bar chart
library: AlgebraicStructures.LinearCode-1, AlgebraicStructures.FiniteField
expect: panel "check bits"

```csharp
var checks = Knob("check bits", 2, 4, 3, step: 1);
Live(checks, v =>
{
    var code = LinearCode<int>.Hamming(new FiniteField(2), v.Whole(checks));
    Console.WriteLine($"{code.Length} bits, {code.Dimension} of them data: {code.WeightEnumerator(x, y)}");
    var counts = code.WeightDistribution();
    return StemPlot("number of code words over their weight",
        ("code words", counts.Select((count, weight) => ((double)weight, (double)count)).ToArray()));
})
```
