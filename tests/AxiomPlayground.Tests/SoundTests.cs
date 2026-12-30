using AxiomPlayground.Engine;
using AxiomSharp.Audio;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Streaming;
using Xunit;

namespace AxiomPlayground.Tests;

public class SoundTests
{
    private static CellResult Run(string code, AudioBuffer<double>? wav = null)
    {
        var result = new NotebookRunner { Wav = wav }.Run(code);
        return result;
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
    public void WavWithoutAFileSaysThatOneIsNeeded()
    {
        var message = Assert.Single(Run("Listen(wav)").Errors);
        Assert.StartsWith("This cell uses wav: open a WAV file", message);
    }

    [Fact]
    public void AnOpenedFileIsWavInTheCells()
    {
        var session = new PlaygroundSession();
        var info = session.OpenWav(File(4000));
        Assert.Null(info.Error);
        Assert.Equal((0.5, 1, "8000", false), (info.Seconds, info.Channels, info.Rate, info.Cut));
        var result = session.RunCellAsync("1", "wav.Frames", ["1"]).Result;
        Assert.Equal("4000", result.Text);
    }

    [Fact]
    public void AnOpenedFileKeepsSixtySecondsAndHasALimit()
    {
        var (audio, info) = Sound.Open(File(61 * 8000));
        Assert.True(info.Cut);
        Assert.Equal(60 * 8000, audio!.Frames);
        Assert.Contains("20 MB", Sound.Open(new byte[Sound.MaxFileBytes + 1]).Info.Error);
    }

    [Theory]
    [InlineData(new byte[0])]
    [InlineData(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13 })]
    public void ABrokenFileGivesTheMessageOfTheLibrary(byte[] bytes)
    {
        var (audio, info) = Sound.Open(bytes);
        Assert.Null(audio);
        Assert.False(string.IsNullOrWhiteSpace(info.Error));
        Assert.DoesNotContain("   at ", info.Error);
        var library = Record.Exception(() => Wav.Read<double>(bytes.AsSpan()));
        if (library is not null) Assert.Equal(library.Message, info.Error);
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
    [InlineData("SpectrogramPlot(new double[100], 8000)", "one window")]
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
