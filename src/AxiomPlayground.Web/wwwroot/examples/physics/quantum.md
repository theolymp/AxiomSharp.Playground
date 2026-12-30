# Quantum
Spins, states and error correction, exact.

## Coupling two spins
The Clebsch-Gordan coefficient of two spins 1/2 in the singlet state, exactly.
level: advanced
tags: spin, clebsch-gordan
library: Core.NumberSystems.Rational, Quantum.AngularMomentum
expect: math "\sqrt{\frac{1}{2}} = \frac{1}{2} \cdot \sqrt{2}"

```csharp
var half = new Rational(1, 2);
AngularMomentum.ClebschGordan(half, half, half, -half, 0, 0)
```

## Correct a quantum error
The Steane code repairs an error on one of its seven qubits: the logical Z is +1 again.
level: advanced
tags: quantum error correction, qubit
library: Quantum.StabilizerCode, Quantum.PauliString
expect: text "1"

```csharp
var code = StabilizerCode.Steane7;
var state = code.Encode().Apply(PauliString.On(7, 3, 'Y'));
state.Apply(code.Correction(code.MeasureSyndrome(state))!);
state.Expectation(code.LogicalZ)
```
