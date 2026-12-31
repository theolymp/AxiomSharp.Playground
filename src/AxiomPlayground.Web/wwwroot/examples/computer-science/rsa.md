# RSA, the paper of 1978
Public-key encryption step by step: the key, why it works, and how careless use breaks it. Small numbers for looking at, never for protecting data.

## A key from two primes
Two primes give a public and a private key. Turn the message and watch it come back.
level: first
kinds: interactive plot
tags: rsa, primes, encryption, modular power
library: NumberTheory.NumberTheoryExtensions
expect: panel "message"

```csharp
var message = Knob("message", 2, 100000, 18537, step: 1);
Live(message, v =>
{
    BigInteger p = 1009, q = 2003, e = 17, m = v.Whole(message);
    var n = p * q;
    var d = e.ModInverse((p - 1) * (q - 1))!.Value;
    var secret = m.ModPow(e, n);
    Console.WriteLine($"public key n = {n}, e = {e}; private key d = {d}");
    Console.WriteLine($"encrypted {secret}, decrypted {secret.ModPow(d, n)}");
    // neighbouring messages land far apart
    var near = Enumerable.Range(0, 25).Select(i => ((double)i, (double)(m + i).ModPow(e, n))).ToArray();
    return StemPlot("encrypted values of this message and the next 24", ("encrypted", near));
})
```

## Every message comes back
All 187 messages of a tiny key are tried, including those that share a factor with it.
level: further
tags: rsa, fermat, chinese remainder theorem, exhaustive test
library: NumberTheory.NumberTheoryExtensions
expect: text "(23, True, 27)"

```csharp
BigInteger first = 11, second = 17, modulus = first * second, open = 7;
var hidden = open.ModInverse((first - 1) * (second - 1))!.Value;
var messages = Enumerable.Range(0, (int)modulus).Select(i => (BigInteger)i).ToArray();
// the private exponent, whether all came back, and how many share a factor with the modulus
(hidden, messages.All(m => m.ModPow(open, modulus).ModPow(hidden, modulus) == m), messages.Count(m => m.Gcd(modulus) != 1))
```

## The same message to three receivers
With the exponent 3 the secret can be read from three encrypted copies, and no key is broken for it.
level: further
tags: rsa, attack, broadcast, cube root, chinese remainder theorem
library: NumberTheory.ModularArithmetic, Core.NumberSystems.RationalMath
expect: text "26479"

```csharp
BigInteger[] keys = [1013 * 1439, 1163 * 1721, 1289 * 2063];
BigInteger secret = 26479;
var sent = keys.Select(n => secret.ModPow(3, n)).ToArray();
// the three remainders fix the cube itself, and its root is the message
var cube = ModularArithmetic.SolveCongruences(sent, keys)!.Residue;
RationalMath.IntegerRoot(cube, 3)
```

## Decrypting faster with the two primes
The owner of the key works with numbers of half the length and joins the two halves.
level: further
tags: rsa, chinese remainder theorem, speed
library: NumberTheory.ModularArithmetic
expect: text "(375, 510, 18537, 18537)"

```csharp
BigInteger first = 1009, second = 2003, hidden = 712241, encrypted = 413316;
var half1 = encrypted.ModPow(hidden % (first - 1), first);
var half2 = encrypted.ModPow(hidden % (second - 1), second);
// both halves, the joined message, and the direct way for comparison
(half1, half2, ModularArithmetic.SolveCongruences([half1, half2], [first, second])!.Residue, encrypted.ModPow(hidden, first * second))
```
