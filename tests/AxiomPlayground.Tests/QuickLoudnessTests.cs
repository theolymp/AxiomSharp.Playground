using AxiomPlayground.Engine;
using AxiomSharp.SignalProcessing;
using Xunit;

namespace AxiomPlayground.Tests;

public class QuickLoudnessTests
{
    // the reference is the full meter of the library
    [Theory]
    [InlineData(44100, 1)]
    [InlineData(48000, 2)]
    [InlineData(8000, 6)]
    public void IsTheIntegratedLoudnessOfTheLibrary(int rate, int count)
    {
        // noise with a loud and a quiet half, so that both gates have work to do
        var random = new Random(7);
        var channels = Enumerable.Range(0, count)
            .Select(_ => Enumerable.Range(0, 3 * rate).Select(n => (random.NextDouble() - 0.5) * (n < rate ? 1 : 0.01)).ToArray())
            .ToArray();
        Assert.Equal(LoudnessMeter.Measure(channels, rate).Integrated, QuickLoudness.Integrated(channels, rate), 1e-9);
    }

    [Fact]
    public void AnalyzeOfTheSuppliedPianoStatesTheValuesOfTheLibrary()
    {
        var piano = AxiomSharp.Audio.Wav.Read<double>(File.ReadAllBytes(Path.Combine(ExampleRun.Sounds, "piano.wav")).AsSpan());
        var channel = piano[0].ToArray();
        double lufs = LoudnessMeter.Measure([channel], 44100).Integrated;
        var card = NotebookHelpers.Analyze(piano);
        Assert.Contains(FormattableString.Invariant($"Integrated loudness: {lufs:0.00} LUFS"), card.Notes!);
    }

    [Fact]
    public void SilenceHasNoLoudness() =>
        Assert.Equal(double.NegativeInfinity, QuickLoudness.Integrated([new double[48000]], 48000));
}
