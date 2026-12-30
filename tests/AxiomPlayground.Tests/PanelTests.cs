using AxiomPlayground.Engine;
using Xunit;

namespace AxiomPlayground.Tests;

public class PanelTests
{
    private const string Gain = """
        var k = Knob("gain", 0, 10, 2);
        var f = Knob("frequency", 20, 20000, 1000, unit: "Hz", log: true);
        Live([k, f], v => v.Exact(k) * v.Exact(k))
        """;

    [Fact]
    public void Panel_ShowsTheResultAtTheStartValues()
    {
        var result = new NotebookRunner().Run(Gain);

        Assert.True(result.Succeeded, string.Join(";", result.Errors));
        var panel = result.Picture!.Panel!;
        Assert.Equal(["gain", "frequency"], panel.Controls.Select(c => c.Name));
        Assert.Equal("4", panel.Output.Latex ?? panel.Output.Text);
        Assert.True(panel.Controls[1].Log);
    }

    [Fact]
    public async Task Live_ComputesExactlyWithTheDecimalTheControlShows()
    {
        var session = new PlaygroundSession();
        await session.RunCellAsync("a", Gain, ["a"]);

        // 2.5^2 = 25/4
        var output = session.Live("a", new Dictionary<string, double> { ["gain"] = 2.5 })!;

        Assert.Null(output.Error);
        var exact = new NotebookRunner().Run("new Rational(25, 4)");
        Assert.Equal((exact.Latex, exact.Text), (output.Latex, output.Text));
        Assert.Null(session.Live("unknown", new Dictionary<string, double>()));
    }

    [Theory]
    [InlineData(1234.5, 1234.5, 1234.5)]    // the start value stays as written
    [InlineData(1234.5678, 1000, 1230)]      // three significant digits on a logarithmic scale
    [InlineData(5, 1000, 20)]                // held inside the range
    [InlineData(double.NaN, 1000, 1000)]
    public void Snap_KeepsValuesInTheRangeAndReadable(double value, double start, double expected)
        => Assert.Equal(expected, NotebookHelpers.Knob("f", 20, 20000, start, log: true).Snap(value));

    [Fact]
    public async Task SavedPositionsAreAppliedWhenTheCellRunsAgain()
    {
        var session = new PlaygroundSession();
        var result = await session.RunCellAsync("a", Gain, ["a"], new Dictionary<string, double> { ["gain"] = 3 });

        var panel = result.Picture!.Panel!;
        Assert.Equal(3, panel.Controls[0].Value);
        Assert.Equal(2, panel.Controls[0].Start);
        Assert.Equal("9", panel.Output.Latex ?? panel.Output.Text);
    }

    [Fact]
    public async Task AnExceptionIsShownAndTheControlsStayUsable()
    {
        var session = new PlaygroundSession();
        await session.RunCellAsync("a", """
            var n = Knob("n", -2, 2, 1, step: 1);
            Live(n, v => new Rational(1, v.Whole(n)))
            """, ["a"]);

        var failed = session.Live("a", new Dictionary<string, double> { ["n"] = 0 })!;
        Assert.NotNull(failed.Error);
        Assert.Null(failed.Latex);
        Assert.Null(session.Live("a", new Dictionary<string, double> { ["n"] = 2 })!.Error);
    }

    [Fact]
    public async Task TheRunBudgetAppliesToEveryEvaluation()
    {
        var session = new PlaygroundSession();
        await session.RunCellAsync("a", """
            var n = Slider("n", 0, 1, 0);
            Live(n, v => { while (v[n] > 0) { } return 1; })
            """, ["a"]);

        var output = session.Live("a", new Dictionary<string, double> { ["n"] = 1 }, TimeSpan.FromMilliseconds(100))!;

        Assert.NotNull(output.Error);
        Assert.Contains("time budget", output.Error);
    }

    [Fact]
    public void SwitchAndChoiceAreReadByName_AndNamesAreUnique()
    {
        var runner = new NotebookRunner();
        var shown = runner.Run("""
            var on = Switch("on", true);
            var wave = Choice("wave", "sine", "square");
            Live([on, wave], v => $"{v.On(on)} {v.Option(wave)}")
            """);
        Assert.Equal("True sine", shown.Picture!.Panel!.Output.Text);

        var twice = runner.Run("Live([Knob(\"a\", 0, 1, 0), Knob(\"a\", 0, 1, 0)], v => 1)");
        Assert.False(twice.Succeeded && twice.Picture?.Panel is not null);
    }

    [Fact]
    public async Task LatestOnly_DropsWhatArrivedWhileWorkWasRunning()
    {
        var seen = new List<int>();
        var first = new TaskCompletionSource();
        var latest = new LatestOnly<int>(async n =>
        {
            seen.Add(n);
            if (n == 1) await first.Task;
        });

        var run = latest.PostAsync(1);
        await latest.PostAsync(2);
        await latest.PostAsync(3);
        await latest.PostAsync(4);
        first.SetResult();
        await run;

        Assert.Equal([1, 4], seen);
    }

    [Fact]
    public void ShareLink_KeepsControlPositions()
    {
        var state = new ShareState("nb", "", ["x", "y"], [null, new Dictionary<string, double> { ["gain"] = 3.5 }]);

        var parsed = ShareLink.TryParse(ShareLink.ToFragment(state))!;

        Assert.Null(parsed.Controls![0]);
        Assert.Equal(3.5, parsed.Controls[1]!["gain"]);
        Assert.Null(ShareLink.TryParse(ShareLink.ToFragment(new ShareState("nb", "", ["x"])))!.Controls);
    }

    [Fact]
    public async Task Protocol_LiveRequestAnswersWithTheOutput()
    {
        var session = new PlaygroundSession();
        await PlaygroundProtocol.HandleAsync(session, System.Text.Json.JsonSerializer.Serialize(new WorkerRequest("cell", "a", Gain, ["a"]), PlaygroundProtocol.Json));

        var reply = await PlaygroundProtocol.HandleAsync(session, System.Text.Json.JsonSerializer.Serialize(
            new WorkerRequest("live", "a", Values: new Dictionary<string, double> { ["gain"] = 4 }), PlaygroundProtocol.Json));

        Assert.Contains("\"16\"", reply);
    }

    [Fact]
    public void LiveExamples_AnswerAtBothEndsOfEveryControl()
    {
        foreach (var example in Examples.All.Where(e => e.Text.Contains("Live(") || e.Text.Contains("Rack(")))
        {
            var (session, result) = ExampleRun.InSession(example);
            Assert.True(result.Succeeded, example.Title + ": " + string.Join(";", result.Errors));
            // a last cell that only analyses the chain has no panel; SoundExamplesRun covers those notebooks
            if (result.Picture!.Panel is not { } panel) continue;
            Assert.True(panel.Output.Error is null, example.Title + ": " + panel.Output.Error);
            foreach (var control in panel.Controls)
                foreach (var end in new[] { control.Min, control.Max })
                {
                    var output = session.Live("code", new Dictionary<string, double> { [control.Name] = end })!;
                    Assert.True(output.Error is null, $"{example.Title}, {control.Name} = {end}: {output.Error}");
                }
        }
    }
}
