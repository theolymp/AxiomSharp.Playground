using AxiomPlayground.Engine;
using Xunit;

namespace AxiomPlayground.Tests;

public class NumberScrubTests
{
    // one step is one unit of the last digit written
    [Theory]
    [InlineData("0.05", 1, "0.06")]
    [InlineData("0.05", -5, "0.00")]
    [InlineData("3", 2, "5")]
    [InlineData("100", -1, "99")]
    [InlineData("1.50", 3, "1.53")]
    [InlineData("2.5m", 1, "2.6m")]
    [InlineData("1e-3", 2, "3e-3")]
    [InlineData("10u", -20, "0u")]
    [InlineData("1", -3, "(-2)")]
    public void StepsByTheDigitsWritten(string text, int steps, string expected) =>
        Assert.Equal(expected, NumberScrub.Step(text, steps, signed: false));

    [Theory]
    [InlineData("-3", 1, "-2")]
    [InlineData("-3", 4, "1")]
    [InlineData("- 0.5", -1, "-0.6")]
    public void StepsThroughZeroWithASign(string text, int steps, string expected) =>
        Assert.Equal(expected, NumberScrub.Step(text, steps, signed: true));

    // the position is marked by |
    [Theory]
    [InlineData("var a = 1|2;", "12", false)]
    [InlineData("var a = 12|;", "12", false)]
    [InlineData("f(x, -|3)", "-3", true)]
    [InlineData("a = -3|", "-3", true)]
    [InlineData("a - 3|", "3", false)]
    [InlineData("(a) - 3|", "3", false)]
    [InlineData("\"5|\"", null, false)]
    [InlineData("// 5|", null, false)]
    [InlineData("/* 5| */ x", null, false)]
    [InlineData("$\"{5|}\"", null, false)]
    [InlineData("x2| + y", null, false)]
    [InlineData("0x1|F", null, false)]
    [InlineData("1_0|00", null, false)]
    public void FindsLiteralsOutsideStringsAndComments(string marked, string? text, bool signed)
    {
        int position = marked.IndexOf('|');
        var found = NumberScrub.At(marked.Remove(position, 1), position);
        Assert.Equal(text, found?.Text);
        Assert.Equal(signed, found?.Signed ?? false);
    }
}
