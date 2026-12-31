using System.Globalization;
using System.Text.RegularExpressions;
using AxiomPlayground.Engine;
using Xunit;

namespace AxiomPlayground.Tests;

/// <summary>Tick labels of the y axis stay inside the drawing, also with the larger type used on phones.</summary>
public class PlotMarginTests
{
    [Theory]
    [InlineData("balance (EUR)", 25000)]
    [InlineData("balance (EUR) over month", 250000)]
    [InlineData("small", 0.0025)]
    [InlineData("unit", 1)]
    public void LongLabelsMoveTheFrameInsteadOfBeingCutOff(string title, double height)
    {
        var svg = NotebookHelpers.StemPlot(title, ("a", [(1, height), (2, height / 2)])).Svg;
        var labels = Regex.Matches(svg, "<text x=\"([0-9.]+)\" y=\"[0-9.]+\" class=\"plot-tick\" text-anchor=\"end\">([^<]*)</text>")
            .Select(m => (End: double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), Text: m.Groups[2].Value))
            .Where(l => l.End < 300).ToList();
        Assert.NotEmpty(labels);
        // 17 px digits are about 9.5 px wide
        Assert.All(labels, l => Assert.True(l.End - (9.5 * l.Text.Length) >= 0, $"{l.Text} starts left of the drawing"));
    }
}
