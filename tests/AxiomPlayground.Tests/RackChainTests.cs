using AxiomPlayground.Engine;
using AxiomSharp.Audio;
using Xunit;

namespace AxiomPlayground.Tests;

public class RackChainTests
{
    private const string Noise = "var noise = ToneGenerator.WhiteNoise(48000, 4800, 1, 0.25);\n";
    private const string First = Noise + "var quiet = Rack(noise, Knob(\"level\", -40, 0, -6), v => [Gain(v[\"level\"])]);";
    private const string Second = "var late = Rack(quiet, Knob(\"wet\", 0, 1, 0), v => [Delay(0.01, 0, v[\"wet\"])]);";
    private static readonly string[] Order = ["a", "b", "c"];

    private static async Task<(PlaygroundSession, CellResult, CellResult)> ChainAsync()
    {
        var session = new PlaygroundSession();
        var a = await session.RunCellAsync("a", First, Order);
        var b = await session.RunCellAsync("b", Second, Order);
        Assert.True(a.Succeeded && b.Succeeded, string.Join(";", a.Errors.Concat(b.Errors)));
        return (session, a, b);
    }

    private static async Task<double> PeakAsync(PlaygroundSession session, string expression)
    {
        var result = await session.RunCellAsync("c", $"var rendered = {expression};\nrendered", Order);
        Assert.True(result.Succeeded, string.Join(";", result.Errors));
        var audio = (AudioBuffer<double>)result.Values.Single(v => v.Key == "rendered").Value!;
        return audio[0].ToArray().Max(Math.Abs);
    }

    [Fact]
    public async Task A_RackBehindARackNamesTheWholePath()
    {
        var (_, a, b) = await ChainAsync();

        // a cell that only declares its rack still shows it
        var first = a.Picture!.Panel!.Source!;
        var second = b.Picture!.Panel!.Source!;
        Assert.Equal("noise", second.Name);
        var link = Assert.Single(second.Links!);
        Assert.Equal(first.Id, link.Id);
        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal(["gain"], link.Chain.Stages.Select(s => s.Name));
        Assert.Equal(["delay"], b.Picture.Panel.Output.Chain!.Stages.Select(s => s.Name));
    }

    // the library computes the chain with the controls of the earlier rack as they are now, without running a cell again
    [Fact]
    public async Task Render_FollowsTheControlsOfTheRackBefore()
    {
        var (session, _, _) = await ChainAsync();
        double at6 = await PeakAsync(session, "Render(late)");
        session.Live("a", new Dictionary<string, double> { ["level"] = -26 });
        double at26 = await PeakAsync(session, "Render(late)");

        // 20 dB less is a tenth
        Assert.Equal(at6 / 10, at26, 12);
    }

    public static TheoryData<string> SoundExamples => [.. Examples.All.Where(e => e.Topic is "signals/studio" or "signals/effects").Select(e => e.Title)];

    // every cell of every sound example runs on the real recordings, as the page runs it
    [Theory]
    [MemberData(nameof(SoundExamples))]
    public void SoundExamplesRun(string title)
    {
        var result = ExampleRun.Of(Examples.All.Single(e => e.Title == title));

        Assert.True(result.Picture is not null, title);
    }

    [Theory]
    [InlineData("Rack(missing, Knob(\"k\", 0, 1, 0), v => [Gain(0)])", "missing")]
    [InlineData("Rack(Live(Knob(\"k\", 0, 1, 0), v => 1), Knob(\"k\", 0, 1, 0), v => [Gain(0)])", "Only a sound or an earlier rack")]
    public async Task UnknownSourcesAreNamed(string code, string message)
    {
        var result = await new PlaygroundSession().RunCellAsync("a", code, ["a"]);

        Assert.Contains(message, string.Join(";", result.Errors));
    }

    [Fact]
    public async Task AChainCanBeAnalysedAndListenedTo()
    {
        var (session, _, _) = await ChainAsync();

        var analysis = await session.RunCellAsync("c", "Analyze(late)", Order);
        var player = await session.RunCellAsync("c", "Listen(late)", Order);

        Assert.True(analysis.Succeeded && player.Succeeded, string.Join(";", analysis.Errors.Concat(player.Errors)));
        Assert.NotNull(analysis.Picture);
        Assert.NotEmpty(Assert.Single(player.Picture!.Clips!).Wav);
    }
}
