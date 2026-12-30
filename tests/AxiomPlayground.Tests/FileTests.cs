using AxiomPlayground.Engine;
using AxiomSharp.Audio;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Streaming;
using Xunit;

namespace AxiomPlayground.Tests;

public class FileTests
{
    private static Task<CellResult> Run(PlaygroundSession session, string id, string code, params string[] order) => session.RunCellAsync(id, code, order);

    [Theory]
    [InlineData("#sound piano sample:piano", false, "piano", true, "piano")]
    [InlineData("#data runs file:my runs.csv", true, "runs", false, "my runs.csv")]
    public void AFileCellIsOneLine(string source, bool data, string name, bool sample, string from)
    {
        var cell = FileCell.Parse(source)!;
        Assert.Equal((data, name, sample, from), (cell.IsData, cell.Name, cell.IsSample, cell.From));
        Assert.Equal(source, cell.ToString());
    }

    [Theory]
    [InlineData("var x = 1;")]
    [InlineData("#sound 1a sample:piano")]
    [InlineData("#sound int sample:piano")]
    [InlineData("#sound a sample:piano\nvar x = 1;")]
    public void OtherTextIsNoFileCell(string source) => Assert.Null(FileCell.Parse(source));

    [Theory]
    [InlineData("take 1.wav", "take_1")]
    [InlineData("1.csv", "file_1")]
    [InlineData("int.wav", "int_file")]
    [InlineData("---.wav", "file")]
    [InlineData("piano.ogg", "piano2")]
    public void TheNameComesFromTheFileName(string file, string name) => Assert.Equal(name, FileCell.NameFor(file, ["piano"]));

    [Theory]
    // names, separator and decimal mark are recognised
    [InlineData("time,height\n0,1.5\n1,2.25")]
    [InlineData("time;height\r\n0;1,5\r\n1;2,25\r\n")]
    [InlineData("time\theight\n0\t1.5\n1\t2.25")]
    [InlineData("time height\n0   1.5\n1 2.25")]
    public void TablesAreReadExactly(string text)
    {
        var table = Dataset.Parse(text);
        Assert.Equal(2, table.Rows);
        Assert.Equal([new Rational(3, 2), new Rational(9, 4)], table["height"]);
        Assert.Equal([new Rational(0, 1), new Rational(1, 1)], table[0]);
    }

    [Fact]
    public void OneColumnWithADecimalCommaAndWithoutNames()
    {
        Assert.Equal([new Rational(1, 10), new Rational(5, 2)], Dataset.Parse("value\n0,1\n2,5")["value"]);
        Assert.Equal("column1", Dataset.Parse("1,2\n3,4").Columns[1].Name);
    }

    [Fact]
    public void WrongLinesAreNamed()
    {
        var message = Assert.Throws<PlainMessageException>(() => Dataset.Parse("a,b\n1,2\n3\n4,x")).Message;
        Assert.Contains("line 3 has 1 fields instead of 2", message);
        Assert.Contains("line 4: \"x\" is not a number", message);
        Assert.Throws<PlainMessageException>(() => Dataset.Parse(""));
        Assert.Throws<PlainMessageException>(() => Dataset.Parse("a,b"));
    }

    [Fact]
    public async Task TheNearestFileCellAboveIsAudioWavAndData()
    {
        var session = new PlaygroundSession();
        byte[] Sine(int frames) => Wav.ToBytes(ToneGenerator.Sine(8000, frames, 440, 0.5), SampleFormat.Int16);
        Assert.Null(session.OpenFile("a", "a.wav", Sine(100)).Error);
        Assert.Null(session.OpenFile("t", "t.csv", "x,y\n1,2\n3,5"u8.ToArray()).Error);
        Assert.Null(session.OpenFile("b", "b.wav", Sine(200)).Error);
        string[] order = ["a", "t", "b", "c"];
        Assert.Empty((await Run(session, "a", "#sound first file:a.wav", order)).Errors);
        Assert.Contains("2 rows, 2 columns", (await Run(session, "t", "#data t file:t.csv", order)).Text);
        Assert.Empty((await Run(session, "b", "#sound second file:b.wav", order)).Errors);
        var result = await Run(session, "c", "$\"{audio.Frames} {wav.Frames} {first.Frames} {data[\"y\"][1]} {t.Rows}\"", order);
        Assert.Equal("200 200 100 5 2", result.Text);
        Assert.NotNull((await Run(session, "c", "DataPlot(data)", order)).Picture);
    }

