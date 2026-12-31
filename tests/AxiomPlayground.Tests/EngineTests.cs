using AxiomPlayground.Engine;
using Xunit;

namespace AxiomPlayground.Tests;

public class EngineTests
{
    private readonly QueryEngine _engine = new();

    private static string Math(QueryResult r, string title)
    {
        Assert.False(r.IsError, r.Error);
        return r.Pods.Single(p => p.Title == title).Latex!;
    }

    [Fact]
    public void IrrationalAndComplexEigenvaluesAreShown()
    {
        // lambda^2 - lambda - 1 has the roots (1 +- sqrt 5)/2; the rotation by a right angle has +-i
        Assert.Contains(@"\sqrt{5}", Math(_engine.Run("eigenvalues [[1, 1], [1, 0]]"), "Eigenvalues"));
        Assert.Equal(@"\lambda = -i,\quad \lambda = i", Math(_engine.Run("eigenvalues [[0, -1], [1, 0]]"), "Eigenvalues"));
        Assert.Contains(@"\sqrt[3]", Math(_engine.Run("eigenvalues [[0, 0, 1], [1, 0, 1], [0, 1, 0]]"), "Eigenvalues"));
    }

    [Theory]
    [InlineData("sum binom(n,k) from k = 0 to n", "= 2^{n}")]
    [InlineData("sum k binom(n,k) from k = 0 to n", @"2^{n - 1} \cdot n")]
    [InlineData("sum C(n, k)^2 from k = 0 to n", @"\left(2 n\right)!")]
    public void BinomialSumsHaveClosedForms(string input, string expected) => Assert.Contains(expected, Math(_engine.Run(input), "Closed form"));

    [Fact]
    public void BinomialSumWithNumbersIsAdded() => Assert.Contains("= 32", Math(_engine.Run("sum binom(5,k) from k = 0 to 5"), "Sum"));

    [Fact]
    public void RecurrenceOfTheCentralBinomialSum()
    {
        // S(n) = (2n)!/n!^2 satisfies (n + 1) S(n + 1) = (4n + 2) S(n)
        var tex = Math(_engine.Run("recurrence binom(n,k)^2"), "Recurrence of order 1");
        Assert.Contains("S(n + 1)", tex);
        Assert.Contains(@"-4 \cdot n - 2", tex);
        Assert.True(_engine.Run("recurrence k^2").IsError);
    }

    [Theory]
    [InlineData("integrate x^2 y over [0,1] x [0,2]")]
    [InlineData("integrate x^2 y for x from 0 to 1, y from 0 to 2")]
    [InlineData("integrate x^2 y over x in [0,1], y in [0,2]")]
    public void BoxIntegralIsExactWithAnEstimate(string input)
    {
        var r = _engine.Run(input);
        Assert.Contains(@"\frac{2}{3}", Math(r, "Exact value (iterated integral)"));
        Assert.Contains("standard error", Math(r, "Quasi-Monte Carlo estimate"));
    }

    [Fact]
    public void WrongIteratedIntegralIsNotShown()
    {
        var r = _engine.Run("integrate e^(-x^2-y^2) over [0,1] x [0,1]");
        Assert.False(r.IsError, r.Error);
        Assert.DoesNotContain(r.Pods, p => p.Latex?.EndsWith("= 0", StringComparison.Ordinal) == true);
    }

    [Fact]
    public void DerivativeOfXSquaredHasLatexResult()
    {
        var r = _engine.Run("derivative of x^3");
        Assert.False(r.IsError, r.Error);
        Assert.Contains("3", r.Pods[0].Latex);
    }

    [Fact]
    public void IntegralGivesAntiderivative()
    {
        var r = _engine.Run("integrate x^2");
        Assert.False(r.IsError, r.Error);
        Assert.Contains("+ C", r.Pods[0].Latex);
    }

    [Fact]
    public void QuadraticHasTwoSolutions()
    {
        var r = _engine.Run("solve x^2 - 5x + 6 = 0");
        Assert.False(r.IsError, r.Error);
        var solutions = r.Pods[0].Latex!;
        Assert.Contains("x = 2", solutions);
        Assert.Contains("x = 3", solutions);
    }

    [Fact]
    public void FactorX4Minus1()
    {
        var r = _engine.Run("factor x^4 - 1");
        Assert.False(r.IsError, r.Error);
        Assert.Contains("x^{2} + 1", r.Pods[0].Latex!.Replace("x ^ 2", "x^{2}").Replace("x^2", "x^{2}"));
    }

    [Fact]
    public void PlotProducesSvg()
    {
        var r = _engine.Run("plot sin x from 0 to 2pi");
        Assert.False(r.IsError, r.Error);
        Assert.StartsWith("<svg", r.Pods[0].Svg);
        Assert.Contains("<path", r.Pods[0].Svg);
    }

    [Fact]
    public void ExactArithmeticStaysExact()
    {
        var r = _engine.Run("1/3 + 1/4 + 1/5");
        Assert.False(r.IsError, r.Error);
        Assert.Contains("47", r.Pods[0].Latex);
    }

    [Fact]
    public void ExpandMultipliesOutPowersOfSums()
    {
        var r = _engine.Run("expand (x+1)^3");
        Assert.False(r.IsError, r.Error);
        Assert.Contains("x^{3} + 3 x^{2} + 3 x + 1", r.Pods[0].Latex);   // binomial theorem: 1, 3, 3, 1
        Assert.DoesNotContain("(x + 1)^{3}", r.Pods[0].Latex!.Split('=')[1]);   // binomial theorem: 1, 3, 3, 1
    }

    [Fact]
    public void ExponentialUsesExpFunctionSoDerivativeHasNoLogarithm()
    {
        var r = _engine.Run("derivative of e^x");
        Assert.False(r.IsError, r.Error);
        Assert.DoesNotContain(@"\ln", r.Pods[0].Latex);
    }

    [Fact]
    public void BadInputIsAnErrorCardNotAnException()
    {
        var r = _engine.Run("integrate ((");
        Assert.True(r.IsError);
    }

