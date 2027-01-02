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
library: Core.Expressions.Var, Core.Expressions.Fn, Core.NumberSystems.Rational, Statistics.ChannelCapacity
expect: panel "m"

```csharp
var flips = Knob("m", 3, 50, 12, step: 1);
Live(flips, v =>
{
    var p = 1.Over(v.Whole(flips));
    var r = Var.New();              // how often a 1 is sent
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
library: Core.Expressions.Var, Core.Expressions.Fn, Core.NumberSystems.Rational, Calculus.Limits
expect: console "2705053"

```csharp
var W = Var.New();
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

## A code tree from your letters
Common letters get short words: the Huffman tree of a text, with two, three or four code digits.
level: further
kinds: interactive plot
tags: huffman, entropy, compression, code tree
library: Statistics.DiscreteSource-1, Statistics.HuffmanCode-1, Visualization.CommunicationPlots
expect: panel "text, digits"

```csharp
var text = Choice("text", "mississippi", "abracadabra", "engineering", "she sells sea shells");
var digits = Number("digits", 2, 4, 2, step: 1);

Live([text, digits], v =>
{
    var message = v.Option(text).ToCharArray();
    var source = DiscreteSource.FromSample<char>(message);
    var code = source.Huffman(v.Whole(digits));
    var bits = code.Encode(message).Length;
    Console.WriteLine($"{message.Length} letters become {bits} digits, mean {code.MeanLength} per letter");
    Console.WriteLine($"entropy {source.EntropyValue(6).ToDouble():F3} bits per letter");
    return Drawing(CommunicationPlots.Tree(code));
})
```

## Repairing flipped bits on a trellis
A convolutional code sends two bits for each one; the Viterbi path through the trellis finds the message again.
level: advanced
kinds: interactive plot
tags: convolutional code, viterbi, trellis, error correction
library: AlgebraicStructures.ConvolutionalCode, AlgebraicStructures.TrellisDecoding-1, Visualization.CommunicationPlots
expect: panel "first flipped bit, second flipped bit, third flipped bit"

```csharp
var first = Knob("first flipped bit", 0, 19, 2, step: 1);
var second = Knob("second flipped bit", 0, 19, 9, step: 1);
var third = Knob("third flipped bit", -1, 19, -1, step: 1);            // -1 flips nothing

Live([first, second, third], v =>
{
    var code = ConvolutionalCode.Of([0, 1, 2], [0, 2]);
    int[] message = [1, 0, 1, 1, 0, 0, 1, 0];
    var received = code.Encode(message).ToArray();
    foreach (var i in new[] { v.Whole(first), v.Whole(second), v.Whole(third) }.Where(i => i >= 0).Distinct())
        received[i] ^= 1;
    var decoded = code.Decode(received);
    Console.WriteLine($"sent    {string.Concat(message)}");
    Console.WriteLine($"decoded {string.Concat(decoded.Message)}, {decoded.Metric} bits corrected" + (decoded.IsUnique ? "" : ", a tie"));
    Console.WriteLine($"any two paths differ in at least {code.FreeDistance} bits");
    return Drawing(CommunicationPlots.Trellis(code, decoded));
})
```

## A constellation in noise
Received points scatter around the symbols, and the bit error rate says how often one lands in the wrong cell.
level: advanced
kinds: interactive plot
tags: modulation, QAM, PSK, noise, bit error rate
library: Statistics.Constellation, Statistics.SignalToNoise, Visualization.CommunicationPlots
expect: panel "modulation, Eb/N0 in dB, points per symbol"

```csharp
var kind = Choice("modulation", "16-QAM", "QPSK", "8-PSK", "BPSK");
var ratio = Knob("Eb/N0 in dB", 0, 20, 10, step: 1);
var points = Knob("points per symbol", 10, 150, 60, step: 10);

Live([kind, ratio, points], v =>
{
    var symbols = v.Option(kind) switch
    {
        "16-QAM" => Constellation.SquareQam(16),
        "QPSK" => Constellation.Qpsk,
        "8-PSK" => Constellation.PhaseShift(8),
        _ => Constellation.Bpsk,
    };
    var noise = SignalToNoise.PerBitDecibels(v.Whole(ratio));
    Console.WriteLine($"bit error rate {symbols.BitErrorRate(noise, digits: 4)}");
    return CommunicationPlots.Scatter(symbols, noise, v.Whole(points));
})
```

## Two decoders for a sparse code
Flipping the worst bits gives up sooner than passing probabilities along the graph.
level: advanced
kinds: interactive plot
tags: LDPC, bit flipping, belief propagation, error correction
library: AlgebraicStructures.LdpcCode, AlgebraicStructures.LdpcDecoding, Core.NumberSystems.Rational
expect: panel "errors, noise pattern"

```csharp
var errors = Number("errors", 0, 12, 4, step: 1);
var pattern = Knob("noise pattern", 1, 20, 1, step: 1);

Live([errors, pattern], v =>
{
    var code = LdpcCode.ArrayCode(13, 3, 6);
    var received = new int[code.Length];                              // the zero word is a codeword
    var random = new Random(v.Whole(pattern));
    foreach (var i in Enumerable.Range(0, code.Length).OrderBy(_ => random.Next()).Take(v.Whole(errors))) received[i] = 1;
    var flip = code.BitFlip(received);
    var belief = code.SumProduct(received, new Rational(1, 20));
    Console.WriteLine($"bit flipping: {flip.Status} after {flip.Iterations} rounds, {flip.Word.Sum()} wrong bits left");
    Console.WriteLine($"sum-product:  {belief.Status} after {belief.Iterations} rounds, {belief.Word.Sum()} wrong bits left");

    IEnumerable<SceneShape> Row(IReadOnlyList<int> word, double y, string name) =>
        word.Select((bit, i) => (SceneShape)Mass((8 * (i % 39), y - 9 * (i / 39)), bit == 0 ? 2 : 4, bit == 0 ? Ink.Plain : Ink.Orange, pale: bit == 0))
            .Prepend(Note((30, y + 10), name));
    return Scene([.. Row(received, 100, "received"), .. Row(flip.Word, 60, "bit flipping"), .. Row(belief.Word, 20, "sum-product")], title: "the 78 bits");
})
```
