using AxiomPlayground.Engine;
using Xunit;

namespace AxiomPlayground.Tests;

public class SignalPictureTests
{
    private static List<Example> Group() => [.. Examples.All.Where(e => e.Topic is "signals/spectra" or "signals/filters" or "signals/levels" or "signals/sound-files" or "control/systems" or "control/optimal" or "physics/acoustics")];

    [Fact]
    public void EveryDrawnExampleGivesASmallPicture()
    {
        foreach (var example in Group().Where(e => e.Mode == "nb"))
        {
            var result = ExampleRun.Of(example);
            Assert.True(result.Errors.Count == 0, $"{example.Title}: {string.Join("; ", result.Errors)}");
            Assert.Equal(example.Kinds.Contains("plot") || example.Kinds.Contains("interactive"), result.Picture is not null);
            if (result.Picture is not { } picture) continue;
            // the images of a spectrogram are its pixels; everything that is drawn as lines stays small
            var drawn = System.Text.RegularExpressions.Regex.Replace(picture.Svg, "href=\"data:[^\"]*\"", "");
            Assert.DoesNotContain("NaN", drawn);
            Assert.True(drawn.Length < 150_000, $"{example.Title}: {drawn.Length} characters");
            Assert.True(picture.Svg.Length < 1_200_000, $"{example.Title}: {picture.Svg.Length} characters");
        }
    }

    [Fact]
    public void TheSpectrogramIsAnImageForBothThemesWithAxesAndAColourBar()
    {
        var noise = new Random(1);
        double[] x = [.. Enumerable.Range(0, 20000).Select(_ => noise.NextDouble() - 0.5)];
        var svg = NotebookHelpers.SpectrogramPlot(x, 8000).Svg;
        Assert.Contains("class=\"spectro-light\"", svg);
        Assert.Contains("class=\"spectro-dark\"", svg);
        Assert.Contains(">time (s)</text>", svg);
        Assert.Contains(">frequency (Hz)</text>", svg);
        Assert.Contains(">dB</text>", svg);
        var (width, height, pixels) = Image(svg);
        Assert.Equal((720, 300), (width, height));
        Assert.Contains((byte)255, pixels); // the strongest value has the last colour
    }

    /// <summary>A tone of 1000 Hz sampled 8000 times a second lies a quarter of the way up the axis to 4000 Hz.</summary>
    [Theory]
    [InlineData(false, 0.75)]
    // on the logarithmic axis from 8000/256 = 31.25 Hz to 4000 Hz: 1 - log(1000/31.25)/log(128) = 1 - 5/7
    [InlineData(true, 2.0 / 7)]
    public void TheToneIsBrightestInItsRow(bool logarithmic, double fromTheTop)
    {
        double[] tone = [.. Enumerable.Range(0, 4000).Select(i => Math.Sin(2 * Math.PI * 1000 * i / 8000))];
        var (width, height, pixels) = Image(NotebookHelpers.SpectrogramPlot(tone, 8000, logFrequency: logarithmic).Svg);
        int column = width / 2;
        int brightest = Enumerable.Range(0, height).MaxBy(r => pixels[r * width + column]);
        Assert.InRange(brightest, fromTheTop * height - 3, fromTheTop * height + 3);
    }

    [Theory]
    [InlineData(16000, 8000, 256)]    // 32 ms of 8000 Hz
    [InlineData(480000, 48000, 2048)] // 1536 samples, nearest power of two
    [InlineData(300, 48000, 64)]      // a short signal: at most a quarter of it
    public void TheWindowFollowsLengthAndRate(int length, double rate, int window)
        => Assert.Equal(window, SignalPictures.SpectrogramWindow(length, rate));

