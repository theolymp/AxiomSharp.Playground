using AxiomPlayground.Engine;
using Xunit;

namespace AxiomPlayground.Tests;

public class SampleTests
{
    public static TheoryData<string> Cells() => [.. Examples.All.Where(e => e.Mode == "nb").Select(e => e.Title)];

    [Theory]
    [MemberData(nameof(Cells))]
    public void EveryNotebookSampleRuns(string title)
    {
        var result = ExampleRun.Of(Examples.All.Single(e => e.Title == title));
        Assert.Empty(result.Errors);
    }

    [Fact]
    public async Task ASoundThatIsNotLoaded_IsExplained()
    {
        var session = new PlaygroundSession();
        var sound = await session.RunCellAsync("a", "drum.Frames", ["a"]);
        Assert.Contains("(CS0103). 'drum' is a supplied sound: load it", Assert.Single(sound.Errors));

        var other = await session.RunCellAsync("a", "trumpet.Frames", ["a"]);
        Assert.EndsWith("(CS0103)", Assert.Single(other.Errors));
    }

    [Fact]
    public void OnlyTheSampleAboutReadingTextParsesAString()
    {
        var parsing = Examples.All.Where(e => e.Mode == "nb" && e.Text.Contains("P(\"", StringComparison.Ordinal)).ToList();
        var sample = Assert.Single(parsing);
        Assert.Contains("reads plain math text", sample.Description, StringComparison.Ordinal);
    }
}
