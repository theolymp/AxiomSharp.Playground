using System.Globalization;
using System.Text.RegularExpressions;
using AxiomPlayground.Engine;
using Xunit;

namespace AxiomPlayground.Tests;

/// <summary>The mathematics that the examples claim, checked against an independent calculation.</summary>
public class CorrectedExamplesTests
{
    private static Example Find(string title) => Examples.All.Single(e => e.Title == title);

    private static string Console(string title, params (string Name, double Value)[] controls)
    {
        var (session, result) = ExampleRun.InSession(Find(title));
        if (controls.Length == 0) return result.Picture?.Panel?.Output.Console ?? result.Console;
        var output = session.Live("code", controls.ToDictionary(c => c.Name, c => c.Value))!;
        Assert.Null(output.Error);
        return output.Console;
    }

    // the logistic map in doubles, after a long run: the shortest period up to 64 of what remains, 0 for none
    private static int Period(double r)
    {
        var x = 0.35;
        for (int i = 0; i < 5000; i++) x = r * x * (1 - x);
        var tail = new double[200];
        for (int i = 0; i < tail.Length; i++) tail[i] = x = r * x * (1 - x);
        return Enumerable.Range(1, 64).FirstOrDefault(p => Enumerable.Range(0, tail.Length - p).All(i => Math.Abs(tail[i] - tail[i + p]) < 1e-9));
    }

    [Fact]
    public void TheOrbitStartsWhereTheMapIsChaotic()
    {
        Assert.Equal(4, Period(3.5));
        Assert.Equal(0, Period(3.9));
        Assert.Contains("Knob(\"r\", 2.5, 4, 3.9", Find("An exact orbit of a chaotic map").Text);
    }

    [Fact]
    public void TheActiveFilterStartsAsButterworth()
    {
        // 1/(2 s^2 + 2 s + 1) has |H|^2 = 1/(1 + 4 w^4): maximally flat, corner at 1/sqrt 2
        Assert.Contains("H(s) = (1/2) / (s^2 + s + 1/2)", Console("Active second-order filter"));
    }

    [Fact]
    public void TheTiltedSquareIsASquare()
    {
        var corners = Regex.Matches(Find("A tilted square in space").Text, @"Create3D\((-?\d+), (-?\d+), (-?\d+)\)")
            .Select(m => Enumerable.Range(1, 3).Select(i => int.Parse(m.Groups[i].Value, CultureInfo.InvariantCulture)).ToArray()).ToList();
        Assert.Equal(4, corners.Count);
        var sides = Enumerable.Range(0, 4).Select(i => corners[(i + 1) % 4].Zip(corners[i], (a, b) => a - b).ToArray()).ToList();
        Assert.All(sides, s => Assert.Equal(sides[0].Sum(c => c * c), s.Sum(c => c * c)));
        Assert.All(Enumerable.Range(0, 4), i => Assert.Equal(0, sides[i].Zip(sides[(i + 1) % 4], (a, b) => a * b).Sum()));
    }

    [Fact]
    public void TheGasTemperatureFollowsFromTheGasLaw()
    {
        var text = ExampleRun.Of(Find("22.4 litres of gas at rest")).Text!;
        Assert.Equal(101325 * 0.0224 / 8.31446261815324, double.Parse(text, CultureInfo.InvariantCulture), 1e-9);
    }

    [Fact]
    public void SideLobesAppearAboveOneWavelength()
    {
        const string knob = "length (tenths of a wavelength)";
        Assert.Contains("lobes: 1", Console("Longer is not always sharper", (knob, 10)));
        Assert.Contains("lobes: 3", Console("Longer is not always sharper", (knob, 12)));
    }

    [Fact]
    public void CornerAndImageHaveTheRightUnitAndSign()
    {
        Assert.Contains("corner at 1000 rad/s (159 Hz)", Console("RC filter with a slider"));
        // 1/30 + 1/15 = 1/10, and a real image is inverted
        Assert.Contains("image at 15 cm, magnification -1/2", Console("Where the image is"));
    }

    [Fact]
    public void TheNewKnobsGiveExactResults()
    {
        Assert.Contains("7000 Hz looks like 1000 Hz, turned upside down", Console("Aliasing"));
        // (prior a + successes) / (prior a + prior b + trials)
        Assert.Contains("posterior mean 2/3", Console("Learning from trials"));
        // derivative + h x0 + h^2 / 3 = -3/4 + 1/2 + 1/3
        Assert.Contains("difference quotient 1/12", Console("From secant to tangent"));
        // 8 (n - 1)(2n - 1) / (6 n^2) at n = 8
        Assert.Contains("sum 35/16", Console("Riemann sums"));
        // Routh: s^3 + 3 s^2 + 2 s + K is stable for K < 3 * 2
        Assert.Contains("unstable", Console("Where the root locus leaves the axis", ("K", 7)));
        Assert.Contains("K = 5: stable", Console("Where the root locus leaves the axis", ("K", 5)));
        // a pole pair on the unit circle
        Assert.Contains("stable: False", Console("Poles, zeros and stability", ("radius", 1)));
    }

    // a member with the name of a type (signal.Length, rectangle.Area) does not make the example one about that type
    [Fact]
    public void TheLibraryLineNamesNoTypeForAMember()
    {
        var wrong = Examples.All.Where(e => e.Mode == "nb").SelectMany(e =>
        {
            var code = Regex.Replace(Regex.Replace(e.Text, "\"(?:[^\"\\\\]|\\\\.)*\"", "\"\""), "//.*", "");
            return e.Library.Where(type =>
            {
                var parts = type.Split('.', '+');
                var name = parts[^1].Split('-')[0];
                if (name is not ("Length" or "Power" or "Area" or "Drive" or "Constant")) return false;
                var uses = Regex.Matches(code, @"(\w*)(\.?)\b" + name + @"\b");
                return uses.Count > 0 && uses.All(m => m.Groups[2].Value == "." && m.Groups[1].Value != parts[^2]);
            }).Select(type => $"{e.Title}: {type}");
        });
        Assert.Equal("", string.Join("; ", wrong));
    }
}
