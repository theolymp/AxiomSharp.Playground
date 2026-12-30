# Statistics
Summaries and tests with exact values.

## Statistics
Mean, median, quartiles, variance and standard deviation of a data set.
level: first
tags: mean, median, standard deviation
expect: math "4"

```ask
statistics 2, 4, 4, 4, 5, 5, 7, 9
```

## A t-test with its steps
One-sample t-test; returning the captured solution shows each stage with typeset formulas.
level: further
kinds: steps
tags: t-test, hypothesis test, p-value
library: Core.Expressions.Steps, Statistics.StatisticalTests
expect: math "\quad p \approx 0.0474, \quad \text{reject } H_0"

```csharp
Steps.Capture(() => StatisticalTests.OneSampleTTest([10, 12, 14, 11, 13], 10))
```

## Exact permutation test
Two groups of three values: the difference of the means has the exact p-value 1/20.
level: further
kinds:
tags: permutation test, hypothesis test
library: Statistics.ExactTests, AlgebraicStructures.Permutation, Statistics.Alternative
expect: text "1/20"

```csharp
ExactTests.Permutation([1, 2, 3], [4, 5, 6], Alternative.Less).PValue
```
