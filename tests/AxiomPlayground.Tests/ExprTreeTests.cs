using AxiomPlayground.Engine;
using Xunit;

namespace AxiomPlayground.Tests;

public class ExprTreeTests
{
    private static ExprNode Tree(string text) => ExprTree.Build(FormulaParsers.Default.Parse(text));

    [Fact]
    public void SumOfPowerAndConstant()
    {
        // x^2 + 1 parses to Add(Power(x, 2), 1)
        var t = Tree("x^2 + 1");
        Assert.Equal("Add[Power[x,2],1]", t.Compact());
        Assert.Equal("Add", t.Kind);
        Assert.Equal(["Power", "Constant"], t.Children.Select(c => c.Kind));
        Assert.Equal(5, t.Count);
    }

    [Fact]
    public void FunctionNodeCarriesItsName()
    {
        // sin(x) / 2: Divide over Function(sin) and the constant 2
        var t = Tree("sin(x) / 2");
        Assert.Equal("Divide[sin[x],2]", t.Compact());
        var fn = t.Children[0];
        Assert.Equal("Function", fn.Kind);
        Assert.Equal("sin", fn.Label);
        Assert.Equal("Variable", fn.Children[0].Kind);
    }

    [Fact]
    public void RationalConstantsAndNegation()
    {
        var t = Tree("-x");
        Assert.Equal("Negate[x]", t.Compact());
    }

    [Fact]
    public void LeafHasNoChildren()
    {
        var t = Tree("x");
        Assert.True(t.IsLeaf);
        Assert.Equal("x", t.Compact());
    }

    [Fact]
    public void FormulaLineResultCarriesATreePod()
    {
        var r = new QueryEngine().Run("derivative of x^3");
        var pod = Assert.Single(r.Pods, p => p.Kind == PodKind.Tree);
        Assert.Equal("Multiply[3,Power[x,2]]", pod.Tree!.Compact());
    }

    [Fact]
    public void NotebookExpressionValueCarriesATree()
    {
        var r = new NotebookRunner().Run("(x * x) + 1");
        Assert.True(r.Succeeded, string.Join("; ", r.Errors));
        Assert.NotNull(r.Tree);
        Assert.Equal("Add", r.Tree!.Kind);
        Assert.Null(new NotebookRunner().Run("1 + 1").Tree);
    }
}
