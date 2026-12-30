using System.Globalization;
using AxiomPlayground.Engine;
using Xunit;

namespace AxiomPlayground.Tests;

/// <summary>A control with a unit hands out its value in the base unit, so every function that takes seconds or hertz fits.</summary>
public class PanelUnitTests
{
    private static LiveOutput Read(string unit, double value, string read)
    {
        var result = new NotebookRunner().Run(
            $"var k = Knob(\"k\", 0, 1000, {value.ToString(CultureInfo.InvariantCulture)}, unit: \"{unit}\");\n" +
            $"Live(k, v => {{ Console.WriteLine({read}); return 1; }})");
        Assert.True(result.Succeeded, string.Join(";", result.Errors));
        return result.Picture!.Panel!.Output;
    }

    [Theory]
    [InlineData("ms", 300, 0.3)]
    [InlineData("s", 0.3, 0.3)]
    [InlineData("kHz", 2, 2000)]
    [InlineData("Hz", 440, 440)]
    [InlineData("%", 30, 0.3)]
    [InlineData("nF", 100, 1e-7)]
    [InlineData("kohm", 10, 10000)]
    [InlineData("cm", 30, 0.3)]
    [InlineData("km/h", 90, 25)]
    [InlineData("degC", 20, 293.15)]                  // the offset belongs to the conversion
    [InlineData("deg", 45, 0.78539816339744831)]      // pi/4
    [InlineData("dB", -6, -6)]                        // no unit of measurement: the number as shown
    [InlineData("steps", 7, 7)]
    public void TheValueArrivesInTheBaseUnit(string unit, double shown, double expected)
        => Assert.Equal(expected, NotebookHelpers.Knob("k", -1000, 1000, shown, unit: unit).BaseValue, Math.Abs(expected) * 1e-12);

    [Fact]
    public void ExactShownWholeAndQuantity()
    {
        Assert.Equal("3/10 300 300 3/10", Read("ms", 300, "$\"{v.Exact(k)} {v.Shown(k)} {v.Whole(k)} {v.Quantity(k).In(\"s\")}\"").Console.Trim());
        Assert.Equal("600", Read("ms", 300, "v[k] * 2000").Console.Trim());
    }

    [Fact]
    public void WhatHasNoExactOrNoConvertibleValueSaysSo()
    {
        Assert.Contains("contains π", Read("deg", 45, "v.Exact(k)").Error);
        Assert.Contains("no unit that can be converted", Read("dB", 3, "v.Quantity(k)").Error);
    }

    [Fact]
    public void ADelayTakesAKnobInMilliseconds()
    {
        string Data(string unit, string value)
        {
            var result = new NotebookRunner().Run(
                $"var k = Knob(\"k\", 0, 1000, {value}, unit: \"{unit}\");\n" +
                "Rack(ToneGenerator.Sine(48000, 440, 0.1, amplitude: 0.5), k, v => [Delay(v[k], 0.5, 0.4)])");
            Assert.True(result.Succeeded, string.Join(";", result.Errors));
            var output = result.Picture!.Panel!.Output;
            Assert.Null(output.Error);
            return string.Join(",", output.Chain!.Stages[0].P);
        }

        Assert.Equal(Data("s", "0.3"), Data("ms", "300"));
    }

    [Theory]
    [InlineData("k * 2")]
    [InlineData("-k")]
    [InlineData("Math.Sin(k)")]
    public void AControlUsedAsANumberSaysHowToReadIt(string code)
    {
        var result = new NotebookRunner().Run($"var k = Knob(\"k\", 0, 10, 2);\nLive(k, v => {code})");
        Assert.Contains("write v[time] * 2", string.Join(";", result.Errors));
    }
}
