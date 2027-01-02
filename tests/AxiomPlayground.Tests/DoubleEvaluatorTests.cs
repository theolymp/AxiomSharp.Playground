using AxiomSharp.Core.NumberSystems;
using AxiomPlayground.Engine;
using AxiomSharp.Core.Expressions;
using Xunit;

namespace AxiomPlayground.Tests;

public class DoubleEvaluatorTests
{
    // log2 8 = 3, log10 1000 = 3, cube root of -8 = -2
    [Fact]
    public void LogarithmsAndCubeRootsAreEvaluatedDirectly()
    {
        var x = Var.New();
        Assert.Equal(3, DoubleEvaluator.Compile(Fn.Log2(x), x.Name)(8), 12);
        Assert.Equal(3, DoubleEvaluator.Compile(Fn.Log10(x), x.Name)(1000), 12);
        Assert.Equal(-2, DoubleEvaluator.Compile(Fn.Cbrt(x), x.Name)(-8), 12);
    }

    // odd roots are real left of zero: (-8)^(2/3) = 4; and 2 * 3 + 1/4 = 6.25
    [Fact]
    public void PowersAndTwoVariablesAreBuiltOnce()
    {
        var (x, y) = (Var.New(), Var.New());
        var power = DoubleEvaluator.Compile(Fn.Pow(x, new Rational(2, 3)), x.Name);
        Assert.Equal(4, power(-8), 12);
        Assert.Equal(4, power(8), 12);
        Assert.Equal(6.25, DoubleEvaluator.Compile(x * y + new Rational(1, 4), x.Name, y.Name)(2, 3), 12);
    }
}
