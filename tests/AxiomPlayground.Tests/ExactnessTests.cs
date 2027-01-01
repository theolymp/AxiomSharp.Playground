using AxiomPlayground.Engine;
using Xunit;

namespace AxiomPlayground.Tests;

public class ExactnessTests
{
    // the type of the value decides, not its text: 0.5 as a double is rounded, 1/2 as a Rational is exact
    [Theory]
    [InlineData("var f = x * x * Sin(x); f.Differentiate(x)", Precision.Exact)]
    [InlineData("new Rational(1, 3) + 1", Precision.Exact)]
    [InlineData("6 * 7", Precision.Exact)]
    [InlineData("0.5", Precision.Rounded)]
    [InlineData("1.0 * 2", Precision.Rounded)]
    [InlineData("2.5m", Precision.Rounded)]
    [InlineData("Math.Sqrt(2)", Precision.Rounded)]
    [InlineData("new[] { 1.0, 2.0 }", Precision.Rounded)]
    [InlineData("new[] { 1, 2 }", Precision.Exact)]
    [InlineData("(\"a\", 0.5)", Precision.Rounded)]
    [InlineData("(1, new Rational(1, 2))", Precision.Exact)]
    // sin(1) is irrational, the fraction for it is an approximation; nothing says so in its type
    [InlineData("Sin(x).Evaluate((\"x\", 1))", Precision.Unknown)]
    [InlineData("(1, Sin(x).Evaluate((\"x\", 1)))", Precision.Unknown)]
    [InlineData("x + Sin(x).Evaluate((\"x\", 1))", Precision.Unknown)]
    // a number marked as approximate says so itself, also inside a term
    [InlineData("ExtremaFinder.ClassifyExtrema(Sin(x), x, [Expression.Constant(1)])[0].Value", Precision.Rounded)]
    [InlineData("x + ExtremaFinder.ClassifyExtrema(Sin(x), x, [Expression.Constant(1)])[0].Value", Precision.Rounded)]
    [InlineData("\"3.5\"", Precision.None)]
    [InlineData("true", Precision.None)]
    [InlineData("var a = 1;", Precision.None)]
    [InlineData("Console.WriteLine(2.5);", Precision.None)]
    [InlineData("var s = Expression.Variable(\"s\"); StepPlot(TransferFunction.From(1 / (s + 1), s))", Precision.None)]
    public void FollowsTheTypeOfTheValue(string code, Precision expected)
    {
        var result = new NotebookRunner().Run(code);
        Assert.Empty(result.Errors);
        Assert.Equal(expected, result.Precision);
    }

    [Fact]
    public void SurvivesTheProtocol()
    {
        var result = new CellResult("1", "1", "", [], TimeSpan.Zero) { Precision = Precision.Rounded };
        Assert.Equal(Precision.Rounded, PlaygroundProtocol.FromDto(PlaygroundProtocol.ToDto(result)).Precision);
    }
}
