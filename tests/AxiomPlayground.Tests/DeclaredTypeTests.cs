using AxiomPlayground.Engine;
using Xunit;

namespace AxiomPlayground.Tests;

/// <summary>Enumerations declared in a cell, choices of enumerations and the marked state diagram.</summary>
public class DeclaredTypeTests
{
    private const string Lamp = """
        var machine = StateMachine.Moore(Lamp.Dark, [(Lamp.Dark, 0), (Lamp.Lit, 1)],
            (Lamp.Dark, 'a', Lamp.Lit), (Lamp.Lit, 'a', Lamp.Dark));
        StateDiagram(machine, machine.Run('a', 'a'), 1)
        enum Lamp { Dark, Lit }
        """;

    [Fact]
    public async Task ACellDeclaresItsEnumerationAfterTheStatements()
    {
        var result = await new PlaygroundSession().RunCellAsync("code", Lamp, ["code"]);
        Assert.True(result.Succeeded, string.Join("; ", result.Errors));
        var svg = result.Picture!.Svg!;
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(svg, "fill:#f59e0b"));
        Assert.Contains("data-from=\"0\" data-to=\"1\" style=\"stroke:#d97706", svg);
    }

    [Fact]
    public async Task AStepOutsideTheRunIsExplained()
    {
        var result = await new PlaygroundSession().RunCellAsync("code", Lamp.Replace("'a'), 1)", "'a'), 3)"), ["code"]);
        Assert.Contains(result.Errors, e => e.Contains("steps 0 to 2", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AChoiceOfAnEnumerationShowsWordsAndReturnsTheValue()
    {
        var result = await new PlaygroundSession().RunCellAsync("code", """
            var p = Choice<SchedulingPolicy>("policy");
            var f = Choice<FlipFlop>("flip-flop");
            Live([p, f], v => $"{v.Option(p)}|{v.Chosen<SchedulingPolicy>(p)}|{v.Option(f)}")
            """, ["code"]);
        Assert.True(result.Succeeded, string.Join("; ", result.Errors));
        var text = result.Picture!.Panel!.Output.Text!;
        Assert.StartsWith("rate monotonic|RateMonotonic|D", text);
    }

    [Fact]
    public void ATextKeepsItsOwnColour()
    {
        var svg = NotebookHelpers.Drawing("<svg ><text x=\"1\" fill=\"#fff\">a</text><text x=\"2\">b</text></svg>").Svg!;
        Assert.Contains("<text x=\"1\" fill=\"#fff\">", svg);
        Assert.Contains("<text fill=\"currentColor\" x=\"2\">", svg);
    }

    [Fact]
    public void APlotOnWhiteGroundKeepsBlackText()
    {
        var svg = NotebookHelpers.Drawing("<svg ><rect width=\"10\" height=\"10\" fill=\"#ffffff\"/><text x=\"2\">b</text></svg>").Svg!;
        Assert.DoesNotContain("currentColor", svg);
    }
}