    [Theory]
    [InlineData("sum k^2 from k = 1 to 10", "= 385")]                       // 10*11*21/6
    [InlineData("sum of k for k from 1 to 100", "= 5050")]                  // 100*101/2
    [InlineData("sum k, k = 1..4", "= 10")]                                 // 1+2+3+4
    [InlineData("∑_(k=1)^5 k x", "= 15 x")]                                 // (1+...+5) x
    [InlineData("sum k! from k = 1 to 4", "= 33")]                          // 1+2+6+24
    [InlineData("sum k from 5 to 1", "= 0")]                                // empty range
    [InlineData("sum 1/n^2 from n = 1 to infinity", @"\pi^{2}")]            // Basel: pi^2/6
    [InlineData("sum_{n=0}^{infinity} 1/2^n", "= 2")]                       // geometric, 1/(1-1/2)
    [InlineData("sum 2^n/n! from 0 to inf", "= e^{2}")]                     // exponential series
    [InlineData("sum 2^n/n! from 0 to inf", "n!")]
    [InlineData("sum (-1)^(n+1)/n from n = 1 to infinity", @"\ln 2")]       // alternating harmonic series
    [InlineData("lim x->0 sin(x)/x", "= 1")]
    [InlineData("lim_{x->0} (1 - cos x)/x^2", @"= \frac{1}{2}")]            // cos x = 1 - x^2/2 + ...
    [InlineData("limit as x -> 0 of sin(x)/x", "= 1")]
    [InlineData("limit of sin(x)/x at 0", "= 1")]
    [InlineData("limit 1/x as x -> 0 from the right", @"0^{+}")]
    [InlineData("limit of 1/x at infinity", "= 0")]
    [InlineData("dy/dx = y, y(0) = 1", "y = e^{x}")]
    [InlineData("y' = y with y(0) = 2", "y = 2 e^{x}")]
    [InlineData("y'(x) = y(x); y(0) = 3", "y = 3 e^{x}")]
    [InlineData("solve the differential equation y' = y with initial condition y(0) = 4", "y = 4 e^{x}")]
    [InlineData("d^2y/dx^2 + y = 0 where y(0) = 0 and y'(0) = 1", @"y = \sin x")]
    [InlineData("determinant of the matrix [[1, 2], [3, 4]]", @"\det A = -2")]
    [InlineData("det([[1, 2], [3, 4]])", @"\det A = -2")]
    [InlineData("[[1, 2], [3, 4]]^-1", @"A^{-1} = \begin{pmatrix} -2 & 1")]
    [InlineData("eigenvalues of [[2, 1], [1, 2]]", @"\lambda = 3")]
    public void NaturalInputForms(string input, string expected)
    {
        var r = _engine.Run(input);
        Assert.False(r.IsError, r.Error);
        Assert.Contains(expected, string.Join("\n", r.Pods.Select(p => p.Latex)));
    }

    [Theory]
    // [[1,2],[3,4]] [[0,1],[1,0]] swaps the columns
    [InlineData("[[1, 2], [3, 4]] * [[0, 1], [1, 0]]", @"= \begin{pmatrix} 2 & 1 \\ 4 & 3 \end{pmatrix}")]
    [InlineData("[[0, 1], [1, 0]] [[1, 2], [3, 4]]", @"= \begin{pmatrix} 3 & 4 \\ 1 & 2 \end{pmatrix}")]
    [InlineData("[[1, 2], [3, 4]] + [[1, 0], [0, 1]]", @"= \begin{pmatrix} 2 & 2 \\ 3 & 5 \end{pmatrix}")]
    [InlineData("2 [[1, 2], [3, 4]] - [[1, 0], [0, 1]]", @"= \begin{pmatrix} 1 & 4 \\ 6 & 7 \end{pmatrix}")]
    [InlineData("[[2, 4]] / 2", @"= \begin{pmatrix} 1 & 2 \end{pmatrix}")]
    [InlineData("[[1, 1], [0, 1]]^5", @"= \begin{pmatrix} 1 & 5 \\ 0 & 1 \end{pmatrix}")]
    [InlineData("([[1, 1], [0, 1]]^-1)^2", @"= \begin{pmatrix} 1 & -2 \\ 0 & 1 \end{pmatrix}")]
    [InlineData("det([[1, 2], [3, 4]] * [[2, 0], [0, 2]])", "= -8")]          // (-2) * 4
    [InlineData("det([[1, 2], [3, 4]])^2", "= 4")]
    [InlineData("det [[1, 2], [3, 4]]^2", "= 4")]                             // det(A^2)
    [InlineData("3 det [[1, 2], [3, 4]]", "= -6")]
    [InlineData("trace [[1, 2], [3, 4]]", "= 5")]
    [InlineData("rank([[1, 2], [3, 4]] - [[0, 0], [2, 2]])", "= 1")]
    [InlineData("the inverse of [[2, 0], [0, 4]] * [[1, 0], [0, 1]]", @"\frac{1}{4}")]
    [InlineData("transpose([[1, 2]]) * [[1, 2]]", @"= \begin{pmatrix} 1 & 2 \\ 2 & 4 \end{pmatrix}")]
    [InlineData("eigenvalues of [[1, 0], [0, 1]] + [[1, 1], [1, 1]]", @"\lambda = 3")]
    [InlineData("[[x, 0], [0, 1]] * [[x, 0], [0, 1]]", "x^{2}")]
    public void MatrixArithmetic(string input, string expected)
    {
        var r = _engine.Run(input);
        Assert.False(r.IsError, r.Error);
        Assert.Contains(expected, string.Join("\n", r.Pods.Select(p => p.Latex)));
        Assert.NotNull(r.Pods.First(p => p.Kind == PodKind.Math).Typst);
    }

    [Theory]
    [InlineData("product k from k = 1 to 5", "= 120")]
    [InlineData("prod_{k=2}^{10} (1 - 1/k^2)", @"\frac{11}{20}")]             // (n+1)/(2n)
    [InlineData("product(k, k, 1, 4)", "= 24")]
    [InlineData("∏ k! from k = 1 to 3", "= 12")]                              // 1*2*6
    [InlineData("product (x + k) from k = 1 to 2", "x + 2")]
    [InlineData("product k from 3 to 1", "= 1")]
    [InlineData("sum(k, k, 1, 10)", "= 55")]
    public void FiniteProducts(string input, string expected)
    {
        var r = _engine.Run(input);
        Assert.False(r.IsError, r.Error);
        Assert.Contains(expected, r.Pods[0].Latex);
    }

    [Theory]
    [InlineData("product k from k = 1 to n", "n!")]
    [InlineData("product (1 - 1/k^2) from k = 2 to n", @"\left(1 - \frac{1}{k^{2}}\right)")]
    [InlineData("product k+1/2 from k = 1 to n", "!")]
    [InlineData("product (2k-1)/(2k) from k = 1 to n", @"\left(2 n\right)!")]
    [InlineData("product 3k+1 from k = 1 to n", @"\Gamma")]
    [InlineData("product x^k from k = 1 to n", "x^{")]
    [InlineData("product (k-3)/k from k = 1 to n", "= 0")]
    [InlineData("product k from k = 1 to n - 1", "!")]
    public void ProductWithSymbolicUpperBound(string input, string expected)
    {
        var r = _engine.Run(input);
        Assert.False(r.IsError, r.Error);
        Assert.Contains(expected, r.Pods[0].Latex);
        Assert.DoesNotContain("operatorname", r.Pods[0].Latex);
        Assert.DoesNotContain("q_upper", string.Join(" ", r.Pods.Select(p => p.Latex)));
        Assert.NotNull(r.Pods[0].Typst);
        Assert.Contains(r.Pods, p => p.Title == "Valid for");
    }

