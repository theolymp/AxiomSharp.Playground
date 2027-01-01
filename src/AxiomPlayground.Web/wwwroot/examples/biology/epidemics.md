# Epidemics
Compartment models of an outbreak: how high the wave gets and how many it reaches.

## An epidemic from start to end
Contacts, duration and the share that starts decide the wave; its peak and the share ever infected follow exactly, without simulating.
level: first
kinds: interactive plot
tags: SIR, epidemic, peak, final size, herd immunity, reproduction number
library: Biology.Epidemic, Biology.SirModel, Biology.Rates, Biology.ReproductionNumber, Biology.EpidemicPeak, Biology.FinalSize, Core.NumberSystems.Rational, Biology.Compartment
expect: panel "contacts per day, infectious for, infected at the start"

```csharp
var contacts = Knob("contacts per day", 0.1, 1.5, 0.5, step: 0.05);
var lasting = Knob("infectious for", 2, 14, 6, unit: "d", step: 1);
var seeded = Knob("infected at the start", 0.1, 10, 1, unit: "%", step: 0.1);

Live([contacts, lasting, seeded], v =>
{
    var days = v.Whole(lasting);
    var start = v.Exact(seeded);
    var sir = Epidemic.Sir(Rates.Per(v.Exact(contacts), 1.Days()), Rates.Once(days.Days()));
    var reproduction = sir.Reproduction();
    var peak = sir.Peak(infected: start).Infected.EvaluateDouble();
    var reached = sir.FinalSize(infected: start).AttackedValue(6).ToDouble();
    Console.WriteLine($"one case infects {reproduction.Value} others; herd immunity from a share of {reproduction.HerdImmunityThreshold}");
    Console.WriteLine($"most infected at once: {100 * peak:F1} %");
    Console.WriteLine($"infected at some time: {100 * reached:F1} %");

    const int shown = 180;                        // days
    var run = sir.Equations.Compile<double>().Trajectory(shown * 86400.0,
        (sir.Susceptible, 1 - start.ToDouble()), (sir.Infectious, start.ToDouble()), (sir.Removed, 0));
    Func<double, double> Share(Compartment group) => day => run.At(day * 86400, group);
    return LinePlot("shares of the population over the days", 0, shown,
        ("susceptible", Share(sir.Susceptible)), ("infectious", Share(sir.Infectious)), ("removed", Share(sir.Removed)),
        ("peak", _ => peak), ("ever infected", _ => reached));
})
```
