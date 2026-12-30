using AxiomPlayground.Engine;
using Xunit;

namespace AxiomPlayground.Tests;

/// <summary>Spectra and spectrograms of signals that are no sound.</summary>
public class GeneralSignalTests
{
    // two years of hourly values with a daily and a yearly rhythm
    private const string Hourly = "var x = Enumerable.Range(0, 730 * 24).Select(h => 10 - 8 * Math.Cos(2 * Math.PI * h / 8766.0) - 4 * Math.Cos(2 * Math.PI * h / 24.0)).ToArray();\n";

    [Theory]
    [InlineData("SpectrogramPlot(x, 24, unit: \"day\")", "frequency (1/day) over time (day)")]
    [InlineData("SpectrumPlot(x, 24, \"day\", (1, \"daily\"))", "dB over frequency (1/day)")]
    [InlineData("WaveformPlot(x, 24, \"day\")", "(day)")]
    [InlineData("SpectrogramPlot(t => Math.Sin(t * t), 20, 50)", "frequency (Hz) over time (s)")]
    [InlineData("SpectrogramPlot(Sequence.From(Enumerable.Range(0, 256).Select(n => (Rational)(n % 4))))", "frequency (Hz)")]
    [InlineData("SpectrumPlot(Sequence.From(Enumerable.Range(0, 256).Select(n => (Rational)(n % 4))), 100)", "frequency (Hz)")]
    [InlineData("SpectrogramPlot(ToneGenerator.Sine(8000, 4000, 440))", "frequency (Hz)")]
    public void AnySampledSignalIsDrawn(string call, string title)
    {
        var result = new NotebookRunner().Run(Hourly + call);
        Assert.True(result.Succeeded, string.Join(";", result.Errors));
        Assert.Contains(title, result.Picture!.Svg);
    }

    [Fact]
    public void FrequenciesBelowTwentyHertzAreShownForSlowSignals()
    {
        // 1 Hz sampled 500 times a second: the axis has to reach below 1 Hz, not only down to a tenth of the highest frequency (25 Hz)
        var svg = NotebookHelpers.SpectrumPlot(Enumerable.Range(0, 5000).Select(i => Math.Sin(2 * Math.PI * i / 500)), 500).Svg;
        Assert.Contains(">1</text>", svg);
    }

    [Fact]
    public void AFunctionThatNeedsTooManySamplesIsRefused()
        => Assert.Contains("samples", Assert.Throws<PlainMessageException>(() => NotebookHelpers.SpectrogramPlot(t => t, 1e6, 48000)).Message);
}