    [Theory]
    [InlineData("product (1 - 1/k^2) from k = 2 to infinity", @"\frac{1}{2}", "converges")]
    [InlineData("product (1 - 1/(4k^2)) from k = 1 to infinity", @"\pi", "converges")]
    [InlineData("product k(5k+3)/((5k+1)(5k+2)/5) from k = 1 to infinity", @"\Gamma", "converges")]
    [InlineData("product (1 - 4/k^2) from k = 1 to infinity", "= 0", "A factor is 0")]
    [InlineData("product (1 + 1/k^2) from k = 1 to infinity", @"\sinh", "converges")]
    [InlineData("product (1 + 1/k) from k = 1 to infinity", null, "grows without bound")]
    [InlineData("product (k+1)/(2k+1) from k = 1 to infinity", "= 0", "diverges to 0")]
    [InlineData("product -(k^2+1)/k^2 from k = 1 to infinity", null, "alternate in sign")]
    public void InfiniteProductValues(string input, string? value, string note)
    {
        var r = _engine.Run(input);
        Assert.False(r.IsError, r.Error);
        Assert.Contains(note, string.Join("\n", r.Pods.Select(p => p.Text)));
        var pod = r.Pods.FirstOrDefault(p => p.Kind == PodKind.Math && p.Title == "Value of the product");
        if (value is null) { Assert.Null(pod); return; }
        Assert.Contains(value, pod!.Latex);
        Assert.NotNull(pod.Typst);
    }

    [Theory]
    [InlineData("sum(k, k, 1, n)", @"\frac{1}{2} n \left(n + 1\right)")]
    [InlineData("sum k^2 from k = 1 to n", @"\frac{1}{3} n")]
    [InlineData("sum_{k=0}^{n} 2^k", @"2^{n + 1} - 1")]
    [InlineData("sum 1 from k = 3 to n", "n - 2")]
    public void SumWithSymbolicUpperBound(string input, string expected)
    {
        var r = _engine.Run(input);
        Assert.False(r.IsError, r.Error);
        Assert.Contains(expected, r.Pods[0].Latex);
        Assert.NotNull(r.Pods[0].Typst);
    }

    // the engine shows a closed form only if it agrees with adding the terms one by one
    [Theory]
    [InlineData("k", 1)]
    [InlineData("k^3", 0)]
    [InlineData("k^5", 4)]
    [InlineData("k (k + 1)", -3)]
    [InlineData("k 2^k", 1)]
    [InlineData("k^2 (1/2)^k", 2)]
    [InlineData("(-1)^k k", -2)]
    public void ClosedFormsExistForPolynomialsAndPowers(string term, int from)
    {
        var r = _engine.Run($"sum {term} from k = {from} to n");
        Assert.False(r.IsError, r.Error);
    }

    [Theory]
    [InlineData("sum 1/(k(k+1)) from k = 1 to n", "1")]                  // telescoping: 1 - 1/(n+1)
    [InlineData("sum k k! from k = 1 to n", @"\left(n + 1\right)!")]       // (n+1)! - 1
    [InlineData("sum a k from k = 1 to n", "a")]
    [InlineData("sum n k from k = 1 to n + 1", "n")]                      // the bound letter is also a parameter
    [InlineData("sum cos(pi k) from k = 0 to n", "-1")]                   // cos(pi k) = (-1)^k
    public void MoreSumsWithSymbolicUpperBound(string input, string expected)
    {
        var r = _engine.Run(input);
        Assert.False(r.IsError, r.Error);
        Assert.Contains(expected, r.Pods[0].Latex);
        Assert.DoesNotContain("factorial", r.Pods[0].Latex);
        Assert.DoesNotContain("q_upper", string.Join(" ", r.Pods.Select(p => p.Latex)));
        Assert.NotNull(r.Pods[0].Typst);
    }

    [Fact]
    public void SymbolicFrequencyListsTheMultiplesOfTwoPi()
    {
        var r = _engine.Run("sum cos(a k) from k = 1 to n");
        Assert.False(r.IsError, r.Error);
        var special = Assert.Single(r.Pods, p => p.Title == "Special case");
        Assert.Contains(@"a \in 2\pi\mathbb{Z}", special.Latex);
        Assert.EndsWith("= n", special.Latex);
        Assert.NotNull(special.Typst);
    }

    [Fact]
    public void ParameterBaseListsConditionAndSpecialCase()
    {
        var r = _engine.Run("sum x^k from k = 1 to n");
        Assert.False(r.IsError, r.Error);
        var valid = r.Pods.Single(p => p.Title == "Valid for").Latex!;
        Assert.Contains(@"n \ge 0", valid);
        Assert.Contains(@"x \ne 1", valid);
        var special = r.Pods.Single(p => p.Title == "Special case");
        Assert.StartsWith("x = 1", special.Latex);
        Assert.EndsWith("= n", special.Latex);
        Assert.NotNull(special.Typst);
    }

    [Fact]
    public void TwoParameterBasesGiveThreeSpecialCases()
    {
        var r = _engine.Run("sum x^k + y^k from k = 1 to n");
        Assert.False(r.IsError, r.Error);
        Assert.Equal(3, r.Pods.Count(p => p.Title == "Special case"));
    }

    [Theory]
    [InlineData("sum k/a from k = 1 to n", @"a \ne 0")]
    [InlineData("sum x^(k-1) from k = 1 to n", @"x \ne 0")]
    [InlineData("sum k from k = 1 to n - 1", @"n \ge 1")]                  // the empty sum at n - 1 = 0
    public void ClosedFormConditions(string input, string expected)
    {
        var r = _engine.Run(input);
        Assert.False(r.IsError, r.Error);
        Assert.Contains(expected, r.Pods.Single(p => p.Title == "Valid for").Latex);
    }

    [Fact]
    public void NumericBaseHasNoSpecialCase()
    {
        var r = _engine.Run("sum sqrt(2)^k from k = 1 to n");
        Assert.False(r.IsError, r.Error);
        Assert.DoesNotContain(r.Pods, p => p.Title == "Special case");
    }

    [Fact]
    public void DivergentSeriesAndNonSquareMatrixSayWhy()
    {
        Assert.Contains("diverges", _engine.Run("sum 1/n from 1 to infinity").Pods[0].Text);
        Assert.Contains(_engine.Run("det [[1, 2, 3], [4, 5, 6]]").Pods, p => p.Text?.Contains("square") == true);
    }

