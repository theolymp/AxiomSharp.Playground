using AxiomPlayground.Engine;
using AxiomSharp.Colors;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomPlayground.Tests;

public class ColourPictureTests
{
    [Fact]
    public void SwatchesShowTheColourAndClipWhatTheScreenCannotShow()
    {
        var svg = NotebookHelpers.Swatches(("in", new Srgb<double>(1, 0.5, 0)), ("a < b", new Srgb<double>(1.2, -0.1, 0))).Svg;
        Assert.Contains("fill:#ff8000", svg); // 127.5 rounds to the even 128 = 80 hex
        Assert.Contains("fill:#ff0000", svg);
        Assert.Contains("a &lt; b", svg);
    }

    [Fact]
    public void ExactColoursGiveTheSamePicture()
        => Assert.Equal(NotebookHelpers.Swatches(("c", new Srgb<double>(0.4, 0.2, 0.6))).Svg,
            NotebookHelpers.Swatches(("c", new Srgb<Rational>((Rational)2 / 5, (Rational)1 / 5, (Rational)3 / 5))).Svg);

    [Fact]
    public void AStripRunsFromZeroToOne()
    {
        var svg = NotebookHelpers.ColorStrips(("grey", t => new Srgb<double>(t, t, t))).Svg;
        Assert.Contains("x=\"0\" y=\"0\"", svg);
        Assert.Contains("fill:#000000", svg);
        Assert.Contains("fill:#ffffff", svg);
    }

    [Fact]
    public void HalfTheLightIsLighterThanHalfTheCode()
    {
        // sRGB curve: 1.055 * 0.5^(1/2.4) - 0.055 = 0.73536, times 255 = 187.5 (rounds up) = bc hex
        var (black, white) = (new Srgb<double>(0, 0, 0), new Srgb<double>(1, 1, 1));
        var svg = NotebookHelpers.Swatches(("light", ColorMix.Mix(black, white, 0.5, MixSpace.LinearRgb)), ("code", ColorMix.Mix(black, white, 0.5, MixSpace.Srgb))).Svg;
        Assert.Contains("fill:#bcbcbc", svg);
        Assert.Contains("fill:#808080", svg);
    }

    [Fact]
    public void NothingToShowIsAPlainMessage()
        => Assert.Throws<PlainMessageException>(() => NotebookHelpers.Swatches(Array.Empty<(string, Srgb<double>)>()));
}