    [Theory]
    [InlineData("Listen(audio)", NotebookHelpers.NeedsSound)]
    [InlineData("Listen(wav)", NotebookHelpers.NeedsSound)]
    [InlineData("data.Rows", NotebookHelpers.NeedsData)]
    public void WithoutAFileCellTheCellSaysThatItNeedsOne(string code, string message) =>
        Assert.Contains(message, Assert.Single(new NotebookRunner().Run(code).Errors));

    [Fact]
    public async Task AUsersOwnFileIsAskedForAgain()
    {
        var result = await Run(new PlaygroundSession(), "a", "#sound take file:take.wav", "a");
        Assert.Contains("Open the file take.wav again", Assert.Single(result.Errors));
    }

    [Fact]
    public async Task AiffIsReadExactly()
    {
        using var stream = new MemoryStream();
        // FORM AIFF with one channel, two frames of 16 bits at 8000 Hz (80-bit extended number 0x400B FA00...)
        byte[] bytes = [.. "FORM"u8, 0, 0, 0, 50, .. "AIFF"u8, .. "COMM"u8, 0, 0, 0, 18, 0, 1, 0, 0, 0, 2, 0, 16,
            0x40, 0x0B, 0xFA, 0, 0, 0, 0, 0, 0, 0, .. "SSND"u8, 0, 0, 0, 12, 0, 0, 0, 0, 0, 0, 0, 0, 0x40, 0, 0xC0, 0];
        var session = new PlaygroundSession();
        Assert.Null(session.OpenFile("a", "a.aiff", bytes).Error);
        var result = await Run(session, "c", "$\"{audio.SampleRate} {audio[0][0]} {audio[0][1]}\"", "a", "c");
        Assert.Contains("Open", (await Run(session, "a", "#sound a file:a.aiff", "a", "c")).Errors.FirstOrDefault() ?? "Open");
        result = await Run(session, "c", "$\"{audio.SampleRate} {audio[0][0]} {audio[0][1]}\"", "a", "c");
        Assert.Equal("8000 0.5 -0.5", result.Text);
    }

    [Fact]
    public void AFileKeepsSixtySecondsAndHasALimit()
    {
        var (content, cut, _) = Files.Read("long.wav", Wav.ToBytes(ToneGenerator.Sine(8000, 61 * 8000, 440, 0.5), SampleFormat.Int16));
        Assert.True(cut);
        Assert.Equal(60 * 8000, ((AudioBuffer<double>)content!).Frames);
        Assert.Contains("20 MB", Files.Read("big.wav", new byte[Sound.MaxFileBytes + 1]).Error);
        Assert.Contains("2 MB", Files.Read("big.csv", new byte[Dataset.MaxBytes + 1]).Error);
    }

    [Theory]
    [InlineData(new byte[0])]
    [InlineData(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13 })]
    public void ABrokenFileGivesAMessage(byte[] bytes)
    {
        var (content, _, error) = Files.Read("x.wav", bytes);
        Assert.Null(content);
        Assert.False(string.IsNullOrWhiteSpace(error));
        Assert.DoesNotContain("   at ", error);
    }

    [Fact]
    public void EverySuppliedSoundHasAFileACreditAndFitsTheSize()
    {
        var credits = File.ReadAllText(Path.Combine(ExampleRun.Sounds, "CREDITS.txt"));
        long total = 0;
        foreach (var sample in SampleSound.All.Where(s => s.File is not null))
        {
            var file = new FileInfo(Path.Combine(ExampleRun.Sounds, sample.File!));
            Assert.True(file.Exists, sample.File);
            Assert.InRange(file.Length, 1, 1_000_000);
            total += file.Length;
            Assert.Contains(sample.File!, credits);
            Assert.Contains(sample.Source!, credits);
            Assert.True(sample.Licence is "CC0 1.0" or "public domain", sample.Licence);
            Assert.Null(Files.Read(sample.File!, File.ReadAllBytes(file.FullName)).Error);
        }
        Assert.InRange(total, 1, 4_000_000);
        Assert.Equal(SampleSound.All.Count - 1, Directory.GetFiles(ExampleRun.Sounds, "*.wav").Length);
    }

    public static TheoryData<string> FileExamples() => [.. Examples.All.Where(e => e.File is not null).Select(e => e.Title)];

    [Theory]
    [MemberData(nameof(FileExamples))]
    public void EveryExampleWithAFileRunsWithIt(string title)
    {
        var result = ExampleRun.Of(Examples.All.Single(e => e.Title == title));
        Assert.True(result.Succeeded, string.Join("; ", result.Errors));
        Assert.NotNull(result.Picture);
    }

    [Fact]
    public void EverySuppliedSoundHasAnExample() =>
        Assert.Empty(SampleSound.All.Select(s => s.Key).Except(Examples.All.Select(e => e.File).OfType<string>()));
}
