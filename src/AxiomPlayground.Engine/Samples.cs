using AxiomSharp.Audio;

namespace AxiomPlayground.Engine;

/// <summary>
/// One of the sounds supplied with the playground. Recordings are files below <c>sounds/</c> of the web page, each with
/// a public domain or CC0 statement recorded in <c>sounds/CREDITS.txt</c>; one piece is computed and has no file.
/// </summary>
/// <param name="Key">The name in cells, examples and share links, and the variable of its cell.</param>
/// <param name="Title">What is heard.</param>
/// <param name="Credit">Who made it.</param>
/// <param name="Licence">The licence of the recording.</param>
/// <param name="Source">The page the licence was read on; null for the computed piece.</param>
public sealed record SampleSound(string Key, string Title, string Credit, string Licence, string? Source)
{
    /// <summary>The key of the computed piece, which works without a download.</summary>
    public const string Generated = "tones";

    private const string Commons = "https://commons.wikimedia.org/wiki/File:";

    public static IReadOnlyList<SampleSound> All { get; } =
    [
        new("piano", "Piano: Bach, Aria of the Goldberg Variations", "Kimiko Ishizaka, The Open Goldberg Variations", "CC0 1.0",
            Commons + "Kimiko_Ishizaka_-_01_-_Aria.ogg"),
        new("voice", "Voice: the opening of the Gettysburg Address", "Michael Scherer for LibriVox", "public domain",
            Commons + "LibriVox_-_Everrett_Copy_of_the_Gettysburg_Address_-_Michael_Scherer.ogg"),
        new("bird", "Bird: call of a guira cuckoo", "Tiago Lubiana", "CC0 1.0", Commons + "Guira_guira_340477.wav"),
        new("bell", "Bell: a 15 cm bell struck once", "stephan, pdsounds.org", "public domain", Commons + "Striking_a_bell_15cm_large.ogg"),
        new("drum", "Percussion: a bongo loop", "MarleneAyni", "CC0 1.0", Commons + "Bongo_sound.wav"),
        new(Generated, "Tones: a short tune computed here", "ToneGenerator of AxiomSharp", "no rights reserved", null),
    ];

    /// <summary>The file below <c>sounds/</c>; null for the computed piece.</summary>
    public string? File => Source is null ? null : Key + ".wav";

    public static SampleSound? Find(string key) => All.FirstOrDefault(s => s.Key == key);

    /// <summary>Eight notes of a broken chord, each a fundamental with two weaker harmonics that die away.</summary>
    public static AudioBuffer<double> Synthesize()
    {
        const int rate = 22050, note = rate * 2 / 5;
        int[] frequencies = [262, 330, 392, 523, 392, 330, 294, 262];
        var samples = new double[note * frequencies.Length];
        for (int n = 0; n < frequencies.Length; n++)
            for (int harmonic = 1; harmonic <= 3; harmonic++)
            {
                var sine = ToneGenerator.Sine(rate, note, harmonic * frequencies[n], 0.4 / (harmonic * harmonic))[0];
                for (int i = 0; i < note; i++)
                    samples[n * note + i] += sine[i] * Math.Min(1, i / 100.0) * Math.Exp(-5.0 * harmonic * i / rate) * Math.Min(1, (note - i) / 100.0);
            }
        return AudioBuffer<double>.FromInterleaved(rate, ChannelLayout.Mono, samples);
    }
}
