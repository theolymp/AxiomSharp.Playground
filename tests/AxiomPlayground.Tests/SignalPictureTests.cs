using AxiomPlayground.Engine;
using Xunit;

namespace AxiomPlayground.Tests;

public class SignalPictureTests
{
    private static List<Example> Group() => [.. Examples.All.Where(e => e.Group == "Signals and audio")];

    [Fact]
    public void EveryDrawnExampleGivesASmallPicture()
    {
        foreach (var example in Group().Where(e => e.Mode == "nb"))
        {
            var result = new NotebookRunner().Run(example.Text);
            Assert.True(result.Errors.Count == 0, $"{example.Title}: {string.Join("; ", result.Errors)}");
            Assert.Equal(example.Drawn, result.Picture is not null);
            if (result.Picture is not { } picture) continue;
            Assert.DoesNotContain("NaN", picture.Svg);
            Assert.True(picture.Svg.Length < 150_000, $"{example.Title}: {picture.Svg.Length} characters");
        }
    }

    [Fact]
    public void TheSpectrogramHasAtMostFourThousandCells()
    {
        var noise = new Random(1);
        double[] x = [.. Enumerable.Range(0, 20000).Select(_ => noise.NextDouble() - 0.5)];
        var svg = NotebookHelpers.SpectrogramPlot(x, 8000).Svg;
        Assert.InRange(svg.Split('h').Length, 100, 8100);
    }
}
