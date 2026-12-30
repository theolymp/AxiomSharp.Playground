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
var trials = Knob("trials", 1, 40, 12, step: 1);
var percent = Knob("success", 5, 95, 30, unit: "%", step: 5);
Live([trials, percent], v =>
{
    var law = new BinomialDistribution(v.Whole(trials), v.Exact(percent) / 100);
    Console.WriteLine($"expected {v.Whole(trials) * v.Exact(percent) / 100} successes");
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
tags: bayes, beta, posterior
library: Statistics.BayesianInference
expect: text "2/3"

```csharp
var posterior = BayesianInference.BetaBinomialConjugate(1, 1, successes: 7, trials: 10);
Console.WriteLine($"variance {posterior.PosteriorVariance}");
posterior.PosteriorMean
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
