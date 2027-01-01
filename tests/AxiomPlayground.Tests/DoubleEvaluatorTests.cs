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
}
