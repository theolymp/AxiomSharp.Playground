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

    [Fact]
    public void BodePlotsCarryCoefficientsAndPhaseSamples()
    {
        var live = new QueryEngine().Run("bode 10/(s^2+s+10)").Pods[0].Live!;
        Assert.Equal("bode", live.Kind);
        Assert.Equal([10d], live.Bode!.Numerator);
        Assert.Equal([10d, 1, 1], live.Bode.Denominator);
        // two poles and no zero: the phase goes from 0 to -180 degrees
        Assert.InRange(live.Bode.Anchor[0], -1, 0);
        Assert.InRange(live.Bode.Anchor[^1], -180, -179);
    }

    [Fact]
    public void StepResponsesAreCurvesOfTheTimeFromZero()
    {
        var live = new QueryEngine().Run("step 1/(s+1) to 5").Pods[0].Live!;
        Assert.Equal(("curves", "t", 0d, 5d), (live.Kind, live.Variable, live.XMin, live.XMax));
        Assert.Equal(0, live.From);
    }

    [Theory]
    [InlineData("slopefield x - y through (0, 1)", "slope", 1, 1)]
    [InlineData("phase x' = y, y' = -x", "phase", 2, 4)]
    [InlineData("contour x^2 - y^2", "contour", 1, 0)]
    public void PlanePicturesCarryTheirFormulasAndStartPoints(string query, string kind, int programs, int starts)
    {
        var live = new QueryEngine().Run(query).Pods[0].Live!;
        Assert.Equal((kind, programs, starts), (live.Kind, live.Curves.Count, live.Starts!.Count));
        Assert.True(live.YMax > live.YMin);
        if (kind == "contour") Assert.NotEmpty(live.Levels!);
    }
}
