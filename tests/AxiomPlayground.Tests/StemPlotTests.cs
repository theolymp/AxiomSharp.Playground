using AxiomPlayground.Engine;
using Xunit;

namespace AxiomPlayground.Tests;

public class StemPlotTests
{
    [Fact]
    public void NamesStandOnTheAxisInsteadOfNumbers()
    {
        var result = new NotebookRunner().Run("StemPlot(\"ink in percent\", [\"cyan\", \"total\"], (\"ink\", [(1, 40), (2, 90)]))", []);
        Assert.True(result.Succeeded, string.Join("; ", result.Errors));
        Assert.Contains(">cyan</text>", result.Picture!.Svg);
        Assert.Contains(">total</text>", result.Picture.Svg);
        Assert.DoesNotContain(">1.5</text>", result.Picture.Svg);
    }
}
