using AxiomPlayground.Engine;
using Xunit;

namespace AxiomPlayground.Tests;

public class EditorColorTests
{
    private static List<(string Text, string Class, bool Card)> Colors(string code, params CellResult[] above) =>
        new LanguageService(new DocIndex()).Colors(code, above).Select(c => (code[c.From..c.To], c.Class, c.Card)).ToList();

    [Fact]
    public void WordsAreColouredByWhatTheyMean()
    {
        var found = Colors("// a root\nvar y1 = Math.Sqrt(2.5);\nstring Name(int k) => $\"v{k}\";\nName(1)");
        Assert.Contains(("// a root", "c", false), found);
        Assert.Contains(("var", "k", false), found);
        Assert.Contains(("y1", "v", false), found);
        Assert.Contains(("Math", "t", false), found);
        Assert.Contains(("Sqrt", "f", false), found);
        Assert.Contains(("2.5", "n", false), found);
        Assert.Contains(("Name", "f", false), found);
        Assert.Contains(("k", "p", false), found);
        Assert.Contains(("v", "s", false), found);
        Assert.Contains(("string", "k", false), found);
    }

    [Fact]
    public async Task OnlyNamesWithACardAreMarked()
    {
        var runner = new NotebookRunner();
        var first = await runner.RunAsync("var a = 3;", [], new RunBudget(CancellationToken.None));
        var found = Colors("a + unknown + 1", first);
        Assert.Contains(("a", "v", true), found);
        Assert.DoesNotContain(found, c => c.Text == "unknown" || c.Text == "1" && c.Card);
    }

    [Fact]
    public void TheFormulaLineColoursWhatItKnows()
    {
        const string text = "integrate foo(x) + 12";
        var found = FormulaAssist.Colors(text).Select(c => (text[c.From..c.To], c.Class)).ToList();
        Assert.Contains(("integrate", "f"), found);
        Assert.Contains(("12", "n"), found);
        Assert.DoesNotContain(found, c => c.Item1 == "foo");
    }
}
