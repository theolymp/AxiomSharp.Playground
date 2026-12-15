using AxiomPlayground.Engine;
using Xunit;

namespace AxiomPlayground.Tests;

public class IntentDetectorTests
{
    [Theory]
    [InlineData("integrate x^2 sin x", IntentKind.Integrate, "x^2 sin x")]
    [InlineData("Integral of x^2", IntentKind.Integrate, "x^2")]
    [InlineData("derivative of e^x cos x", IntentKind.Differentiate, "e^x cos x")]
    [InlineData("differentiate x^3", IntentKind.Differentiate, "x^3")]
    [InlineData("solve x^2 - 5x + 6 = 0", IntentKind.Solve, "x^2 - 5x + 6 = 0")]
    [InlineData("plot sin x from 0 to 2pi", IntentKind.Plot, "sin x")]
    [InlineData("factor x^4 - 1", IntentKind.Factor, "x^4 - 1")]
    [InlineData("expand (x+1)^3", IntentKind.Expand, "(x+1)^3")]
    [InlineData("simplify (x^2-1)/(x-1)", IntentKind.Simplify, "(x^2-1)/(x-1)")]
    [InlineData("x^2 sin x", IntentKind.Evaluate, "x^2 sin x")]
    [InlineData("x^2 = 4", IntentKind.Solve, "x^2 = 4")]
    [InlineData("1/3 + 1/4", IntentKind.Evaluate, "1/3 + 1/4")]
    public void DetectsKindAndOperand(string input, IntentKind kind, string operand)
    {
        var intent = IntentDetector.Detect(input);
        Assert.Equal(kind, intent.Kind);
        Assert.Equal(operand, intent.Operands[0]);
    }

    [Fact]
    public void DefiniteIntegralKeepsBounds()
    {
        var i = IntentDetector.Detect("integrate x^2 dx from 0 to 1");
        Assert.Equal(IntentKind.Integrate, i.Kind);
        Assert.Equal("x^2", i.Operands[0]);
        Assert.Equal("x", i.Variable);
        Assert.Equal("0", i.Lower);
        Assert.Equal("1", i.Upper);
    }

    [Fact]
    public void PlotRangeAndSeveralCurves()
    {
        var i = IntentDetector.Detect("plot sin x, cos(x), x^2 from -3 to 2pi");
        Assert.Equal(IntentKind.Plot, i.Kind);
        Assert.Equal(["sin x", "cos(x)", "x^2"], i.Operands);
        Assert.Equal("-3", i.Lower);
        Assert.Equal("2pi", i.Upper);
    }

    [Fact]
    public void RangeWithoutKeywordPlots()
        => Assert.Equal(IntentKind.Plot, IntentDetector.Detect("sin x from 0 to 1").Kind);

    [Theory]
    [InlineData("derivative of x y with respect to y", "y", "x y")]
    [InlineData("d/dy x^2 y", "y", "x^2 y")]
    [InlineData("solve a x + 1 = 0 for x", "x", "a x + 1 = 0")]
    public void ExplicitVariable(string input, string variable, string operand)
    {
        var i = IntentDetector.Detect(input);
        Assert.Equal(variable, i.Variable);
        Assert.Equal(operand, i.Operands[0]);
    }

    [Fact]
    public void EmptyInputDoesNotThrow() => Assert.Equal(IntentKind.Evaluate, IntentDetector.Detect("").Kind);

    [Theory]
    [InlineData("x = 1", true)]
    [InlineData("x <= 1", false)]
    [InlineData("f(x=1)", false)]
    [InlineData("x == 1", false)]
    public void EquationDetection(string text, bool expected) => Assert.Equal(expected, IntentDetector.IsEquation(text));
}
