# Molecules and crystals
Electrons in rings and X-rays on lattices.

## Rings and the 4n+2 rule
The Hueckel levels of a ring, filled with electrons: closed shells make it aromatic.
level: further
kinds: interactive plot
tags: Hueckel, aromaticity, molecular orbitals
library: Chemistry.PiSystem, Chemistry.HuckelSolution
expect: panel "atoms in the ring, charge"

```csharp
var size = Knob("atoms in the ring", 3, 10, 5, step: 1);
var charge = Knob("charge", -2, 2, -1, step: 1);

Live([size, charge], v =>
{
    var solved = PiSystem.Ring(v.Whole(size)).Solve(v.Whole(charge));
    Console.WriteLine($"{solved.Electrons} pi electrons, {solved.Unpaired} unpaired: {solved.Rule}");
    return Drawing(solved.ToSvg());
})
```

## Why reflections go missing
Waves from the atoms of a cell cancel for some planes, so a powder pattern shows which cell it is.
level: advanced
kinds: interactive plot
tags: crystals, Bragg, X-ray diffraction, structure factor
library: Chemistry.Crystal, Chemistry.CrystalLattice, Chemistry.Scatterer, Chemistry.MillerIndex, Core.NumberSystems.Rational, Chemistry.BasisAtom
expect: panel "cell, second atom, cell edge"

```csharp
var cell = Choice("cell", "body-centred", "face-centred", "simple with two kinds");
var other = Knob("second atom", 0, 20, 10, step: 1);          // scattering strength, the corner atom has 10
var edge = Knob("cell edge", 0.25, 0.6, 0.4, unit: "nm", step: 0.01);

Live([cell, other, edge], v =>
{
    var corner = Scatterer.Of(10);
    var second = Scatterer.Of(v.Whole(other));
    Rational half = new(1, 2);
    BasisAtom[] basis = v.Option(cell) switch
    {
        "body-centred" => [corner.At(0, 0, 0), second.At(half, half, half)],
        "face-centred" => [corner.At(0, 0, 0), second.At(half, half, 0), second.At(half, 0, half), second.At(0, half, half)],
        _ => [corner.At(0, 0, 0), second.At(half, 0, 0)],
    };
    var crystal = new Crystal(CrystalLattice.Cubic(v.Exact(edge).Meters()), basis);
    var wavelength = new Rational(154, 1000).Nanometers();
    var first = crystal.Bragg(new(1, 0, 0), wavelength);
    Console.WriteLine($"plane (100): {first.Status}, structure factor {first.StructureFactor}");
    return Drawing(crystal.DiffractionSvg(wavelength, 3));
})
```
