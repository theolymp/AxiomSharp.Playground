using AxiomPlayground.Engine;
using Xunit;

namespace AxiomPlayground.Tests;

public class TypstTests
{
    [Theory]
    [InlineData("eigenvalues [[2, 1], [1, 2]]", "Eigenvalues", "lambda = 1")]        // (2 - l)^2 - 1 = 0 gives 1 and 3
    [InlineData("eigenvalues [[2, 1], [1, 2]]", "Eigenvalues", "lambda = 3")]
    [InlineData("[[1, 2], [3, 4]]", "Matrix", "mat(")]
    [InlineData("integrate x^2", "Antiderivative", "integral x^2")]                  // the integrand under the integral sign
    [InlineData("solve x^2 - 5x + 6 = 0", "Solutions", "x = 2")]                     // (x - 2)(x - 3)
    public void FormulaResultsCarryTypst(string input, string title, string expected)
    {
        var result = new QueryEngine().Run(input);
        var pod = Assert.Single(result.Pods, p => p.Title == title);
        Assert.Contains(expected, pod.Typst);
    }

    [Theory]
    [InlineData("eigenvalues [[2, 1], [1, 2]]")]
    [InlineData("limit sin(x)/x as x -> 0")]
    [InlineData("integrate e^(-x^2) from -infinity to infinity")]
    [InlineData("taylor series of e^x at 0 to order 5")]
    [InlineData("y'' + y = 0, y(0) = 1, y'(0) = 0")]
    [InlineData("mean of 1, 2, 3, 4")]
    public void EveryFormulaHasTypstWithoutLatexCommands(string input)
    {
        var math = new QueryEngine().Run(input).Pods.Where(p => p.Kind == PodKind.Math).ToList();
        Assert.NotEmpty(math);
        Assert.All(math, p =>
        {
            Assert.False(string.IsNullOrEmpty(p.Typst), p.Title);
            Assert.DoesNotContain("\\", p.Typst!.Replace("\\ ", " "));
        });
    }

    [Theory]
    [InlineData("new[] { x, Expression.Pow(x, 3) }", "(x, x^3)")]
    [InlineData("new Rational[] { 1, new Rational(1, 2) }", "(1, frac(1, 2))")]
    public void ListValuesCarryTypst(string code, string expected)
    {
        var result = new NotebookRunner().Run(code);
        Assert.Empty(result.Errors);
        Assert.Equal(expected, result.Typst);
    }
}
