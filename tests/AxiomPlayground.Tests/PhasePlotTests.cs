using System.Text.RegularExpressions;
using AxiomPlayground.Engine;
using AxiomSharp.Core.Expressions;
using Xunit;

namespace AxiomPlayground.Tests;

public class PhasePlotTests
{
    [Fact]
    public void A_curve_that_comes_to_rest_stops_there()
    {
        var x = new VariableExpression("x");
        var y = new VariableExpression("y");

        // x = e^(-t), y = e^(-t): from (1, 1) the curve runs straight into the origin, 2000 steps would repeat it
        var svg = NotebookHelpers.PhasePlot(-x, -y, [(1, 1)]).Svg;

        var curve = Regex.Match(svg, "<path d=\"([^\"]*)\"[^>]*class=\"field-curve\"").Groups[1].Value;
        var points = curve.Count(c => c == 'L') + 1;
        // the way from (6, 6) at the edge of the traced area to the origin, in steps of 1.5e-3 of the window at the least
        Assert.InRange(points, 100, 1000);
    }
}
