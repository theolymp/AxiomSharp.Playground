# Describing data
Middle, spread and shape of a list of numbers, exactly.

## Middle of a sample
Mean, median and mode of eight values, all as exact numbers.
level: first
tags: mean, median, mode
library: Core.NumberSystems.Rational, Statistics.DescriptiveStatistics
expect: console "median 9/2"

```csharp
Rational[] data = [2, 4, 4, 4, 5, 5, 7, 9];
Console.WriteLine($"median {DescriptiveStatistics.Median(data)}, mode {string.Join(",", DescriptiveStatistics.Mode(data))}");
DescriptiveStatistics.Mean(data)
```

## One outlier moves the mean
Drag one value away and see the mean follow while the median stays.
level: first
kinds: interactive plot
tags: outlier, median, slider, robust
library: Core.NumberSystems.Rational, Statistics.DescriptiveStatistics
expect: panel "last value"

```csharp
var last = Knob("last value", 5, 100, 9, step: 1);
Live(last, v =>
{
    Rational[] data = [2, 4, 4, 4, 5, 5, 7, v.Exact(last)];
    var (mean, median) = (DescriptiveStatistics.Mean(data), DescriptiveStatistics.Median(data));
    Console.WriteLine($"mean {mean}, median {median}");
    return StemPlot("the values", ("value", data.Select((value, i) => ((double)i, value.ToDouble())).ToArray()));
})
```

## Quartiles and spread
The quarters of the data and the mean distance from the middle.
level: further
tags: quartile, spread, quantile
library: Core.NumberSystems.Rational, Statistics.DescriptiveStatistics
expect: console "quartiles 4 and 11/2"

```csharp
Rational[] data = [2, 4, 4, 4, 5, 5, 7, 9];
Console.WriteLine($"quartiles {DescriptiveStatistics.FirstQuartile(data)} and {DescriptiveStatistics.ThirdQuartile(data)}");
Console.WriteLine($"90 % quantile {DescriptiveStatistics.Quantile(data, 9.Over(10))}");
DescriptiveStatistics.MeanAbsoluteDeviation(data)
```

## Three kinds of average
The harmonic mean is the smallest and the arithmetic mean the largest.
level: further
tags: harmonic mean, geometric mean, average
library: Core.NumberSystems.Rational, Statistics.DescriptiveStatistics
expect: text "12/7"

```csharp
Rational[] values = [1, 2, 4];
Console.WriteLine($"geometric {DescriptiveStatistics.GeometricMean(values)}, arithmetic {DescriptiveStatistics.Mean(values)}");
DescriptiveStatistics.HarmonicMean(values)
```

## Differences of a series
The squares grow by odd numbers, which the first difference shows.
level: further
tags: time series, difference, autocorrelation
library: Core.NumberSystems.Rational, Statistics.TimeSeriesAnalysis
expect: text "[3, 5, 7, 9]"

```csharp
Rational[] squares = [1, 4, 9, 16, 25];
TimeSeriesAnalysis.DifferenceSeries(squares, 1)
```
