using System.Text.Json;
using AxiomPlayground.Engine;
using AxiomSharp.Physics;
using Xunit;
using static AxiomPlayground.Engine.NotebookHelpers;

namespace AxiomPlayground.Tests;

public class AnimationTests
{
    private const string Pendulum = """
        var pendulum = Mechanics.Lagrangian((q, u) => u * u / 2 + 10 * Cos(q));
        var run = pendulum.Simulate(0.007).Start([1.0], [0.0]);
        Animate(run, 2, q =>
        {
            var bob = Mass((Math.Sin(q[0]), -Math.Cos(q[0])));
            return [Rod((0, 0), bob), bob, Trail(bob, 0.5), Curve("energy error", run.Energy - run.InitialEnergy)];
        }, title: "pendulum")
        """;

    private static Motion Run(string code)
    {
        var result = new NotebookRunner().Run(code);
        Assert.True(result.Succeeded, string.Join(";", result.Errors));
        return result.Picture!.Motion!;
    }

    private static string Error(string code) => Assert.Single(new NotebookRunner().Run(code).Errors);

    [Fact]
    public void Animate_SamplesAtWholeMultiplesOfTheFrameTime()
    {
        var times = new List<double>();
        var motion = Animate(10, t => { times.Add(t); return [Mass((t, 0))]; }).Motion!;

        // 10 s at 60 frames per second, both ends included
        Assert.Equal(601, times.Count);
        Assert.All(times.Index(), p => Assert.Equal(p.Index * (1.0 / 60), p.Item));
        Assert.Equal((601, 1.0 / 60), (motion.Frames, motion.FrameTime));
    }

    [Fact]
    public void Animate_TakesWholeStepsPerFrameAndTheFrameTimeFollows()
    {
        var motion = Run(Pendulum);

        // 1/60 s is 2.38 steps of 0.007 s: 2 steps, frames 0.014 s apart, round(2 / 0.014) + 1 = 144 of them
        Assert.Equal((2, 0.014, 144), (motion.StepsPerFrame, motion.FrameTime, motion.Frames));
        Assert.Equal(((SymplecticMethod?)SymplecticMethod.StoermerVerlet, (double?)0.007), (motion.Method, motion.Step));
        // the last frame is the state after 286 steps of an own run of the same system
        var run = Mechanics.Lagrangian((q, u) => u * u / 2 + 10 * AxiomSharp.Core.Expressions.Fn.Cos(q)).Simulate(0.007).Start([1.0], [0.0]).Run(286);
        var values = motion.Values();
        Assert.Equal((float)Math.Sin(run.Position[0]), values[143 * motion.Width + 4]);
        Assert.Equal((float)(run.Energy - run.InitialEnergy), values[143 * motion.Width + 8]);
        Assert.InRange(motion.Drift!.Value, 0, 0.01);
    }

    [Fact]
    public void Animate_DescribesTheShapesOnce()
    {
        var motion = Run(Pendulum);

        Assert.Equal(["rod", "mass", "trail", "curve"], motion.Shapes.Select(s => s.Kind));
        Assert.Equal(4 + 2 + 2 + 1, motion.Width);
        Assert.Equal(motion.Frames * motion.Width, motion.Values().Length);
        // 0.5 s in frames of 0.014 s
        Assert.Equal(36, motion.Shapes[2].Trail);
        Assert.Equal("energy error", motion.Shapes[3].Text);
        // equal axes are the page's job; the bounds hold every point: the rod hangs from (0, 0) and is 1 long
        Assert.InRange(motion.Bounds[3], 0, 0.2);
        Assert.InRange(motion.Bounds[2], -1.2, -1);
    }

    [Theory]
    [InlineData("Animate(1, t => t < 0.5 ? [Mass((0, 0))] : [Mass((0, 0)), Mass((1, 0))])", "same shapes")]
    [InlineData("Animate(1, t => t < 0.5 ? [Rod((0, 0), (1, 0))] : [Spring((0, 0), (1, 0))])", "same shapes")]
    [InlineData("Animate(1, t => [Mass((0, 0), 1 + t)])", "same shapes")]
    [InlineData("Animate(61, t => [Mass((0, 0))])", "at most 3601")]
    [InlineData("Animate(1, t => Enumerable.Range(0, 501).Select(i => Rod((0, 0), (i, 1))).ToArray())", "at most 500 shapes")]
    [InlineData("Animate(60, t => Enumerable.Range(0, 100).Select(i => Rod((0, 0), (i, 1))).ToArray())", "numbers")]
    [InlineData("Animate(-1, t => [Mass((0, 0))])", "positive")]
    [InlineData("Animate(1, t => [Mass((0, 0))], framesPerSecond: 500)", "between 1 and 120")]
    [InlineData("Animate(1, t => [Mass((double.NaN, 0))])", "not finite")]
    [InlineData("Animate(1, t => [])", "at least one shape")]
    public void Animate_SaysWhatIsWrong(string code, string part) => Assert.Contains(part, Error(code), StringComparison.Ordinal);