    [Theory]
    [InlineData("sum k", "range")]
    [InlineData("sum 1/n from 1 to n", "other than the summation variable")]
    [InlineData("sum sin(k)/k from k = 1 to n", "no closed form")]
    [InlineData("sum k! from k = 1 to n", "no closed form")]
    [InlineData("sum sin(k^2) from k = 1 to n", "no closed form")]
    [InlineData("sum k from 1 to 2n", "possibly plus a whole number")]
    [InlineData("product sin(k) + 2 from k = 1 to n", "no closed form")]
    [InlineData("product 1/(k-3) from k = 1 to n", "no closed form")]
    [InlineData("product 2^k from k = 1 to infinity", "rational function")]
    [InlineData("product (1 + x/k) from k = 1 to infinity", "only contain the product variable")]
    [InlineData("product 1/(k-3) from k = 1 to infinity", "cannot be evaluated")]
    [InlineData("product k", "range")]
    [InlineData("product 1/k from 0 to 3", "not defined at k = 0")]
    [InlineData("product k from 1 to 5000", "at most")]
    [InlineData("sum 1/n from 0 to 5", "not defined at n = 0")]
    [InlineData("sum 1/n^2 from 0 to infinity", "start the sum later")]
    [InlineData("sum x^n from 0 to infinity", "only contain the summation variable")]
    [InlineData("sum 1+2+...+n from 1 to 3", "general term")]
    [InlineData("sum k from 1 to 1000000", "at most")]
    [InlineData("limit sin x", "tends to")]
    [InlineData("y' + y", "'=' sign")]
    [InlineData("y' = y, y(0)", "Conditions look like")]
    [InlineData("[[1, 2], [3, 4]] + [[1, 2, 3]]", "same size")]
    [InlineData("[[1, 2], [3, 4]] * [[1, 2]]", "columns")]
    [InlineData("[[1, 2], [3, 4]] + 1", "matrix and a number")]
    [InlineData("1 / [[1, 2], [3, 4]]", "inverse")]
    [InlineData("[[1, 2], [2, 4]]^-2", "singular")]
    [InlineData("[[1, 2, 3]]^2", "square")]
    [InlineData("[[1, 2], [3, 4]]^(1/2)", "whole number")]
    [InlineData("[[1, 2], [3, 4]] x = [[1], [2]]", "Equations")]
    [InlineData("exp([[1, 2], [3, 4]])", "not supported")]
    [InlineData("[[1, 2], [3, 4]] times [[1, 2], [3, 4]]", "times")]
    [InlineData("det [[1, 2], [3, 4]", "brackets")]
    [InlineData("det [[1, 2], [3]]", "same number of entries")]
    public void UnsupportedInputGetsAClearMessage(string input, string expected)
    {
        var r = _engine.Run(input);
        Assert.True(r.IsError);
        Assert.Contains(expected, r.Error);
    }

    [Fact]
    public void ShareLinkRoundTrips()
    {
        var state = new ShareState("nb", "integrate x^2 sin x", ["var a = 1;\na", "x + \"ä\""]);
        var back = ShareLink.TryParse("#" + ShareLink.ToFragment(state));
        Assert.NotNull(back);
        Assert.Equal(state.Mode, back!.Mode);
        Assert.Equal(state.Query, back.Query);
        Assert.Equal(state.Cells, back.Cells);
        Assert.Null(ShareLink.TryParse("#s=%%%"));
        Assert.Null(ShareLink.TryParse("#other"));
    }

    [Fact]
    public void EveryExampleRunsWithoutError()
    {
        var runner = new NotebookRunner();
        foreach (var ex in Examples.All.Where(e => e.File is null))
        {
            if (ex.Mode == "ask") Assert.False(_engine.Run(ex.Text).IsError, $"{ex.Title}: {_engine.Run(ex.Text).Error}");
            else
            {
                var above = new List<CellResult>();
                foreach (var code in ex.Cells)
                {
                    var cell = runner.Run(code, above);
                    Assert.True(cell.Succeeded, $"{ex.Title}: {string.Join("; ", cell.Errors)}");
                    above.Add(cell);
                }
            }
        }
    }
}

public class ImproperIntegralTests
{
    private readonly AxiomPlayground.Engine.QueryEngine _engine = new();

    // The Gaussian integral over the whole line is sqrt(pi); 1/(1 + x^2) gives arctan(inf) - arctan(-inf) = pi.
    [Xunit.Theory]
    [Xunit.InlineData("integrate e^(-x^2) from -infinity to infinity", @"\sqrt{\pi}")]
    [Xunit.InlineData("integrate 1/(1 + x^2) from -oo to oo", @"= \pi")]
    [Xunit.InlineData("integrate x^3 e^(-x) from 0 to inf", "= 6")]
    public void Infinite_bounds_give_exact_values(string query, string expected)
    {
        var r = _engine.Run(query);
        Xunit.Assert.Contains(r.Pods, p => p.Latex?.Contains(expected) == true);
    }

    [Xunit.Fact]
    public void Divergent_integral_is_reported()
    {
        // the integral of 1/x from 1 to infinity grows like ln x
        var r = _engine.Run("integrate 1/x from 1 to infinity");
        Xunit.Assert.Contains(r.Pods, p => p.Text?.Contains("does not converge") == true);
    }

}

public class DecimalFormatTests
{
    // 2^100 / 3^20 = 1267650600228229401496703205376 / 3486784401 = 3.635586416... * 10^20; small values stay plain.
    [Xunit.Theory]
    [Xunit.InlineData(3.6355864162e20, @"3.635586416 \times 10^{20}")]
    [Xunit.InlineData(1e-7, "10^{-7}")]
    [Xunit.InlineData(0.125, "0.125")]
    public void Exponents_are_written_as_powers_of_ten(double value, string expected)
        => Xunit.Assert.Equal(expected, AxiomPlayground.Engine.QueryEngine.Format(value));
}

public class TrigonometryTests
{
    private readonly AxiomPlayground.Engine.QueryEngine _engine = new();

    // cos^4 - sin^4 = (cos^2 - sin^2)(cos^2 + sin^2) = cos 2x; sin 3x = 3 cos^2 x sin x - sin^3 x;
    // sin^2 x = (1 - cos 2x)/2.
    [Xunit.Theory]
    [Xunit.InlineData("simplify cos(x)^4 - sin(x)^4", @"\cos\left(2 x\right)")]
    [Xunit.InlineData("expand sin(3x)", @"\left(\sin x\right)^{3}")]
    [Xunit.InlineData("reduce sin(x)^2", @"\cos\left(2 x\right)")]
    public void Trig_keywords_rewrite(string query, string expected)
    {
        var r = _engine.Run(query);
        Xunit.Assert.Contains(r.Pods, p => (p.Latex ?? "").Contains(expected, System.StringComparison.Ordinal));
    }
}

public class LimitAndSeriesTests
{
    private readonly AxiomPlayground.Engine.QueryEngine _engine = new();

