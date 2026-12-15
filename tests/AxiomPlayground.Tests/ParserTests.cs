using AxiomPlayground.Engine;
using AxiomSharp.Core.Expressions;
using Xunit;

namespace AxiomPlayground.Tests;

public class ParserTests
{
    private static readonly IFormulaParser Parser = new ExpressionParseAdapter();

    /// <summary>Evaluates parsed text at x = 2 (numeric comparison with an independently computed value).</summary>
    private static double At2(string text) => Parser.Parse(text).EvaluateDouble(("x", 2));

    [Theory]
    [InlineData("2x+1", 5.0)]                        // 2*2+1
    [InlineData("x^2 sin x", 4 * 0.9092974268256817)]   // 4 * sin 2
    [InlineData("-x^2", -4.0)]                       // unary minus below power
    [InlineData("x^-1", 0.5)]
    [InlineData("2^3^2", 512.0)]                      // right associative: 2^(3^2)
    [InlineData("sqrt(x)", 1.4142135623730951)]
    [InlineData("sin 2x", -0.7568024953079282)]      // sin(4)
    [InlineData("sin x^2", -0.7568024953079282)]     // sin(x^2) = sin 4
    [InlineData("sin^2 x", 0.826821810431806)]       // (sin 2)^2
    [InlineData("e^x", 7.38905609893065)]
    [InlineData("pi x", 6.283185307179586)]
    [InlineData("3(x+1)", 9.0)]
    [InlineData("(x+1)(x-1)", 3.0)]
    [InlineData("x/4", 0.5)]
    [InlineData("0.5x", 1.0)]
    [InlineData("sinx", 0.9092974268256817)]
    [InlineData("xx", 4.0)]
    [InlineData("ln(e^x)", 2.0)]
    [InlineData("2 x ^ 2", 8.0)]
    public void ParsesAndEvaluates(string text, double expected)
        => Assert.Equal(expected, At2(text), 9);

    [Theory]
    [InlineData("")]
    [InlineData("2 +")]
    [InlineData("(x")]
    [InlineData("x )")]
    [InlineData("sin")]
    [InlineData("3 $ 4")]
    public void MalformedInputThrowsSyntaxException(string text)
        => Assert.Throws<FormulaSyntaxException>(() => Parser.Parse(text));

    [Fact]
    public void TryParseReportsErrorWithoutThrowing()
    {
        Assert.False(Parser.TryParse("2 +", out var e, out var error));
        Assert.Null(e);
        Assert.False(string.IsNullOrEmpty(error));
    }

    [Fact]
    public void DefaultParserIsSwappable()
    {
        Assert.IsType<ExpressionParseAdapter>(FormulaParsers.Default);
    }
}

public class ParserExactValueTests
{
    [Fact]
    public void LibrarySimplificationsReachTheCards()
    {
        var engine = new QueryEngine();
        Assert.Contains(@"2 \cdot \sqrt{2}", engine.Run("sqrt(8)").Pods[0].Latex!.Replace("2\\sqrt{2}", @"2 \cdot \sqrt{2}"));
        Assert.Contains("frac{1}{2}", engine.Run("sin(pi/6)").Pods[0].Latex);
    }
}