    [Fact]
    public void Animate_StopsBeforeANumberThatIsNotFinite()
    {
        var motion = Run("Animate(2, t => [Mass((t < 1 ? t : double.PositiveInfinity, 0))])");

        Assert.Equal(60, motion.Frames);
        Assert.StartsWith("Stopped at t = 1 s", motion.Stopped, StringComparison.Ordinal);
    }

    [Fact]
    public void Animate_WantsAFreshSimulation() => Assert.Contains("time 0", Error("""
        var run = Mechanics.Lagrangian((q, u) => u * u / 2).Simulate(0.01).Start([0.0], [1.0]).Run(1);
        Animate(run, 1, q => [Mass((q[0], 0))])
        """), StringComparison.Ordinal);

    [Fact]
    public void Animate_RunsSeveralSimulationsInStep()
    {
        var motion = Run("""
            var free = Mechanics.Lagrangian((q, u) => u * u / 2);
            var runs = new[] { 1.0, 2.0 }.Select(speed => free.Simulate(0.01).Start([0.0], [speed])).ToArray();
            Animate(runs, 1, q => [Mass((q[0][0], 0)), Mass((q[1][0], 1))])
            """);

        // frames 0.02 s apart; uniform motion: after 50 frames, 1 s, the places are 1 and 2
        var values = motion.Values();
        Assert.Equal(51, motion.Frames);
        Assert.Equal(1f, values[50 * 4], 1e-6f);
        Assert.Equal(2f, values[50 * 4 + 2], 1e-6f);
    }

    [Fact]
    public void StillPicture_DrawsEveryShapeInItsColour()
    {
        var svg = Animate(1, t =>
        {
            var bob = Mass((t, -1), ink: Ink.Orange);
            return [Rod((0, 0), bob), Spring((0, 0), (1, 0), Ink.Blue), Arrow((0, 0), (0, 1)), Note((0, 0), "a < b"), bob, Trail(bob, 0.5),
                Path([(0, 0), (1, 1)], pale: true)];
        }).Svg;

        Assert.StartsWith("<svg", svg, StringComparison.Ordinal);
        Assert.Contains("<circle", svg, StringComparison.Ordinal);
        Assert.Contains("a &lt; b", svg, StringComparison.Ordinal);
        Assert.Contains("var(--s1,", svg, StringComparison.Ordinal);
        Assert.Contains("opacity=\"0.35\"", svg, StringComparison.Ordinal);
        Assert.DoesNotContain("NaN", svg, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Motion_SurvivesTheProtocol()
    {
        var reply = await PlaygroundProtocol.HandleAsync(new PlaygroundSession(), JsonSerializer.Serialize(
            new WorkerRequest("cell", "a", Pendulum, ["a"]), PlaygroundProtocol.Json));

        var cell = JsonSerializer.Deserialize<WorkerReply>(reply, PlaygroundProtocol.Json)!.Cell!;
        var motion = PlaygroundProtocol.FromDto(cell).Picture!.Motion!;
        Assert.Equal((144, 4, "pendulum"), (motion.Frames, motion.Shapes.Count, motion.Title));
        Assert.Equal(Run(Pendulum).Data, motion.Data);
    }

    [Fact]
    public async Task Live_ComputesTheWholeRunAgain()
    {
        var session = new PlaygroundSession();
        var result = await session.RunCellAsync("a", """
            var high = Knob("height", 1, 3, 1, step: 1);
            Live(high, v => Animate(1, t => [Mass((t, v[high]))]))
            """, ["a"]);

        var first = result.Picture!.Panel!.Output.Picture!.Motion!;
        var second = session.Live("a", new Dictionary<string, double> { ["height"] = 3 })!.Picture!.Motion!;
        Assert.Equal((1f, 3f), (first.Values()[1], second.Values()[1]));
    }

    [Fact]
    public void AStillSceneHasNoPlayer()
    {
        var still = Scene([Mass((0, 0)), Note((1, 1), "one")], title: "still");
        Assert.Null(still.Motion);
        Assert.Contains("<circle", still.Svg);
        Assert.Contains(">one</text>", still.Svg);
    }

    [Fact]
    public void AStillSceneRefusesWhatOnlyExistsInTime()
    {
        Assert.Contains("Trail", Assert.ThrowsAny<Exception>(() => Scene([Trail((0, 0), 1)])).Message);
        Assert.Contains("Curve", Assert.ThrowsAny<Exception>(() => Scene([Curve("value", 1)])).Message);
        Assert.Contains("at least one shape", Assert.ThrowsAny<Exception>(() => Scene([])).Message);
    }
}