    // sin x / x -> 1 at 0; (1 + 1/x)^x -> e; 1/x -> +infinity from the right; e^x = 1 + x + x^2/2 + x^3/6 + ...
    [Xunit.Theory]
    [Xunit.InlineData("limit sin(x)/x as x -> 0", "= 1")]
    [Xunit.InlineData("limit (1 + 1/x)^x as x -> infinity", "= e")]
    [Xunit.InlineData("lim 1/x as x -> 0+", @"= \infty")]
    [Xunit.InlineData("taylor series of e^x at 0 to order 3", @"\frac{1}{6}")]
    public void Limits_and_series(string query, string expected)
    {
        var r = _engine.Run(query);
        Xunit.Assert.Contains(r.Pods, p => (p.Latex ?? "").Contains(expected, System.StringComparison.Ordinal));
    }
}

public class MatrixTests
{
    private readonly AxiomPlayground.Engine.QueryEngine _engine = new();

    // [[2,1],[1,2]]: det 4 - 1 = 3, char. polynomial (2 - l)^2 - 1 with roots 1 and 3, inverse (1/3)[[2,-1],[-1,2]].
    // [[1,2,3],[4,5,6],[7,8,9]]: third row = 2 * second - first, so det 0 and rank 2.
    [Xunit.Theory]
    [Xunit.InlineData("[[2, 1], [1, 2]]", "Determinant", @"\det A = 3")]
    [Xunit.InlineData("eigenvalues [[2, 1], [1, 2]]", "Eigenvalues", @"\lambda = 3")]
    [Xunit.InlineData("inverse of [[2, 1], [1, 2]]", "Inverse", @"\frac{2}{3}")]
    [Xunit.InlineData("[[1, 2, 3], [4, 5, 6], [7, 8, 9]]", "Rank", "= 2")]
    public void Matrix_properties(string query, string pod, string expected)
    {
        var r = _engine.Run(query);
        Xunit.Assert.Contains(r.Pods, p => p.Title == pod && (p.Latex ?? "").Contains(expected, System.StringComparison.Ordinal));
    }
}

public class SystemAndGalleryCommandTests
{
    private readonly AxiomPlayground.Engine.QueryEngine _engine = new();

    // x + y = 3 and x - y = 1: adding gives x = 2, so y = 1. det [[1,2],[3,4]] = 4 - 6 = -2; eigenvalues of [[2,1],[1,2]] are 1 and 3;
    // inverse of [[1,2],[3,4]] = (1/-2)[[4,-2],[-3,1]] = [[-2,1],[3/2,-1/2]]; sin x / x -> 1.
    [Xunit.Theory]
    [Xunit.InlineData("solve x + y = 3, x - y = 1", "Solution", @"x = 2,\quad y = 1")]
    [Xunit.InlineData("2x + y = 5; x - y = 1", "Solution", @"x = 2,\quad y = 1")]
    [Xunit.InlineData("det [[1, 2], [3, 4]]", "Determinant", @"\det A = -2")]
    [Xunit.InlineData("eigenvalues [[2, 1], [1, 2]]", "Eigenvalues", @"\lambda = 3,\quad \lambda = 1")]
    [Xunit.InlineData("limit sin(x)/x as x -> 0", "Limit", "= 1")]
    public void Exact_results(string query, string pod, string expected)
    {
        var r = _engine.Run(query);
        Xunit.Assert.Contains(r.Pods, p => p.Title == pod && (p.Latex ?? "").Contains(expected, System.StringComparison.Ordinal));
    }

    [Xunit.Fact]
    public void Gallery_inverse_example_runs()
    {
        var r = _engine.Run(AxiomPlayground.Engine.Examples.All.First(e => e.Title == "Inverse matrix").Text);
        Xunit.Assert.Contains(r.Pods, p => p.Title == "Inverse" && (p.Latex ?? "").Contains(@"\frac{3}{2}", System.StringComparison.Ordinal));
    }
}

public class StatisticsTests
{
    private readonly AxiomPlayground.Engine.QueryEngine _engine = new();

    // 2, 4, 4, 4, 5, 5, 7, 9: sum 40, mean 5, squared deviations 9+1+1+1+0+0+4+16 = 32,
    // population variance 32/8 = 4 (sigma = 2), sample variance 32/7; mode 4.
    [Xunit.Theory]
    [Xunit.InlineData("Mean", @"\bar x = 5")]
    [Xunit.InlineData("Variance", @"\frac{32}{7}")]
    [Xunit.InlineData("Standard deviation", @"\sigma = 2")]
    [Xunit.InlineData("Mode", "4")]
    public void Describes_a_data_set(string pod, string expected)
    {
        var r = _engine.Run("statistics 2, 4, 4, 4, 5, 5, 7, 9");
        Xunit.Assert.Contains(r.Pods, p => p.Title == pod && (p.Latex ?? "").Contains(expected, System.StringComparison.Ordinal));
    }
}

public class DifferentialEquationTests
{
    private readonly AxiomPlayground.Engine.QueryEngine _engine = new();

    [Xunit.Theory]
    [Xunit.InlineData("y'' + y = 0", AxiomPlayground.Engine.IntentKind.Ode)]
    [Xunit.InlineData("solve y'' + 2y' + 5y = 0", AxiomPlayground.Engine.IntentKind.Ode)]
    [Xunit.InlineData("solve x^2 = 4", AxiomPlayground.Engine.IntentKind.Solve)]
    public void Primes_on_y_make_a_differential_equation(string query, AxiomPlayground.Engine.IntentKind kind)
        => Xunit.Assert.Equal(kind, AxiomPlayground.Engine.IntentDetector.Detect(query).Kind);

    [Xunit.Fact]
    public void Initial_values_pick_one_solution()
    {
        // y'' + y = 0 has C1 cos x + C2 sin x; y(0) = 1 gives C1 = 1, y'(0) = 0 gives C2 = 0
        var r = _engine.Run("y'' + y = 0, y(0) = 1, y'(0) = 0");
        Xunit.Assert.False(r.IsError, r.Error);
        Xunit.Assert.Contains(r.Pods, p => p.Latex?.StartsWith(@"y = \cos x") == true);
        Xunit.Assert.Contains(r.Pods, p => p.Kind == AxiomPlayground.Engine.PodKind.Plot);
    }

    [Xunit.Fact]
    public void Other_independent_variable_is_kept()
    {
        // y'' + 4y = sin t: characteristic roots ±2i, particular solution sin(t)/3 (-1/3 + 4/3 = 1)
        var r = _engine.Run("y'' + 4y = sin t");
        Xunit.Assert.Contains(r.Pods, p => p.Latex?.Contains(@"\cos\left(2 t\right)") == true);
    }

