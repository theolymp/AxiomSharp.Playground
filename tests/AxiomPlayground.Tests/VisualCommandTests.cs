using AxiomPlayground.Engine;
using Xunit;

namespace AxiomPlayground.Tests;

public class VisualCommandTests
{
    private static QueryResult Run(string input)
    {
        var r = new QueryEngine().Run(input);
        Assert.False(r.IsError, r.Error);
        return r;
    }

    [Theory]
    [InlineData("bode 10/(s^2+s+10)")]
    [InlineData("step 10/(s^2+s+10)")]
    [InlineData("step response of 1/(s+1) to 5")]
    [InlineData("slopefield x - y")]
    [InlineData("slope field y' = x*y through (0, 1), (1, -1) from -2 to 2")]
    [InlineData("phase y, -x")]
    [InlineData("phase x' = y, y' = -sin x - y/4 through (-3, 2.5)")]
    [InlineData("karnaugh 0,1,2,5,8,9,10 dontcare 3 vars a,b,c,d")]
    [InlineData("karnaugh a and b or not c")]
    [InlineData("karnaugh ab' + (c + d)'")]
    [InlineData("karnaugh a nand b")]
    [InlineData("graph A->B, B->C")]
    [InlineData("plot3d sin(x) cos(y)")]
    [InlineData("plot3d z = 1/(x^2 + y^2) from -1 to 1")]
    [InlineData("contour x^2 - y^2")]
    [InlineData("vectorfield (-y, x)")]
    public void CommandsDrawAPicture(string input) => Assert.StartsWith("<svg", Run(input).Pods[0].Svg);

    [Fact]
    public void WeightedGraphShowsTheSpanningTreeWeight()
    {
        // the tree takes A-C (1), C-B (2) and B-D (5); A-B (4) and C-D (8) would close cycles or cost more
        var r = Run("graph A-B:4, A-C:1, C-B:2, B-D:5, C-D:8");
        Assert.Equal("8", r.Pods[^1].Latex);
    }

    [Theory]
    [InlineData("graph sin x")]
    [InlineData("graph x-1")]
    [InlineData("graph x-1, x-2")]
    public void FunctionsAreStillPlotted(string input) => Assert.Equal(IntentKind.Plot, IntentDetector.Detect(input).Kind);

    [Theory]
    [InlineData("bode s*t")]
    [InlineData("phase y")]
    [InlineData("slopefield x through 1")]
    [InlineData("plot3d x + a")]
    [InlineData("vectorfield x")]
    public void WrongInputIsExplained(string input) => Assert.True(new QueryEngine().Run(input).IsError);

    [Fact]
    public void EveryFormulaLineExampleRuns()
    {
        foreach (var example in Examples.All.Where(e => e.Mode == "ask")) Run(example.Text);
    }
}
