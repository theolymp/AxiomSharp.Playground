using AxiomPlayground.Engine;
using Xunit;

namespace AxiomPlayground.Tests;

/// <summary>A control that is read but not listed joins the panel.</summary>
public class PanelJoinTests
{
    private const string Sound = "var tones = ToneGenerator.Sine(8000, 800, 440);\n";

    private static (PlaygroundSession Session, CellResult Result) Run(string code)
    {
        var session = new PlaygroundSession();
        return (session, session.RunCellAsync("a", code, ["a"]).Result);
    }

    [Fact]
    public void AControlLeftOutOfTheListAppearsAndActs()
    {
        var (session, result) = Run(Sound + """
            var gain = Knob("Gain", -18, 18, 12, unit: "dB"); var freq = Knob("Freq", 1, 20000, 12, unit: "Hz");
            Rack(tones, gain, v => [EqualizerBand.BandPass(v.Exact(freq), v.Exact(gain))])
            """);

        var panel = result.Picture!.Panel!;
        Assert.Null(panel.Output.Error);
        Assert.Equal(["Gain", "Freq"], panel.Controls.Select(c => c.Name));

        var moved = session.Live("a", new Dictionary<string, double> { ["Freq"] = 1000 })!;
        Assert.Null(moved.Error);
        Assert.NotEqual(panel.Output.Chain!.Stages[0].Data, moved.Chain!.Stages[0].Data);

        // the second number of a band-pass is q, so a negative "gain" is refused with the way to a gain in decibels
        var negative = session.Live("a", new Dictionary<string, double> { ["Gain"] = -6 })!;
        Assert.Contains("Peaking(frequency, gainDb, q)", negative.Error);
    }

    [Theory]
    [InlineData("var a = Knob(\"a\", 0, 10, 2); var b = Knob(\"b\", 0, 10, 3);\nLive(v => v[a] * v[b])")]
    [InlineData("var a = Knob(\"a\", 0, 10, 2); var b = Knob(\"b\", 0, 10, 3);\nRack(ToneGenerator.Sine(8000, 800, 440), v => [Gain(v[a]), Gain(v[b])])")]
    public void WithoutAListTheControlsAreThoseThatAreRead(string code)
        => Assert.Equal(["a", "b"], Run(code).Result.Picture!.Panel!.Controls.Select(c => c.Name));

    [Fact]
    public void AControlReadInABranchJoinsLaterAndKeepsItsValue()
    {
        var (session, result) = Run("var on = Switch(\"on\"); var k = Knob(\"k\", 0, 10, 2);\nLive(on, v => v.On(on) ? v[k] : 0)");
        Assert.Single(result.Picture!.Panel!.Controls);

        var joined = session.Live("a", new Dictionary<string, double> { ["on"] = 1 })!;
        Assert.Equal(["on", "k"], joined.Controls!.Select(c => c.Name));
        Assert.Equal("2", joined.Text);
        Assert.Equal("7", session.Live("a", new Dictionary<string, double> { ["k"] = 7 })!.Text);
    }

    [Fact]
    public void AControlKnownByNameOnlySaysHowToReadIt()
    {
        var result = Run("var a = Knob(\"a\", 0, 10, 2);\nLive(a, v => v[\"Freq\"])").Result;

        Assert.Null(result.Picture);
        Assert.Contains("var f = Knob(\"Freq\"", string.Join(";", result.Errors));
    }
}