    [Xunit.Fact]
    public void Non_elementary_antiderivative_is_reported()
    {
        // e^(x^2): the Risch differential equation y' + 2xy = 1 has no rational solution
        var r = _engine.Run("integrate e^(x^2)");
        Xunit.Assert.Contains(r.Pods, p => p.Text?.StartsWith("Not elementary") == true);
    }
}

public class GalleryOutputTests
{
    private readonly AxiomPlayground.Engine.QueryEngine _engine = new();

    // Known values: the integral is 0 (x -> 1/x symmetry); the roots of x^3 - 3x + 1 are 2cos(2pi/9) ~ 1.532;
    // (sqrt3 + sqrt2)^2 = 5 + 2 sqrt6; y = x - 1 + Ce^-x; y = sinh x / sinh 1 solves y'' = y with y(0) = 0, y(1) = 1.
    [Xunit.Theory]
    [Xunit.InlineData("integrate ln(x)/(1 + x^2) from 0 to infinity", "= 0")]
    [Xunit.InlineData("solve x^3 - 3x + 1 = 0", @"2 \cos\left(\frac{2}{9}")]
    [Xunit.InlineData("solve x^3 - 3x + 1 = 0", @"2 \cos\left(\frac{4}{9}")]
    [Xunit.InlineData("solve x^3 - 3x + 1 = 0", @"2 \cos\left(\frac{8}{9}")]
    [Xunit.InlineData("simplify sqrt(5 + 2 sqrt(6))", @"= \sqrt{3} + \sqrt{2}")]
    [Xunit.InlineData("y' + y = x", @"x - 1 + C")]
    [Xunit.InlineData("y' = x y", @"C \cdot e^{\frac{1}{2} \cdot x^{2}}")]
    [Xunit.InlineData("y'' - y = 0, y(0) = 0, y(1) = 1", @"\frac{\sinh x}{\sinh 1}")]
    [Xunit.InlineData("integrate 1/(x sqrt(x^3 + 1))", @"\frac{1}{3} \cdot \ln")]
    public void Gallery_queries_read_cleanly(string query, string expected)
    {
        var r = _engine.Run(query);
        Xunit.Assert.Contains(r.Pods, p => p.Latex?.Contains(expected) == true);
    }

    [Xunit.Fact]
    public void Symbolic_eigenvalues_split_off_the_rational_root()
    {
        var cell = new AxiomPlayground.Engine.NotebookRunner().Run(
            "var a = Expression.Variable(\"a\");\nvar m = new Matrix(new Expression[,] { { a, 1, 0 }, { 1, a, 1 }, { 0, 1, a } });\nDecompositions.Eigenvalues(m).Eigenvalues");
        Xunit.Assert.Contains(@"a - \sqrt{2}", cell.Latex);
        Xunit.Assert.Contains(@"a + \sqrt{2}", cell.Latex);
    }
}

public class RecentFeatureGalleryTests
{
    private static AxiomPlayground.Engine.CellResult Run(string title) =>
        new AxiomPlayground.Engine.NotebookRunner().Run(AxiomPlayground.Engine.Examples.All.First(e => e.Title == title).Text);

    [Xunit.Fact]
    public void Four_by_four_eigenvalues_are_a_plus_minus_golden_ratio_parts()
    {
        var cell = Run("Symbolic eigenvalues, 4x4");
        Xunit.Assert.True(cell.Errors.Count == 0, string.Join("; ", cell.Errors));
        Xunit.Assert.Contains(@"\sqrt{5}", cell.Latex);
        Xunit.Assert.Contains("a", cell.Latex);
    }

    [Xunit.Fact]
    public void Elliptic_integral_prints_F_of_arcsin()
    {
        var cell = Run("An elliptic integral");
        Xunit.Assert.True(cell.Errors.Count == 0, string.Join("; ", cell.Errors));
        Xunit.Assert.Equal(@"F\left(\arcsin x, k\right)", cell.Latex);
        // the lemniscate integral through the imaginary-modulus transformation
        Xunit.Assert.Contains("1/sqrt(1 - x^4): ((1 / (2^(1/2))) * Ellip", cell.Console);
        Xunit.Assert.DoesNotContain("\\", cell.Console);   // plain text, no LaTeX in the console line
    }

    [Xunit.Fact]
    public void Fourier_transforms_of_double_poles()
    {
        var cell = Run("Fourier transform with a double pole");
        Xunit.Assert.True(cell.Errors.Count == 0, string.Join("; ", cell.Errors));
        // (pi/2)(1 + |w|) e^(-|w|), printed expanded
        Xunit.Assert.Contains("1/t^2: (-(pi * abs(w)))", cell.Console);   // 1/t^2 has the finite part -pi |w|, as plain text
        Xunit.Assert.Equal(@"\frac{1}{2} \cdot \pi \cdot e^{-\left|w\right|} + \frac{1}{2} \cdot \pi \cdot \left|w\right| \cdot e^{-\left|w\right|}", cell.Latex);
    }
}

public class NotebookSampleTests
{
    private static AxiomPlayground.Engine.CellResult Run(string title)
    {
        var cell = new AxiomPlayground.Engine.NotebookRunner().Run(AxiomPlayground.Engine.Examples.All.First(e => e.Title == title).Text);
        Xunit.Assert.True(cell.Succeeded, string.Join("; ", cell.Errors));
        return cell;
    }

    [Xunit.Fact]
    public void Cholesky_factor_is_exact()
        // L = [[2,0,0],[1,2,0],[1,1,2]] multiplies out to the matrix of the sample: e.g. 1*1 + 2*2 = 5, 1*1 + 1*1 + 2*2 = 6
        => Xunit.Assert.Equal(@"\begin{pmatrix} 2 & 0 & 0 \\ 1 & 2 & 0 \\ 1 & 1 & 2 \end{pmatrix}", Run("Exact Cholesky factor").Latex);

    [Xunit.Fact]
    public void Heat_equation_with_source_reaches_the_steady_state()
    {
        // u = sin x (1 - e^-t) + sin 3x (1 - e^-9t) / 9
        var latex = Run("Heat equation with a source").Latex;
        Xunit.Assert.Contains(@"\frac{1}{9} \cdot \sin\left(3 x\right)", latex);
        Xunit.Assert.Contains(@"e^{-9 \cdot t}", latex);
        Xunit.Assert.Contains(@"- e^{-t} \cdot \sin x", latex);
    }

    [Xunit.Fact]
    public void Fibonacci_closed_form_is_verified()
    {
        // F(10) = 55; Binet's formula has the roots (1 ± sqrt 5)/2
        var cell = Run("Binet's formula by Z-transform");
        Xunit.Assert.Contains("checked against the recurrence: True", cell.Console);
        Xunit.Assert.Contains("y[10] = 55", cell.Console);
        Xunit.Assert.Contains(@"\sqrt{5}", cell.Latex);
    }

