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
