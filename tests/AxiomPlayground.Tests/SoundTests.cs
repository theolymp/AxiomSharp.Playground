using AxiomPlayground.Engine;
using AxiomSharp.Audio;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Streaming;
using Xunit;

namespace AxiomPlayground.Tests;

public class SoundTests
{
    // a sound is given to the cell the way the page does it, through a file cell above
    private static CellResult Run(string code, AudioBuffer<double>? wav = null)
    {
        if (wav is null) return new NotebookRunner().Run(code);
        var session = new PlaygroundSession();
        Assert.Null(session.OpenFile("f", "t.wav", Wav.ToBytes(wav, SampleFormat.Float32)).Error);
        session.RunCellAsync("f", "#sound take file:t.wav", ["f", "c"]).Wait();
        return session.RunCellAsync("c", code, ["f", "c"]).Result;
    }

    private static Picture Card(string code, AudioBuffer<double>? wav = null)
    {
        var result = Run(code, wav);
        Assert.True(result.Errors.Count == 0, string.Join("; ", result.Errors));
        return result.Picture!;
    }

    private static AudioBuffer<double> Back(AudioClip clip) => Wav.Read<double>(Convert.FromBase64String(clip.Wav).AsSpan());

    private static byte[] File(int frames, int rate = 8000, double amplitude = 0.5)
        => Wav.ToBytes(ToneGenerator.Sine(rate, frames, 440, amplitude), SampleFormat.Int16);

    [Fact]
    public void TheReplyCarriesTheExactSamplesAsWav()
    {
        // multiples of 1/32768 are exact in 16 bits
        var clip = Assert.Single(Card("Listen(new double[] { 0, 0.5, -0.25, 1.0 / 32768, -1 }, 8000)").Clips!);
        var back = Back(clip);
        Assert.Equal(8000, back.SampleRate);
        Assert.Equal([0, 0.5, -0.25, 1.0 / 32768, -1], back[0].ToArray());
        Assert.Empty(clip.Notes);
        Assert.DoesNotContain("NaN", clip.Svg);
    }

    [Fact]
    public void ABufferAsTheCellValueGetsAPlayerAndSurvivesTheProtocol()
    {
        var result = Run("ToneGenerator.Sine(8000, 800, 440, 0.5)");
        var dto = PlaygroundProtocol.ToDto(result);
        var json = System.Text.Json.JsonSerializer.Serialize(dto, PlaygroundProtocol.Json);
        var page = PlaygroundProtocol.FromDto(System.Text.Json.JsonSerializer.Deserialize<CellDto>(json, PlaygroundProtocol.Json)!);
        var clip = Assert.Single(page.Picture!.Clips!);
        Assert.Equal(800, Back(clip).Frames);
        Assert.Equal(json.IndexOf(clip.Wav[..40], StringComparison.Ordinal), json.LastIndexOf(clip.Wav[..40], StringComparison.Ordinal));
    }

    [Fact]
    public void LongManyChannelAndFastSignalsAreCutAndSayIt()
    {
        var clip = Card("Listen(AudioBuffer<double>.Create(8000, ChannelLayout.Surround51, 88000))").Clips![0];
        var back = Back(clip);
        Assert.Equal(2, back.Channels);
        Assert.Equal(80000, back.Frames);       // 10 s of 11 s
        Assert.Contains(clip.Notes, n => n.Contains("first two of 6"));
        Assert.Contains(clip.Notes, n => n.Contains("10 s of 11 s"));

        var fast = Card("Listen(new double[9600], 96000)").Clips![0];
        Assert.Equal(48000, Back(fast).SampleRate);
        Assert.Contains(fast.Notes, n => n.Contains("Resampled from 96000 Hz"));
    }

    [Fact]
    public void ClippingSamplesAreStatedAndNothingIsNormalised()
    {
        var clip = Card("Listen(new double[] { 0.25, 1.5, -2 }, 8000)").Clips![0];
        Assert.Contains("2 samples lie outside full scale and are clipped.", clip.Notes);
        Assert.Equal(0.25, Back(clip)[0][0]);
    }

    [Theory]
    [InlineData("Listen(new double[0], 8000)", "empty")]
    [InlineData("Listen(new double[] { 0, double.NaN }, 8000)", "NaN or infinite")]
    [InlineData("Listen(new double[8], 100)", "at least 3000")]
    public void WhatCannotBePlayedGivesAPlainMessage(string code, string expected)
    {
        var message = Assert.Single(Run(code).Errors);
        Assert.Contains(expected, message);
        Assert.DoesNotContain("Exception", message);
    }

    [Fact]
    public void CompareShowsTwoPlayersInOrder()
    {
        var clips = Card("var a = ToneGenerator.Sine(8000, 800, 440, 0.5); Compare((\"before\", a), (\"after\", a.Gain(0.5)))").Clips!;
        Assert.Equal(["before", "after"], clips.Select(c => c.Label));
    }