    [Xunit.Fact]
    public void Residue_integral_is_pi_over_root_two()
    {
        var cell = Run("A real integral by residues");
        Xunit.Assert.StartsWith(@"\frac{\sqrt{2} \cdot \pi}{2}", cell.Latex);
        Xunit.Assert.NotEmpty(cell.Steps);
    }

    [Xunit.Fact]
    public void Jordan_form_has_blocks_of_size_two_and_one()
    {
        // trace 6 and (A - 2I)^2 = 0 with rank(A - 2I) = 1: one block of size 2 and one of size 1
        var cell = Run("Jordan normal form");
        Xunit.Assert.Contains("eigenvalue 2, block size 2", cell.Console);
        Xunit.Assert.Contains("eigenvalue 2, block size 1", cell.Console);
        Xunit.Assert.Equal(@"\begin{pmatrix} 2 & 1 & 0 \\ 0 & 2 & 0 \\ 0 & 0 & 2 \end{pmatrix}", cell.Latex);
    }

    [Xunit.Fact]
    public void Pushout_identifies_the_shared_point()
    {
        // a3 and b1 become one element, named after its representative in A: (0, a3)
        var cell = Run("Gluing sets: a pushout");
        Xunit.Assert.Contains("3 + 2 - 1 = 4 elements", cell.Console);
        Xunit.Assert.Equal("(0, a1), (0, a2), (0, a3), (1, b2)", cell.Text);
    }
}

public class LogicControlSampleTests
{
    private static AxiomPlayground.Engine.CellResult Run(string title)
    {
        var cell = new AxiomPlayground.Engine.NotebookRunner().Run(AxiomPlayground.Engine.Examples.All.First(e => e.Title == title).Text);
        Xunit.Assert.True(cell.Succeeded, string.Join("; ", cell.Errors));
        return cell;
    }

    [Xunit.Fact]
    public void Karnaugh_map_has_three_groups()
    {
        // minterms {0,1,2,5,8,9,10}: the four corners (not b, not d), {0,1,8,9} (not b, not c) and {1,5} (not a, not c, d)
        var cell = Run("Karnaugh map");
        Xunit.Assert.Contains(@"egin{array}", cell.Latex);
        Xunit.Assert.Contains(@"\mathrm{C}:", cell.Latex);
        Xunit.Assert.DoesNotContain(@"\mathrm{D}:", cell.Latex);
        Xunit.Assert.NotNull(cell.Picture);
        Xunit.Assert.StartsWith("<svg", cell.Picture.Svg);
        Xunit.Assert.Contains("#table(", cell.Picture.Typst); // newer libraries put the table into a block with the outlines
        Xunit.Assert.Equal(cell.Latex, cell.Picture.Latex);
        var sent = AxiomPlayground.Engine.PlaygroundProtocol.FromDto(AxiomPlayground.Engine.PlaygroundProtocol.ToDto(cell));
        Xunit.Assert.Equal(cell.Picture, sent.Picture);
        var dnf = cell.Console.Split('\n')[0];
        Xunit.Assert.Equal("DNF: (((NOT(b) AND NOT(d)) OR (NOT(b) AND NOT(c))) OR ((NOT(a) AND NOT(c)) AND d))", dnf.TrimEnd());
    }

    [Xunit.Fact]
    public void Lqr_riccati_solution_is_exact()
    {
        // double integrator with Q = I, R = 1: P = [[sqrt 3, 1], [1, sqrt 3]] and K = [1, sqrt 3]
        var cell = Run("Exact LQR Riccati solution");
        Xunit.Assert.Equal(@"P = \begin{pmatrix} \sqrt{3} & 1 \\ 1 & \sqrt{3} \end{pmatrix}, \quad K = \begin{pmatrix} 1 & \sqrt{3} \end{pmatrix}", cell.Latex);
    }

