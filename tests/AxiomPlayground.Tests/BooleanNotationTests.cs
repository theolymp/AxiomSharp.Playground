using AxiomPlayground.Engine;
using AxiomSharp.Logic;
using Xunit;

namespace AxiomPlayground.Tests;

public class BooleanNotationTests
{
    // minterm numbers read the variables in ordinal order, the first one as the highest bit
    [Theory]
    [InlineData("a*b + !c", "a,b,c", new[] { 0, 2, 4, 6, 7 })]
    [InlineData("a·b + c'", "a,b,c", new[] { 0, 2, 4, 6, 7 })]
    [InlineData("ab + c'", "a,b,c", new[] { 0, 2, 4, 6, 7 })]
    [InlineData("a'b + ab'", "a,b", new[] { 1, 2 })]
    [InlineData("(a + b)'", "a,b", new[] { 0 })]
    [InlineData("(a + b)(c + d')", "a,b,c,d", new[] { 4, 6, 7, 8, 10, 11, 12, 14, 15 })]
    [InlineData("a + 0", "a", new[] { 1 })]
    [InlineData("a (not b)' + a b", "a,b", new[] { 3 })]
    [InlineData("a''", "a", new[] { 1 })]
    [InlineData("!a'", "a", new[] { 1 })]
    [InlineData("x1*x2 + x1'", "x1,x2", new[] { 0, 1, 3 })]
    [InlineData("a nand b", "a,b", new[] { 0, 1, 2 })]
    [InlineData("a nor b", "a,b", new[] { 0 })]
    [InlineData("a NAND b nand c", "a,b,c", new[] { 0, 2, 4, 6, 7 })]
    [InlineData("a or b and c", "a,b,c", new[] { 3, 4, 5, 6, 7 })]
    [InlineData("abc and d", "abc,d", new[] { 3 })]
    [InlineData("a && !b || a xor b", "a,b", new[] { 1, 2 })]
    [InlineData("a -> b", "a,b", new[] { 0, 1, 3 })]
    [InlineData("a <-> b", "a,b", new[] { 0, 3 })]
    public void ReadsNotation(string text, string variables, int[]? minterms)
    {
        if (minterms is null)
        {
            Assert.Throws<FormatException>(() => BooleanExpression.Parse(text));
            return;
        }
        var map = KarnaughMap.From(BooleanExpression.Parse(text));
        Assert.Equal(variables.Split(','), map.Variables);
        Assert.Equal(minterms, map.Minterms);
    }

    [Theory]
    [InlineData("a b")]
    [InlineData("a +")]
    [InlineData("(a + b")]
    [InlineData("a and or b")]
    public void RejectsSyntaxErrors(string text) => Assert.Throws<FormatException>(() => BooleanExpression.Parse(text));
}