    [Fact]
    public void AnalyzeMeasuresLevelsAndDrawsSpectrumAndSpectrogram()
    {
        // a sine of amplitude 1/2: peak -6.02 dBFS, RMS 3.01 dB below that
        var card = Card("Analyze(wav)", ToneGenerator.Sine(48000, 48000, 997, 0.5));
        Assert.Contains("Peak level: -6.02 dBFS", card.Notes!);
        Assert.Contains("RMS level: -9.03 dBFS", card.Notes!);
        // BS.1770: a 997 Hz sine at full scale in one channel reads -3.01 LUFS, at half amplitude 6.02 dB less
        Assert.Contains("Integrated loudness: -9.03 LUFS", card.Notes!);
        Assert.Equal(2, card.Svg.Split("<svg").Length - 1);
        Assert.DoesNotContain("NaN", card.Svg);
    }

    [Theory]
    [InlineData(1, "Too short for a spectrum.")]
    [InlineData(100, "Too short for a spectrogram.")]
    [InlineData(1000, "Loudness: needs at least 0.4 s.")]
    public void ShortSignalsAreAnalyzedAsFarAsTheyReach(int frames, string note)
    {
        var card = Card($"Analyze(AudioBuffer<double>.Mono(8000, new double[{frames}]))");
        Assert.Contains(note, card.Notes!);
        Assert.Contains("Peak level: -∞ dBFS", card.Notes!);
        Assert.DoesNotContain("NaN", card.Svg);
    }

    [Theory]
    // silence: the maximum power is 0
    [InlineData("SpectrumPlot((\"s\", SpectralEstimation.Periodogram(new double[256], 8000)))", null)]
    [InlineData("WaveformPlot(8000, (\"s\", new double[256]))", null)]
    [InlineData("SpectrogramPlot(new double[1024], 8000)", null)]
    [InlineData("WaveformPlot(8000, (\"one\", new double[] { 1 }))", null)]
    [InlineData("SpectrumPlot((\"one\", SpectralEstimation.Periodogram(new double[] { 1 }, 8000)))", "too short")]
    [InlineData("WaveformPlot(8000, (\"none\", new double[0]))", "empty")]
    [InlineData("SpectrogramPlot(new double[0], 8000)", "one window")]
    [InlineData("SpectrogramPlot(new double[6], 8000)", "one window")]
    [InlineData("WaveformPlot(8000, (\"nan\", new double[] { 1, double.NaN }))", "NaN or infinite")]
    [InlineData("SpectrogramPlot(Enumerable.Repeat(double.PositiveInfinity, 512).ToArray(), 8000)", "NaN or infinite")]
    [InlineData("SpectrumPlot((\"inf\", SpectralEstimation.Periodogram(new double[] { 1, double.PositiveInfinity, 0, 0 }, 8000)))", "NaN or infinite")]
    public void PicturesOfOddSignalsAreSensibleOrSayWhy(string code, string? message)
    {
        var result = Run(code);
        if (message is null)
        {
            Assert.True(result.Errors.Count == 0, string.Join("; ", result.Errors));
            Assert.DoesNotContain("NaN", result.Picture!.Svg);
            Assert.DoesNotContain("Infinity", result.Picture.Svg);
        }
        else Assert.Contains(message, Assert.Single(result.Errors));
    }

    [Fact]
    public void SliderFormulasComeFromTheTransferFunction()
    {
        var card = Card("""
            var f = Expression.Variable("f0"); var q = Expression.Variable("Q");
            SliderResponse(EqualizerBand.LowPass(f, q), (f, 1000, 50, 10000), (q, 0.7, 0.3, 8))
            """);
        var live = card.Live!;
        Assert.Equal("response", live.Kind);
        Assert.Equal([("f0", true), ("Q", false)], live.Parameters.Select(p => (p.Name, p.Log)));
        // H(s) = 1 / (p^2 + p/Q + 1) with p = s / (2 pi f0): numerator 1, 0, 0
        Assert.Equal(3, live.Response!.Numerator.Count);
        Assert.Equal(3, live.Response.Denominator.Count);
        Assert.DoesNotContain("NaN", card.Svg);
    }

    [Fact]
    public void ASliderOutsideItsRangeOrALetterWithoutSliderIsAPlainMessage()
    {
        const string letters = "var f = Expression.Variable(\"f0\"); var q = Expression.Variable(\"Q\"); ";
        Assert.Contains("between its ends", Assert.Single(Run(letters + "SliderResponse(EqualizerBand.LowPass(f, q), (f, 1, 50, 100))").Errors));
        Assert.Contains("needs a slider", Assert.Single(Run(letters + "SliderResponse(EqualizerBand.LowPass(f, q), (f, 60, 50, 100))").Errors));
    }
}
