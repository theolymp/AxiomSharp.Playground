using AxiomPlayground.Engine;
using AxiomSharp.SignalProcessing;
using Xunit;

namespace AxiomPlayground.Tests;

public class PairFftTests
{
    // a tone, a weaker one and noise, so that large and small bins appear
    private static double[] Signal(int length)
    {
        var random = new Random(7);
        return [.. Enumerable.Range(0, length).Select(n => Math.Sin(0.31 * n) + 1e-3 * Math.Sin(1.7 * n) + 1e-6 * (random.NextDouble() - 0.5))];
    }

    // reference: the library's own estimate; an odd and an even number of segments
    [Theory]
    [InlineData(16385)]
    [InlineData(40000)]
    [InlineData(8192)]
    public void WelchMatchesTheLibrary(int length)
    {
        var x = Signal(length);
        var expected = SpectralEstimation.Welch(x, 8192, 0.5, 22050, WindowType.Hann);
        var actual = PairFft.Welch(x, 8192, 22050);
        Assert.Equal<IEnumerable<double>>(expected.Frequency, actual.Frequency);     // element by element
        double floor = 1e-9 * expected.Power.Max();
        for (int k = 0; k < expected.Power.Length; k++)
            Assert.InRange(Math.Abs(actual.Power[k] - expected.Power[k]), 0, 1e-9 * Math.Max(expected.Power[k], floor));
    }

    // two segments in one transform give the squared magnitudes of each on its own
    [Fact]
    public void TwoSegmentsStayApart()
    {
        var a = Signal(64);
        var b = a.Select((v, n) => Math.Cos(0.9 * n) - v / 3).ToArray();
        double[] first = new double[33], second = new double[33];
        new PairFft(64).Power(a, b, first, second);
        foreach (var (signal, power) in new[] { (a, first), (b, second) })
        {
            var exact = Fft.Transform(signal);
            for (int k = 0; k <= 32; k++)
                Assert.Equal(exact[k].Magnitude * exact[k].Magnitude, power[k], 1e-9);
        }
    }
}
