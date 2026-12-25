using AxiomPlayground.Engine;
using Xunit;

namespace AxiomPlayground.Tests;

public class LanguageServiceTests
{
    private static readonly Lazy<DocIndex> Docs = new(() =>
    {
        var index = new DocIndex();
        foreach (var entries in DocBuilder.Build(AppContext.BaseDirectory).Values) index.Add(entries);
        return index;
    });

    private static readonly LanguageService Service = new(Docs.Value);

    // '|' marks the cursor
    private static (string Code, int Position) At(string marked) => (marked.Replace("|", ""), marked.IndexOf('|'));

    private static Completion Complete(string marked, params CellResult[] above)
    {
        var (code, position) = At(marked);
        return Service.Complete(code, position, above);
    }

    private static SignatureHelp? Help(string marked)
    {
        var (code, position) = At(marked);
        return Service.Signatures(code, position);
    }

    private static SymbolDetails? Info(string marked)
    {
        var (code, position) = At(marked);
        return Service.Describe(code, position);
    }

    [Theory]
    [InlineData("var f = x * x;\nf.|", "Differentiate")]
    [InlineData("var f = x * x;\nf.|", "Integrate")]
    [InlineData("var f = x * x;\nf.|", "ToTypst")]
    [InlineData("var f = x * x;\nf.|\nConsole.WriteLine(f);", "Substitute")]
    [InlineData("Solver.|", "Differential")]
    [InlineData("Solver.|", "Solve")]
    public void MembersIncludeExtensionMembers(string code, string name)
    {
        var item = Assert.Single(Complete(code).Items, i => i.Label == name);
        Assert.Equal(1, item.Rank);
    }

    [Fact]
    public void MembersAreFreeOfNoise()
    {
        var names = Complete("var f = x * x;\nf.|").Items.Select(i => i.Label).ToList();
        Assert.DoesNotContain("Equals", names);
        Assert.DoesNotContain("GetType", names);
        Assert.DoesNotContain(names, n => n.StartsWith("__", StringComparison.Ordinal));
    }

    [Fact]
    public void GlobalScopeRanksOwnAndPlaygroundNamesFirst()
    {
        var completion = Complete("var speed = 2;\nSlo|\nvar later = 3;");
        Assert.Equal("var speed = 2;\n".Length, completion.From);
        var byName = completion.Items.ToDictionary(i => i.Label);
        Assert.Equal(0, byName["speed"].Rank);
        Assert.Equal(0, byName["SlopeField"].Rank);
        Assert.Equal(1, byName["Sin"].Rank);
        Assert.Equal(2, byName["Console"].Rank);
        Assert.False(byName.ContainsKey("later"));
        Assert.False(byName.ContainsKey("__Capture"));
        Assert.False(byName.ContainsKey("CheckBudget"));
        Assert.NotNull(byName["SlopeField"].Summary);
        Assert.NotNull(byName["Sin"].Summary);
    }

    [Theory]
    [InlineData("var s = \"ab|\";")]
    [InlineData("// Si|")]
    [InlineData("/* Si| */")]
    [InlineData("var a = 12|")]
    public void NothingInsideTextCommentsAndNumbers(string code) => Assert.Empty(Complete(code).Items);

    [Fact]
    public void NamesOfTheCellsAboveAreKnown()
    {
        var first = new NotebookRunner().Run("var g = x * x + 1;\nstatic int Twice(int k) => 2 * k;");
        var items = Complete("|", first).Items;
        Assert.Contains(items, i => i is { Label: "g", Rank: 0 });
        Assert.Contains(items, i => i is { Label: "Twice", Rank: 0, Kind: "method" });
        Assert.Contains(Complete("g.|", first).Items, i => i.Label == "Differentiate");
    }

    [Fact]
    public void SignatureHelpShowsOverloadsAndTheActiveParameter()
    {
        var help = Help("SlopeField(x - y, |")!;
        var signature = help.Signatures[help.ActiveSignature];
        Assert.Equal("through", signature.Parameters[signature.ActiveParameter].Name);
        Assert.NotNull(signature.Doc?.Summary);
    }

    [Theory]
    [InlineData("Log(x, |", "Log", 1)]
    [InlineData("Solver.Differential(|", "Differential", 0)]
    [InlineData("var f = Sin(x);\nf.Differentiate(|)", "Differentiate", 0)]
    [InlineData("new Rational(1, |", "Rational", 1)]
    [InlineData("StepPlot(null!, until: |", "StepPlot", 1)]
    public void SignatureHelpFindsTheCall(string code, string name, int parameter)
    {
        var help = Help(code);
        Assert.NotNull(help);
        var signature = help.Signatures[help.ActiveSignature];
        Assert.Contains(name, signature.Label, StringComparison.Ordinal);
        Assert.Equal(parameter, signature.ActiveParameter);
    }

    [Theory]
    [InlineData("Log(x, 2)|")]
    [InlineData("var a = |1;")]
    public void NoSignatureHelpOutsideACall(string code) => Assert.Null(Help(code));

    [Fact]
    public void SymbolInfoGivesSignatureAndDocumentation()
    {
        var info = Info("var f = x * x;\nf.Differen|tiate(x)")!;
        Assert.Equal("Differentiate", info.Name);
        Assert.Equal("method", info.Kind);
        Assert.False(string.IsNullOrEmpty(info.Doc?.Summary));
        Assert.Equal("var f = x * x;\nf.".Length, info.From);
        var sin = Info("Sin|(x)")!;
        Assert.NotNull(sin.Doc?.Summary);
        Assert.DoesNotContain("<", sin.Doc!.Summary, StringComparison.Ordinal);
        Assert.Contains("plain math text", Info("P|(\"x\")")!.Doc!.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public void TheIndexKeepsFormulasAndResolvesInheritedText()
    {
        var all = DocBuilder.Build(AppContext.BaseDirectory);
        var entries = all.Values.SelectMany(v => v.Values).ToList();
        Assert.True(entries.Count > 500);
        Assert.Contains(entries, e => e.Summary?.Contains('$') == true);
        Assert.DoesNotContain(entries, e => e.Summary?.Contains("inheritdoc", StringComparison.Ordinal) == true);
        Assert.Contains("AxiomPlayground.Engine", all.Keys);
    }
}
