# Climate and waves
A planet that can be warm or frozen under the same sun, and waves that feel the ground.

## Two climates under one sun
Ice reflects sunlight, so the balance of absorbed and radiated power can hold at three temperatures, two of them stable.
level: further
kinds: interactive plot
tags: energy balance, ice albedo, hysteresis, stability, equilibrium
library: Earth.Albedo, Earth.EnergyBalance, Earth.ClimateEquilibrium, Earth.HysteresisLoop, Core.NumberSystems.Rational
expect: panel "solar constant, ice reflects"

```csharp
var sun = Knob("solar constant", 1100, 1500, 1300, step: 10);
var ice = Knob("ice reflects", 35, 75, 60, unit: "%", step: 1);
var emissivity = new Rational(61, 100);

Live([sun, ice], v =>
{
    var solar = v.Whole(sun);
    var albedo = Albedo.Ramp(new Rational(v.Whole(ice), 100), new Rational(3, 10), 250.Kelvin(), 280.Kelvin());
    var planet = new EnergyBalance(solar, albedo, emissivity);
    foreach (var climate in planet.Equilibria(8))
        Console.WriteLine($"{climate.Temperature.Evaluate().ToDouble():F2} K, {climate.Stability}");
    if (planet.Hysteresis() is { } loop)
        Console.WriteLine($"two stable climates between {loop.Lower.SolarConstant.Evaluate().ToDouble():F0} and {loop.Upper.SolarConstant.Evaluate().ToDouble():F0} W/m2");

    var radiation = EnergyBalance.StefanBoltzmannConstant.Evaluate(20).ToDouble() * emissivity.ToDouble();
    double cold = albedo.Cold.ToDouble(), warm = albedo.Warm.ToDouble();
    return LinePlot("power per square metre over the temperature in kelvin", 220, 310,
        ("absorbed sunlight", t => solar * (1 - (cold + (warm - cold) * Math.Clamp((t - 250) / 30, 0, 1))) / 4),
        ("radiated heat", t => radiation * t * t * t * t));
})
```

## A wave runs into shallow water
The same ten-second swell gets shorter and slower as the water gets shallower, and the water itself moves in flat loops.
level: advanced
kinds: interactive plot
tags: water wave, dispersion, group velocity, orbit, animation
library: Earth.WaterWave, Earth.WaveLimit
expect: panel "period, depth"

```csharp
var period = Knob("period", 5, 15, 10, unit: "s", step: 1);
var depth = Knob("depth", 2, 60, 20, unit: "m", step: 2);

Live([period, depth], v =>
{
    var h = (double)v.Whole(depth);
    var wave = WaterWave.FromPeriod(v.Whole(period), v.Whole(depth).Meters(), digits: 8);
    double length = wave.Length.Evaluate().ToDouble(), seconds = wave.Period.Evaluate().ToDouble();
    var deep = wave.DeepWaterLimit(6);
    var shallow = wave.ShallowWaterLimit(6);
    Console.WriteLine($"length {length:F1} m, crests move {wave.PhaseSpeed.Evaluate().ToDouble():F2} m/s, energy {wave.GroupSpeed.Evaluate().ToDouble():F2} m/s");
    Console.WriteLine($"deep water formula: {100 * deep.RelativeError.ToDouble():F1} % off; shallow water formula: {100 * shallow.RelativeError.ToDouble():F1} % off");

    double k = 2 * Math.PI / length, omega = 2 * Math.PI / seconds, height = Math.Min(3, h / 4);
    const double width = 200;
    // the heights are drawn twice as large as the distances
    ScenePoint At(double x, double z) => (x, 2 * z);
    return Animate(seconds, t =>
    {
        var shapes = new List<SceneShape>
        {
            Path([At(0, -h), At(width, -h)]),
            Path([.. Enumerable.Range(0, 81).Select(i => At(width * i / 80, height * Math.Cos(k * width * i / 80 - omega * t)))], Ink.Blue),
        };
        foreach (var x in new[] { 30.0, 80, 130, 180 })
            foreach (var share in new[] { 0.15, 0.5, 0.85 })
            {
                var z = -share * h;
                var across = height * Math.Cosh(k * (z + h)) / Math.Sinh(k * h);
                var up = height * Math.Sinh(k * (z + h)) / Math.Sinh(k * h);
                var phase = k * x - omega * t;
                shapes.Add(Path([.. Enumerable.Range(0, 25).Select(i => At(x + across * Math.Cos(i * Math.PI / 12), z + up * Math.Sin(i * Math.PI / 12)))], pale: true));
                shapes.Add(Mass(At(x - across * Math.Sin(phase), z + up * Math.Cos(phase)), 1.2, Ink.Orange));
            }
        return [.. shapes];
    }, title: $"{length:F0} m long, over {h:F0} m of water", framesPerSecond: 20);
})
```

## A balloon climbs through thinner air
Temperature falls by the lapse rate, and the pressure follows from it: the colder the layer, the faster the air thins out.
level: further
kinds: interactive plot
tags: atmosphere, air pressure, lapse rate, altitude, ideal gas
library: Earth.AtmosphereLayer, Core.NumberSystems.Rational
expect: panel "ground temperature, lapse rate"

```csharp
var ground = Knob("ground temperature", 240, 310, 288, unit: "K", step: 2);
var lapse = Knob("lapse rate", 0, 9.8, 6.5, unit: "K/km", step: 0.1);

Live([ground, lapse], v =>
{
    var layer = new AtmosphereLayer(101_325, v.Whole(ground), v.Quantity(lapse), new Rational(29, 1000));
    var levels = Enumerable.Range(0, 12).Select(i => 1000 * i).ToArray();
    var pressure = levels.Select(h => layer.PressureAt(h.Meters()).Evaluate().ToDouble() / 100).ToArray();
    var temperature = levels.Select(h => layer.TemperatureAt(h.Meters()).Evaluate().ToDouble()).ToArray();
    Console.WriteLine($"on the ground: {pressure[0]:F0} hPa, {temperature[0]:F1} K");
    Console.WriteLine($"at 11 km: {pressure[^1]:F0} hPa, {temperature[^1]:F1} K");

    // the ticks on the left are the heights where half and a third of the ground pressure are left
    var marks = new[] { 2, 3 }.Select(part =>
    {
        var i = Array.FindIndex(pressure, p => p < pressure[0] / part);
        var height = i - 1 + (pressure[i - 1] - pressure[0] / part) / (pressure[i - 1] - pressure[i]);
        return Path([(-4, height), (-2.5, height)], Ink.Orange);
    }).ToArray();
    return Animate(8, t =>
    {
        var km = 11 * t / 8;
        var i = Math.Min((int)km, 10);
        double At(double[] values) => values[i] + (km - i) * (values[i + 1] - values[i]);
        var size = 0.4 * Math.Cbrt(pressure[0] / At(pressure));
        return [Path([(-6, 0), (6, 0)]), Path([(-4, 0), (-4, 11)], pale: true), .. marks,
            Path([.. Enumerable.Range(0, 25).Select(n => (ScenePoint)(size * Math.Cos(n * Math.PI / 12), km + size * Math.Sin(n * Math.PI / 12)))], Ink.Blue),
            Curve("pressure in hPa", At(pressure)), Curve("temperature in K", At(temperature))];
    }, title: "the balloon swells as the air gets thinner");
})
```
