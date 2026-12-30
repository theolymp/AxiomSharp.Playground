using System.Globalization;
using AxiomSharp.Audio;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;
using AxiomSharp.Streaming;

namespace AxiomPlayground.Engine;

/// <summary>A message for the reader that stands for itself: the cell shows it without the name of an exception type.</summary>
public sealed class PlainMessageException(string message) : Exception(message);

/// <summary>What the worker tells the page about an opened WAV file; <see cref="Error"/> is set when there is none.</summary>
public sealed record WavInfo(double Seconds, int Channels, string Rate, bool Cut, string? Error);

/// <summary>Sounds of a cell: players, opened WAV files and their measurements.</summary>
public static class Sound
{
    /// <summary>A player holds at most this much.</summary>
    public const int PlaySeconds = 10, PlayChannels = 2, PlayRate = 48000;

    /// <summary>An opened file may be this large, and this much of it is kept.</summary>
    public const int MaxFileBytes = 20 * 1024 * 1024, KeptSeconds = 60;

    private const int MinPlayRate = 3000;

    /// <summary>Reads an opened file; the message of the library says why a file cannot be read.</summary>
    public static (AudioBuffer<double>? Audio, WavInfo Info) Open(byte[] bytes)
    {
        static (AudioBuffer<double>?, WavInfo) Failed(string why) => (null, new WavInfo(0, 0, "", false, why));
        if (bytes.Length > MaxFileBytes) return Failed("The file is larger than 20 MB.");
        try
        {
            var audio = Wav.Read<double>(bytes.AsSpan());
            if (audio.Frames == 0) return Failed("The file holds no samples.");
            var keep = audio.SampleRate * KeptSeconds;
            bool cut = audio.Frames > keep;
            if (cut) audio = audio.Slice(0, (int)keep.ToDouble());
            return (audio, new WavInfo(audio.Duration.ToDouble(), audio.Channels, audio.SampleRate.ToString()!, cut, null));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return Failed(ex.Message);
        }
    }

    /// <summary>The waveform and the player of one sound, as it is: nothing is normalised.</summary>
    public static AudioClip Clip(string label, AudioBuffer<double> audio)
    {
        ArgumentNullException.ThrowIfNull(audio);
        if (audio.Frames == 0 || audio.Channels == 0) throw new PlainMessageException("The signal is empty; there is nothing to play.");
        RequireFinite(audio);
        var notes = new List<string>();
        double rate = audio.SampleRate.ToDouble();
        if (rate < MinPlayRate) throw new PlainMessageException($"A player needs at least {MinPlayRate} samples a second.");

        if (audio.Channels > PlayChannels)
        {
            notes.Add($"Only the first two of {audio.Channels} channels are played.");
            audio = AudioBuffer<double>.Stereo(audio.SampleRate, audio[0], audio[1]);
        }
        var longest = audio.SampleRate * PlaySeconds;
        if (audio.Frames > longest)
        {
            notes.Add($"Cut to the first {PlaySeconds} s of {Number(audio.Duration.ToDouble())} s.");
            audio = audio.Slice(0, (int)longest.ToDouble());
        }
        if (rate > PlayRate || !audio.SampleRate.IsInteger)
        {
            notes.Add($"Resampled from {audio.SampleRate} Hz to {PlayRate} Hz for playing.");
            audio = audio.Resample(PlayRate);
        }

        int clipped = 0;
        for (int c = 0; c < audio.Channels; c++)
            foreach (double v in audio[c])
                if (v > 32767.0 / 32768 || v < -1) clipped++;
        if (clipped > 0) notes.Add($"{clipped} samples lie outside full scale and are clipped.");

        int sampleRate = (int)(audio.SampleRate.ToDouble());
        var curves = Enumerable.Range(0, audio.Channels)
            .Select(c => (audio.Channels == 1 ? label : c == 0 ? "left" : "right", audio[c].ToArray())).ToArray();
        return new AudioClip(label, SignalPictures.Waveform(sampleRate, curves).Svg,
            Convert.ToBase64String(Wav.ToBytes(audio, SampleFormat.Int16)), notes);
    }

    /// <summary>Level, loudness, spectrum and spectrogram of a sound on one card.</summary>
    public static Picture Analyze(AudioBuffer<double> audio)
    {
        ArgumentNullException.ThrowIfNull(audio);
        if (audio.Frames == 0 || audio.Channels == 0) throw new PlainMessageException("The signal is empty; there is nothing to measure.");
        RequireFinite(audio);
        double rate = audio.SampleRate.ToDouble();
        var channels = Enumerable.Range(0, audio.Channels).Select(c => audio[c].ToArray()).ToArray();
        double peak = channels.Max(c => c.Max(Math.Abs));
        double meanSquare = channels.Average(c => c.Average(v => v * v));
        List<string> notes =
        [
            $"{Number(audio.Duration.ToDouble())} s, {audio.Channels} {(audio.Channels == 1 ? "channel" : "channels")}, {audio.SampleRate} Hz",
            $"Peak level: {Decibels(20 * Math.Log10(peak))} dBFS",
            $"RMS level: {Decibels(10 * Math.Log10(meanSquare))} dBFS",
            Loudness(channels, rate),
        ];

        var mono = new double[audio.Frames];
        foreach (var channel in channels)
            for (int i = 0; i < mono.Length; i++) mono[i] += channel[i] / channels.Length;
        var svg = "";
        if (mono.Length < 16) notes.Add("Too short for a spectrum.");
        else
        {
            NotebookHelpers.CheckBudget();
            int segment = Math.Min(8192, mono.Length);
            svg = SignalPictures.Spectrum([("spectrum", SpectralEstimation.Welch(mono, segment, 0.5, rate, WindowType.Hann))], []).Svg;
            if (mono.Length < 256) notes.Add("Too short for a spectrogram.");
            else svg += SignalPictures.Spectrogram(mono, rate, mono.Length < 1024 ? 256 : 1024).Svg;
        }
        return new Picture(svg, Notes: notes);
    }

    private static string Loudness(double[][] channels, double rate)
    {
        if (channels.Length is not (1 or 2 or 6)) return "Loudness: not measured for this channel layout.";
        if (rate < 8000 || rate > 768_000) return "Loudness: not measured at this sample rate.";
        if (channels[0].Length < 0.4 * rate) return "Loudness: needs at least 0.4 s.";
        double lufs = LoudnessMeter.Measure(channels, rate).Integrated;
        return double.IsFinite(lufs) ? $"Integrated loudness: {Decibels(lufs)} LUFS" : "Integrated loudness: silence";
    }

    private static void RequireFinite(AudioBuffer<double> audio)
    {
        for (int c = 0; c < audio.Channels; c++)
            SignalPictures.RequireFinite(audio[c]);
    }

    private static string Decibels(double v) => double.IsNegativeInfinity(v) ? "-∞" : v.ToString("0.00", CultureInfo.InvariantCulture);
    private static string Number(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
}