    [Fact]
    public void SoundsNeedNoArrays()
    {
        var result = new NotebookRunner().Run("""
            var tone = ToneGenerator.Sine(8000, 4000, 440);
            Stack(WaveformPlot(tone), WaveformPlot(("a", tone), ("b", tone)), SpectrumPlot(tone), SpectrumPlot(("a", tone)),
                SpectrogramPlot(tone), SpectrogramPlot(tone[0].ToArray().Select(v => v / 2), 8000), Listen(tone[0].ToArray().Take(100), 8000))
            """);
        Assert.Empty(result.Errors);
        var noChannel = new NotebookRunner().Run("SpectrogramPlot(ToneGenerator.Sine(8000, 4000, 440), channel: 1)");
        Assert.Contains("no channel 1", Assert.Single(noChannel.Errors));
    }

    [Fact]
    public void NoExampleCopiesAChannelOnlyToSatisfyAType()
        => Assert.All(Examples.All, e => Assert.DoesNotContain("[0].ToArray()", e.Text));

    // reads the pixels back from the first image of a picture, as a PNG reader would
    private static (int Width, int Height, byte[] Pixels) Image(string svg)
    {
        var uri = System.Text.RegularExpressions.Regex.Match(svg, "data:image/png;base64,([^\"]+)").Groups[1].Value;
        var file = Convert.FromBase64String(uri);
        int Number(int at) => System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(at));
        int width = 0, height = 0;
        var data = new MemoryStream();
        for (int at = 8; at < file.Length; at += 12 + Number(at))
        {
            var type = System.Text.Encoding.ASCII.GetString(file, at + 4, 4);
            if (type == "IHDR") (width, height) = (Number(at + 8), Number(at + 12));
            if (type == "IDAT") data.Write(file, at + 8, Number(at));
        }
        data.Position = 0;
        var rows = new MemoryStream();
        new System.IO.Compression.ZLibStream(data, System.IO.Compression.CompressionMode.Decompress).CopyTo(rows);
        var pixels = new byte[width * height];
        for (int y = 0; y < height; y++) Array.Copy(rows.GetBuffer(), y * (width + 1) + 1, pixels, y * width, width);
        return (width, height, pixels);
    }

    [Theory]
    [InlineData(-6, -2)] // only negative values once gave an empty picture
    [InlineData(-3, 5)]
    [InlineData(2, 7)]
    public void StemsShowEveryValueInsideThePicture(double a, double b)
    {
        var svg = SignalPictures.Stems("levels", [("s", [(1, a), (2, b)])]).Svg;
        var stems = System.Text.RegularExpressions.Regex.Matches(svg, "<line x1=\"([\\d.-]+)\" y1=\"([\\d.-]+)\" x2=\"[\\d.-]+\" y2=\"([\\d.-]+)\" style=\"stroke:[^\"]*\" stroke-width=\"3\"");
        Assert.Equal(2, stems.Count);
        double Y(int stem, int end) => double.Parse(stems[stem].Groups[end].Value, System.Globalization.CultureInfo.InvariantCulture);
        Assert.All([Y(0, 2), Y(0, 3), Y(1, 2), Y(1, 3)], y => Assert.InRange(y, 0, 260)); // the picture is 260 high
        // up is a smaller y; the lengths have the ratio of the values
        Assert.Equal(a / b, (Y(0, 2) - Y(0, 3)) / (Y(1, 2) - Y(1, 3)), 0.02);
    }

    [Fact]
    public void AStemAtZeroStandsClearOfTheFrame()
    {
        var svg = SignalPictures.Stems("weights", [("s", [(0, 1), (1, 0), (7, 1)])]).Svg;
        double Number(string pattern) => double.Parse(System.Text.RegularExpressions.Regex.Match(svg, pattern).Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        // the line is 3 wide, so its middle has to be at least 1.5 inside the frame
        var stem = Number("<line x1=\"([\\d.-]+)\"[^>]*stroke-width=\"3\"");
        Assert.True(stem >= Number("<rect x=\"([\\d.-]+)\"[^>]*plot-frame") + 1.5);
    }
}