    [Xunit.Fact]
    public void Elliptic_band_pass_meets_its_specification()
    {
        var cell = Run("Elliptic band-pass filter");
        var db = cell.Console.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(l => double.Parse(l.Split(' ')[3], System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        // stopband (0.1, 0.15, 0.35, 0.4): at least 40 dB down; passband (0.2, 0.25, 0.3): within the 1 dB ripple
        foreach (var i in new[] { 0, 1, 5, 6 }) Xunit.Assert.True(db[i] <= -39.99, $"{i}: {db[i]}");
        foreach (var i in new[] { 2, 3, 4 }) Xunit.Assert.InRange(db[i], -1.01, 0.01);
        Xunit.Assert.EndsWith("stable: True", cell.Text);
    }

    [Xunit.Fact]
    public void Clebsch_gordan_coefficient_is_shown_as_a_formula()
    {
        // singlet state: (|+-> - |-+>)/sqrt 2
        var cell = Run("Coupling two spins");
        Xunit.Assert.Equal("sqrt(1/2)", cell.Text);
        Xunit.Assert.Contains(@"\sqrt", cell.Latex);
    }

    [Xunit.Fact]
    public void Probability_samples_are_exact()
    {
        // fair walk: the chance to reach 3 from k is k/3, and k(3 - k) steps are expected
        var walk = Run("Gambler's ruin");
        Xunit.Assert.Equal("0, 1/3, 2/3, 1", walk.Text);
        Xunit.Assert.Contains("0, 2, 2, 0", walk.Console);
        // Erlang C with load 5/2 on 3 servers
        var queue = Run("Waiting line with three counters");
        Xunit.Assert.Equal("625/178", queue.Text);
        Xunit.Assert.Contains("4/89", queue.Console);
        // 1/2*1 + 2*(1/4*2) = 3/2
        var code = Run("Entropy and Huffman code");
        Xunit.Assert.Equal("3/2", code.Text);
        Xunit.Assert.Contains("3/2 bits", code.Console);
    }

    [Xunit.Fact]
    public void Audio_samples_give_the_expected_levels()
    {
        // 60 + 10 log10 2
        Xunit.Assert.Equal(63.0103, Number(Run("Add two sound levels")), 4);
        // a full-scale 997 Hz sine reads -3.01 LUFS, a tenth of it 20 dB less
        Xunit.Assert.InRange(Number(Run("Loudness of a sine in LUFS")), -23.06, -22.96);
    }

    [Xunit.Fact]
    public void Audio_design_samples_give_the_known_values()
    {
        // two shelves and two bells, each of second order
        var bell = Run("Parametric equaliser");
        Xunit.Assert.Contains("order 8", bell.Console);
        Xunit.Assert.Contains("stable: True", bell.Console);
        Xunit.Assert.Contains("proven: True", Run("Crossover for two loudspeakers").Console);
        // 12 dB over the threshold become 3, plus 3 dB of make-up gain
        Xunit.Assert.Contains("-8 dB in, -14 dB out", Run("Compressor curve").Console);
        // sin^3 = (3 sin x - sin 3x)/4: (1/4)/(1 + 3/4)
        Xunit.Assert.Equal("1/7", Run("Total harmonic distortion").Text);
        // 20 log10(2^16) + 10 log10(3/2)
        Xunit.Assert.Equal(98.0905, Number(Run("Dynamic range of 16 bits")), 1e-3);
        Xunit.Assert.Contains("(1, 0, 0): 34.3 Hz", Run("Room modes").Picture!.Panel!.Output.Console);
    }

    [Xunit.Fact]
    public void Coding_and_game_samples_are_exact()
    {
        var repaired = Run("Repair a transmission error");
        Xunit.Assert.Contains($"sent:     {repaired.Text}", repaired.Console);
        Xunit.Assert.Contains("minimum distance: 3", repaired.Console);
        // the mixed equilibrium: (2/3, 1/3) against (1/3, 2/3)
        var games = Run("Nash equilibria");
        Xunit.Assert.Equal("3", games.Text);
        Xunit.Assert.Contains("row (2/3, 1/3), column (1/3, 2/3): payoffs 2/3 and 2/3", games.Console);
        Xunit.Assert.Contains("path: 0 0 1 1", Run("Hidden states").Console);
        // log2(5/4)
        Xunit.Assert.Equal("(ln(5/4) / ln(2))", Run("Capacity of a noisy channel").Text);
    }

    private static double Number(AxiomPlayground.Engine.CellResult cell) =>
        double.Parse(cell.Text!, System.Globalization.CultureInfo.InvariantCulture);
}

public class PlotSampleTests
{
    private static AxiomPlayground.Engine.CellResult Run(string title)
    {
        var cell = new AxiomPlayground.Engine.NotebookRunner().Run(AxiomPlayground.Engine.Examples.All.First(e => e.Title == title).Text);
        Xunit.Assert.True(cell.Succeeded, string.Join("\n", cell.Errors));
        Xunit.Assert.NotNull(cell.Picture);
        Xunit.Assert.StartsWith("<svg", cell.Picture.Svg);
        var sent = AxiomPlayground.Engine.PlaygroundProtocol.FromDto(AxiomPlayground.Engine.PlaygroundProtocol.ToDto(cell));
        Xunit.Assert.Equal(cell.Picture, sent.Picture);
        return cell;
    }

    private static int Count(string text, string part) => text.Split(part).Length - 1;

    [Xunit.Fact]
    public void Bode_plot_has_magnitude_and_phase_panels()
    {
        // 10/(s^2+s+10): natural frequency sqrt 10, so the decades beyond it are 0.1 to 100; the phase falls to -180
        var picture = Run("Bode plot").Picture!;
        Xunit.Assert.Equal(2, Count(picture.Svg, "<svg"));
        Xunit.Assert.Contains(">0.1</text>", picture.Svg);
        Xunit.Assert.Contains(">100</text>", picture.Svg);
        Xunit.Assert.Contains(">\u2212180</text>", picture.Svg);
        Xunit.Assert.StartsWith("G(s) = ", picture.Typst);
        Xunit.Assert.Contains(@"\frac", picture.Latex);
    }

    [Xunit.Fact]
    public void Step_response_has_its_formula()
    {
        // poles -1 +- 3i: the response is 1 - e^(-t) (cos 3t + sin(3t)/3)
        var picture = Run("Step response").Picture!;
        Xunit.Assert.Contains("step response", picture.Svg);
        Xunit.Assert.StartsWith("y(t) = ", picture.Typst);
        Xunit.Assert.Contains(@"\cos", picture.Latex);
    }

    [Xunit.Fact]
    public void Slope_field_has_one_curve_per_point()
    {
        var picture = Run("Slope field").Picture!;
        Xunit.Assert.Equal(3, Count(picture.Svg, "class=\"field-curve\""));
        Xunit.Assert.StartsWith("y' = ", picture.Typst);
    }

    [Xunit.Fact]
    public void Phase_portrait_has_arrows_and_trajectories()
    {
        var picture = Run("Phase portrait").Picture!;
        Xunit.Assert.Equal(2, Count(picture.Svg, "class=\"field-curve\""));
        Xunit.Assert.Contains("quad y' = ", picture.Typst);
    }

    [Xunit.Fact]
    public void Spanning_tree_is_highlighted()
    {
        // Kruskal: AC 1, CB 2, DE 2, EF 3 and BD 5 join the six vertices, total 13
        var cell = Run("Minimum spanning tree");
        Xunit.Assert.Equal("total weight 13", cell.Console.Trim());
        Xunit.Assert.Equal(5, Count(cell.Picture!.Svg, "class=\"graph-edge hi\""));
        Xunit.Assert.Equal(6, Count(cell.Picture.Svg, "class=\"graph-node\""));
        Xunit.Assert.Null(cell.Picture.Typst);
    }

    [Xunit.Fact]
    public void Directed_graph_value_is_drawn_with_arrows()
    {
        var cell = new AxiomPlayground.Engine.NotebookRunner().Run("Graph<int>.Directed((1, 2), (2, 1), (2, 3))");
        Xunit.Assert.True(cell.Succeeded, string.Join("\n", cell.Errors));
        Xunit.Assert.Equal(3, Count(cell.Picture!.Svg, "class=\"graph-head\""));
    }

    [Xunit.Theory]
    [Xunit.InlineData("x + 1")]
    [Xunit.InlineData("new Matrix(new Expression[,] { { 1, x }, { 0, 1 } })")]
    [Xunit.InlineData("TransferFunction.From(1 / (Expression.Variable(\"s\") + 1))")]
    public void Typeset_values_carry_typst_source(string code)
    {
        var cell = new AxiomPlayground.Engine.NotebookRunner().Run(code);
        Xunit.Assert.True(cell.Succeeded, string.Join("\n", cell.Errors));
        Xunit.Assert.False(string.IsNullOrEmpty(cell.Typst));
        Xunit.Assert.Equal(cell.Typst, AxiomPlayground.Engine.PlaygroundProtocol.FromDto(AxiomPlayground.Engine.PlaygroundProtocol.ToDto(cell)).Typst);
    }
}

public class NestedGenericTypeTests
{
    [Xunit.Fact]
    public void Edges_of_a_graph_carry_over_to_the_next_cell()
    {
        var runner = new AxiomPlayground.Engine.NotebookRunner();
        var first = runner.Run("var g = Graph<string>.Undirected((\"A\", \"B\", 2));\nvar tree = GraphAlgorithms.KruskalMST(g);");
        Xunit.Assert.True(first.Succeeded, string.Join("\n", first.Errors));
        var second = runner.Run("tree[0].Weight.ToString()", [first]);
        Xunit.Assert.True(second.Succeeded, string.Join("\n", second.Errors));
        Xunit.Assert.Equal("2", second.Text);
    }
}
