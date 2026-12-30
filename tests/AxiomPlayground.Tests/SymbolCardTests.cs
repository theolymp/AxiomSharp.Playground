using AxiomPlayground.Engine;
using Xunit;

namespace AxiomPlayground.Tests;

public class SymbolCardTests
{
    private static readonly LanguageService Service = new(new DocIndex());

    private static LanguageService Documented()
    {
        var index = new DocIndex();
        foreach (var entries in DocBuilder.Build(AppContext.BaseDirectory).Values) index.Add(entries);
        return new LanguageService(index);
    }

    private static async Task<CellResult> Cell(string code) => await new NotebookRunner().RunAsync(code, [], new RunBudget(CancellationToken.None));

    private static SymbolDetails Describe(string code, string at, params CellResult[] above) =>
        Service.Describe(code, code.LastIndexOf(at, StringComparison.Ordinal) + 1, above)!;

    [Fact]
    public async Task AVariableOfACellAboveHasItsValueAndAPlot()
    {
        var above = await Cell("var f = x * x + 1;");
        var info = Describe("f.Differentiate(x)", "f.", above);

        Assert.Equal("Expression", info.Value!.Type);
        Assert.NotNull(info.Value.Latex);
        Assert.Contains("<svg", info.Value.Plot, StringComparison.Ordinal);
        // shown as an image, so the drawing brings its own colours
        Assert.Contains("<style>.plot-frame{fill:#fff", info.Value.Plot, StringComparison.Ordinal);
        Assert.True(info.HasMembers);
        // a local of the cell itself has not run, so it has no value
        Assert.Null(Describe("var g = x + 1;\ng", "g").Value);
    }

    [Fact]
    public void TheSignatureIsColouredAndLinksToTheTypePage()
    {
        var info = Describe("var d = x.Differentiate(x);", "Differentiate");

        Assert.True(info.Variants!.Count > 1);
        var first = info.Variants[0];
        Assert.Contains(first.Parts, p => p is { Text: "Differentiate", Style: "sig-name" });
        Assert.Contains(first.Parts, p => p.Style == "tk-t");
        Assert.StartsWith("https://theolymp.github.io/AxiomSharp/api/AxiomSharp.", first.Url, StringComparison.Ordinal);
        Assert.EndsWith(".html", first.Url, StringComparison.Ordinal);
        Assert.Null(Describe("Console.WriteLine(1);", "WriteLine").Variants![0].Url);
    }

    [Fact]
    public void WhatCanIDoListsDocumentedMembersInGroups()
    {
        // without documentation nothing is listed: the sentences are never made up
        Assert.Empty(Service.Members("x", 1));
        var groups = Documented().Members("x", 1);
        Assert.Contains(groups, g => g.Title == "Calculus" && g.Items.Any(i => i.Insert == "x.Differentiate(variable)"));
        Assert.All(groups, g => Assert.InRange(g.Items.Count, 1, SymbolCards.GroupLimit));
        Assert.All(groups.SelectMany(g => g.Items), i => Assert.False(string.IsNullOrWhiteSpace(i.Summary)));
        var documented = SymbolCards.FirstSentence("The value at $x = 1.5$ of the sum. More text.");
        Assert.Equal("The value at $x = 1.5$ of the sum.", documented);
    }

    [Fact]
    public void AnExampleTakenFromTheGalleryCallsTheDescribedMember()
    {
        // Rational Expression.Evaluate(bindings): a cell that only calls some other Evaluate must not be shown
        var example = Describe("var v = x.Evaluate(x.Is(2));", "Evaluate").Variants![0].Example;

        Assert.DoesNotContain("InformationMeasures.Entropy(p).Evaluate(EvaluationContext", example ?? "", StringComparison.Ordinal);
        Assert.Null(Describe("var t = typeof(int);", "var").Variants![0].Example);
    }
}
