# Chance
Exact probabilities and what a few trials tell.

## Heads in four throws
The chance of at most two heads is eleven sixteenths.
level: first
tags: binomial, coin, probability
library: Statistics.BinomialDistribution
expect: text "11/16"

```csharp
var coin = new BinomialDistribution(4, 1.Over(2));
Console.WriteLine($"variance {coin.Variance}");
coin.CumulativeProbability(2)
```

## The shape of a binomial distribution
Change the number of trials and the chance of success.
level: first
kinds: interactive plot
tags: binomial, slider, distribution
library: Statistics.BinomialDistribution
expect: panel "trials, success"

```csharp
var trials = Number("trials", 1, 40, 12, step: 1);
var percent = Slider("success", 5, 95, 30, unit: "%", step: 5);
Live([trials, percent], v =>
{
    var law = new BinomialDistribution(v.Whole(trials), v.Exact(percent));
    Console.WriteLine($"expected {v.Whole(trials) * v.Exact(percent)} successes");
    return StemPlot("probability of k successes", ("p", Enumerable.Range(0, v.Whole(trials) + 1).Select(k => ((double)k, law.ProbabilityMass(k).ToDouble())).ToArray()));
})
```

## Waiting for the first six
The first six comes on the third throw with probability 25 out of 216.
level: further
tags: geometric distribution, dice, waiting
library: Statistics.GeometricDistribution
expect: text "25/216"

```csharp
var die = new GeometricDistribution(1.Over(6));
die.ProbabilityMass(3)
```

## Learning from trials
Seven successes in ten trials shift a flat belief towards two thirds.
level: further
kinds: interactive plot
tags: bayes, beta, posterior, prior
library: Statistics.BayesianInference
expect: panel "successes, failures, prior a, prior b"

```csharp
var hits = Number("successes", 0, 50, 7, step: 1);
var misses = Number("failures", 0, 50, 3, step: 1);
var alpha = Number("prior a", 1, 20, 1, step: 1);
var beta = Number("prior b", 1, 20, 1, step: 1);
Live([hits, misses, alpha, beta], v =>
{
    var (s, f, a, b) = (v.Whole(hits), v.Whole(misses), v.Whole(alpha), v.Whole(beta));
    var posterior = BayesianInference.BetaBinomialConjugate(a, b, successes: s, trials: s + f);
    Console.WriteLine($"posterior mean {posterior.PosteriorMean}, variance {posterior.PosteriorVariance}");
    Func<double, double> Density(int p, int q)
    {
        double Logs(int n) => Enumerable.Range(1, n - 1).Sum(k => Math.Log(k));
        var norm = Math.Exp(Logs(p + q) - Logs(p) - Logs(q));
        return u => norm * Math.Pow(u, p - 1) * Math.Pow(1 - u, q - 1);
    }
    return LinePlot("belief about the chance of success", 0, 1, ("prior", Density(a, b)), ("posterior", Density(a + s, b + f)));
})
```

## Where 95 percent end
The familiar factor 1.96 comes from the quantile of the normal curve.
level: further
tags: normal distribution, quantile, confidence
library: Statistics.NormalDistribution
expect: text "1.95996"

```csharp
NormalDistribution.Standard().Quantile(975.Over(1000)).ToDecimal()
```
