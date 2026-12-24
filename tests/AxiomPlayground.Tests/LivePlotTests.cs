using AxiomPlayground.Engine;
using Xunit;

namespace AxiomPlayground.Tests;

public class LivePlotTests
{
    [Fact]
    public void LettersBesidesTheVariableBecomeSliders()
    {
        var r = new QueryEngine().Run("plot sin(a x) from 0 to 6");
        Assert.False(r.IsError, r.Error);
        var live = r.Pods[0].Live!;
        Assert.Equal("x", live.Variable);
        Assert.Equal((0, 6), (live.XMin, live.XMax));
        Assert.Equal(new LiveParameter("a", 1), Assert.Single(live.Parameters));
        // a*x then sin, in postfix order
        Assert.Equal("p0 x * sin", live.Curves[0].Program);
        Assert.StartsWith("<svg", r.Pods[0].Svg);
    }

    [Fact]
    public void TooManyLettersAreRefused() => Assert.True(new QueryEngine().Run("plot a+b+c+d+f+x").IsError);
}
