using System.Text.Json;
using AxiomPlayground.Engine;
using Xunit;

namespace AxiomPlayground.Tests;

public class LayoutTests
{
    [Fact]
    public void LegendIsDrawnBelowThePlotFrame()
    {
        var svg = new QueryEngine().Run("plot sin x, cos x").Pods[0].Svg!;
        // the drawing is 380 units high; the two legend rows are added under it and no longer lie inside the frame
        Assert.Contains("viewBox=\"0 0 640 424\"", svg);
        Assert.Contains("y=\"394\" class=\"plot-legend\"", svg);
    }

    [Fact]
    public void LargeExpressionTreesCanBeSentToThePage()
    {
        // 28 terms make a left-deep sum that used to exceed the serializer's default depth of 64
        var result = new QueryEngine().Run("expand (x + y + z)^6");
        Assert.False(result.IsError, result.Error);
        Assert.NotEmpty(JsonSerializer.Serialize(result.Pods, PlaygroundProtocol.Json));
    }
}
