using System.Text.RegularExpressions;
using AxiomPlayground.Engine;
using Xunit;

namespace AxiomPlayground.Tests;

/// <summary>Examples are read as a model, so they show today's short forms and not the ones of earlier versions.</summary>
public partial class ExampleStyleTests
{
    // by text on purpose: these analyses know their letters by name only, a symbol of its own would not be found
    private static readonly Dictionary<string, string[]> ByName = new(StringComparer.Ordinal)
    {
        ["Best damping of a transfer function"] = ["s", "z"],
        ["Your own law under a root"] = ["v", "g", "h"],
    };

    [Fact]
    public void CircuitsAreWiredFromNodesAndParts() => Assert.All(Examples.All, e =>
        Assert.False(OldWiring().IsMatch(e.Text), $"{e.Title}: wire the parts between nodes, as in vin & r1 & vout"));

    [Fact]
    public void VariablesTakeTheirNamesFromCSharp() => Assert.All(Examples.All, e =>
    {
        var named = NamedByText().Matches(e.Text).Select(m => m.Groups[1].Value);
        var left = named.Except(ByName.GetValueOrDefault(e.Title) ?? []).ToArray();
        Assert.True(left.Length == 0, $"{e.Title}: write var x = Var.New() for {string.Join(", ", left)}");
    });

    // an animation that ignores the time would show a player for a picture that never moves
    [Fact]
    public void StillPicturesAreScenes() => Assert.All(Examples.All, e =>
        Assert.False(e.Text.Contains("Animate(1, _ =>", StringComparison.Ordinal), $"{e.Title}: draw a picture that does not move with Scene"));

    [GeneratedRegex("""(?:\bnew (?:Resistor|Capacitor|Inductor|VoltageSource|CurrentSource)|\bVoltage)\(\s*["]""")]
    private static partial Regex OldWiring();

    [GeneratedRegex("""(?:\bExpression\.Variable|\bVar\.New)\(\s*"([^"]*)""")]
    private static partial Regex NamedByText();
}
