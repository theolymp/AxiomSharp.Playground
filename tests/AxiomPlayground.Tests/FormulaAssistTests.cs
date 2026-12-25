using AxiomPlayground.Engine;
using Xunit;

namespace AxiomPlayground.Tests;

public class FormulaAssistTests
{
    [Fact]
    public void EveryIntentHasACommand()
    {
        var missing = Enum.GetValues<IntentKind>().Where(k => k != IntentKind.Unsupported)
            .Except(CommandCatalog.All.Select(c => c.Kind));
        Assert.Empty(missing);
    }

    [Fact]
    public void EveryExampleIsDetectedAsItsCommand() =>
        Assert.All(CommandCatalog.All, c => Assert.Equal(c.Kind, IntentDetector.Detect(c.Example).Kind));

    [Fact]
    public void EveryLeadingWordOfTheDetectorIsInTheCatalogue()
    {
        var keywords = CommandCatalog.All.SelectMany(c => c.Keywords.Select(k => (c.Kind, Text: k))).ToList();
        foreach (var (pattern, kind) in IntentDetector.Leading.Concat(VisualCommands.Words))
            Assert.True(keywords.Any(k => k.Kind == kind && pattern.IsMatch(k.Text + " 1")), $"{kind}: {pattern}");
    }

    [Fact]
    public async Task EveryFunctionIsUnderstood()
    {
        foreach (var f in CommandCatalog.Functions)
        {
            var text = f.Name + "(" + string.Join(", ", f.Parameters.Select((_, i) => (5 - 3 * i).ToString())) + ")";
            if (f.Name == "binom") text = "sum binom(n, k) from k = 0 to n";
            var result = await new PlaygroundSession().RunQueryAsync(text);
            Assert.True(result.Error is null, text + ": " + result.Error);
            // an unknown name would be read as a product of letters or an unevaluated application of it
            Assert.DoesNotContain(f.Name[..1] + " " + f.Name[1..2] + " ", result.InterpretationLatex ?? "", StringComparison.Ordinal);
        }
    }

    private static (string Text, int Position) At(string marked) => (marked.Replace("|", ""), marked.IndexOf('|'));

    private static SignatureItem? Help(string marked)
    {
        var (text, position) = At(marked);
        return FormulaAssist.Signatures(text, position)?.Signatures[0];
    }

    [Theory]
    [InlineData("integrate x^2|", "<formula>")]
    [InlineData("integrate x^2 from |", "<a>")]
    [InlineData("integrate x^2 from 0 to |", "<b>")]
    [InlineData("slopefield x - y through (0, |", "<points>")]
    [InlineData("karnaugh 0,1 vars |", "<names>")]
    [InlineData("vectorfield -y, |", "<q>")]
    [InlineData("sum binom(n, |", "k")]
    [InlineData("1 + sin(|", "x")]
    public void SignatureHelpNamesThePartBeingTyped(string marked, string parameter)
    {
        var help = Help(marked)!;
        Assert.Equal(parameter, help.Parameters[help.ActiveParameter].Name);
        Assert.NotNull(help.Doc?.Summary);
    }

    [Fact]
    public void CompletionOffersCommandsAtTheStartAndPartsLater()
    {
        var start = FormulaAssist.Complete("bo", 2);
        Assert.Equal(0, start.From);
        Assert.Contains(start.Items, i => i is { Label: "bode", Kind: "command" });
        var later = FormulaAssist.Complete("integrate x ", 12).Items;
        Assert.Contains(later, i => i is { Label: "from", Kind: "keyword" });
        Assert.Contains(later, i => i is { Label: "sqrt", Kind: "function" });
        Assert.DoesNotContain(later, i => i.Kind == "command");
    }

    [Fact]
    public void DescribeExplainsCommandsAndFunctions()
    {
        var (text, position) = At("slope fi|eld x - y");
        Assert.Equal("Slope field", FormulaAssist.Describe(text, position)!.Name);
        var (call, at) = At("plot si|n(x)");
        Assert.Equal("sin(x)", FormulaAssist.Describe(call, at)!.Signature);
        Assert.Null(FormulaAssist.Describe("plot x", 6));
    }
}
