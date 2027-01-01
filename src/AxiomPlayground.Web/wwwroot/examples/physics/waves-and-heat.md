# Waves, light and heat
Laws of optics, sound and gases with exact numbers.

## Where the image is
A thin lens puts the picture of a near object far behind itself.
level: first
kinds: interactive plot
tags: lens, optics, image distance
library: Physics.PhysicsFormulas, Physics.PhysicsFormulas+Optics, Physics.PhysicsVariables
expect: panel "object"

```csharp
var distance = Knob("object", 12, 100, 30, unit: "cm", step: 1);
Live(distance, v =>
{
    var image = PhysicsFormulas.Optics.ThinLens.Solve(PhysicsVariables.ImageDistance,
        PhysicsVariables.FocalLength.Is(10.Centimeters()), PhysicsVariables.ObjectDistance.Is(v.Quantity(distance)));
    Console.WriteLine($"image at {image.Evaluate() * 100} cm, magnification {-image.Evaluate() / v.Exact(distance)}");
    return LinePlot("image distance (cm) over object distance (cm), focal length 10 cm", 12, 100,
        ("image", o => 10 * o / (o - 10)), ("chosen", _ => 10 * v.Shown(distance) / (v.Shown(distance) - 10)));
})
```

## The siren that passes
A moving source sounds higher when it comes closer and lower when it leaves.
level: first
tags: doppler, sound, frequency
library: Physics.PhysicsFormulas, Physics.PhysicsFormulas+Waves, Physics.PhysicsVariables
expect: console "935/2 Hz"

```csharp
var law = PhysicsFormulas.Waves.DopplerMovingSource;
var (heard, sent) = (PhysicsVariables.ReceivedFrequency, PhysicsVariables.Frequency);
var (sound, source) = (PhysicsVariables.WaveSpeed, PhysicsVariables.SourceSpeed);
Console.WriteLine($"approaching: {law.Solve(heard, sent.Is(440.Hertz()), sound.Is(340.MetersPerSecond()), source.Is(20.MetersPerSecond()))}");
Console.WriteLine($"leaving: {law.Solve(heard, sent.Is(440.Hertz()), sound.Is(340.MetersPerSecond()), source.Is((-20).MetersPerSecond()))}");
```

## 22.4 litres of gas at rest
One mole at one atmosphere in 22.4 litres is just below 273 kelvin; the ideal gas law says how far.
level: further
tags: gas law, temperature, exact constants
library: Physics.PhysicsFormulas, Physics.PhysicsFormulas+Thermodynamics, Physics.PhysicalConstants, Physics.PhysicsVariables
expect: text "272.979"

```csharp
var temperature = PhysicsFormulas.Thermodynamics.IdealGas.Solve(PhysicsVariables.Temperature,
    PhysicsVariables.Pressure.Is(PhysicalConstants.StandardAtmosphere),
    PhysicsVariables.Volume.Is(22.4m.Liters()), PhysicsVariables.Amount.Is(1.Moles()));
Console.WriteLine($"gas constant {PhysicalConstants.GasConstant.ToDouble()}");
temperature.Evaluate().ToDecimal()
```

## The best a heat engine can do
The efficiency depends only on the two temperatures.
level: further
kinds: interactive plot
tags: carnot, efficiency, thermodynamics
expect: panel "hot side"

```csharp
var hot = Knob("hot side", 320, 1500, 500, unit: "K", step: 10);
Live(hot, v =>
{
    Console.WriteLine($"efficiency {PhysicsFormulas.Thermodynamics.CarnotEfficiency.Solve(PhysicsVariables.Efficiency, PhysicsVariables.ColdTemperature.Is(300.Kelvin()), PhysicsVariables.HotTemperature.Is(v.Quantity(hot)))}");
    return LinePlot("efficiency over the hot temperature (cold side 300 K)", 320, 1500,
        ("limit", h => 1 - 300 / h), ("chosen", _ => 1 - 300 / v[hot]));
})
```

## A pendulum needs a root
The period contains pi and a square root, so the digits are chosen explicitly.
level: further
tags: pendulum, period, digits
library: Physics.PhysicsFormulas, Physics.PhysicsFormulas+Oscillations, Physics.PhysicsVariables
expect: text "2.006409"

```csharp
var period = PhysicsFormulas.Oscillations.PendulumPeriod.Solve(PhysicsVariables.Period, PhysicsVariables.PendulumLength.Is(1.Meters()));
period.Value.Evaluate(15).ToDecimal()
```

## The energy of one light particle
Planck's constant is an exact number since it defines the kilogram.
level: further
tags: photon, planck, energy, constants
library: Physics.PhysicsFormulas, Physics.PhysicsFormulas+Optics, Physics.PhysicsVariables, Core.NumberSystems.Rational
expect: console "h ="

```csharp
var energy = PhysicsFormulas.Optics.PhotonEnergy.Solve(PhysicsVariables.Energy, PhysicsVariables.Frequency.Is(500.Terahertz()));
Console.WriteLine($"h = {PhysicalConstants.Planck.ToDouble()}");
energy.Evaluate().ToDecimal()
```

## Field of two charges
The fields of a positive and a negative charge add as vectors.
level: advanced
tags: coulomb, electric field, dipole
library: Units.Core.Quantity, Physics.VectorLaws, Physics.VectorQuantity
expect: text "1685165961/3906250000"

```csharp
var k = new Quantity(8_987_551_792, "N m^2/C^2");
var field = VectorLaws.FieldOfCharges(VectorQuantity.Of("m", 0, 4, 0), k, null,
    (new Quantity(1, "nC"), VectorQuantity.Of("m", -3, 0, 0)), (new Quantity(-1, "nC"), VectorQuantity.Of("m", 3, 0, 0)));
field
```

## Standing waves on a string
Only whole half waves fit between the two ends of a string.
level: first
kinds: interactive plot
tags: standing wave, string, modes
expect: panel "mode"

```csharp
var mode = Knob("mode", 1, 6, 2, step: 1);
Live(mode, v =>
{
    Console.WriteLine($"wavelength {2.Over(v.Whole(mode))} times the length");
    return LinePlot("shape of the string", 0, 1, ("swing", s => Math.Sin(v[mode] * Math.PI * s)), ("half a period later", s => -Math.Sin(v[mode] * Math.PI * s)));
})
```

## The clock pendulum
Which length swings once in the period you choose? The answer is exact, with pi squared below the line.
level: further
kinds: interactive plot
tags: pendulum, period, clock, length
library: Physics.PhysicsFormulas, Physics.PhysicsFormulas+Oscillations, Physics.PhysicsVariables
expect: panel "period"

```csharp
var period = Knob("period", 1, 5, 2, unit: "s", step: 1);
Live(period, v =>
{
    var length = PhysicsFormulas.Oscillations.PendulumPeriod.Solve(PhysicsVariables.PendulumLength, PhysicsVariables.Period.Is(v.Quantity(period)));
    Console.WriteLine($"length {length}, about {length.EvaluateDouble():F4} m");
    return LinePlot("length (m) over period (s)", 0, 5, ("length", t => 9.80665 * t * t / (4 * Math.PI * Math.PI)), ("chosen", _ => length.EvaluateDouble()));
})
```
