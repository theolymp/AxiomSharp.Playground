using AxiomPlayground.Engine;
using Xunit;

namespace AxiomPlayground.Tests;

public class SymbolTableTests
{
    private static CellResult Run(string code)
    {
        var r = new NotebookRunner().Run(code);
        Assert.True(r.Succeeded, string.Join("; ", r.Errors));
        return r;
    }

    [Fact]
    public void CellReportsItsTopLevelVariablesWithTypeAndValue()
    {
        var r = Run("var a = 20;\nint b = 22;\nvar f = P(\"x^2\");\na + b");
        Assert.Equal(["a", "b", "f"], r.Symbols.Select(s => s.Name));
        var a = r.Symbols[0];
        Assert.Equal("Int32", a.Type);
        Assert.Equal("20", a.Text);
        Assert.Null(a.Latex);
        var f = r.Symbols[2];
        Assert.Equal("x^{2}", f.Latex!.Replace(" ", ""));
        Assert.NotNull(f.Value);
        Assert.Equal("42", r.Text); // the capture does not disturb the cell value
    }

    [Fact]
    public void LocalFunctionsAreListedWithTheirSignature()
    {
        var r = Run("int Twice(int k) => 2 * k;\nTwice(4)");
        var fn = Assert.Single(r.Symbols);
        Assert.Equal(SymbolKind.Function, fn.Kind);
        Assert.Equal("Twice", fn.Name);
        Assert.Equal("int Twice(int k)", fn.Text);
        Assert.Equal("8", r.Text);
    }

    [Fact]
    public void CellWithoutDeclarationsHasNoSymbols()
    {
        Assert.Empty(Run("1 + 1").Symbols);
    }

    [Fact]
    public void LastStatementIsADeclarationStillCaptured()
    {
        var r = Run("var q = 7;");
        Assert.Equal("q", Assert.Single(r.Symbols).Name);
    }

    [Fact]
    public void SnapshotListsBuiltInsFirstAndLaterCellsOverride()
    {
        var table = SymbolTable.From([Run("var a = 1;"), null, Run("var a = 2;\nvar b = 3;")]);
        Assert.Equal(["x", "y", "z", "t", "n", "P", "a", "b"], table.Snapshot().Select(s => s.Name));
        var a = table.Defined.Single(s => s.Name == "a");
        Assert.Equal("2", a.Text);
        Assert.Equal(3, a.Cell);
    }

    [Fact]
    public void FailedCellsDefineNothing()
    {
        var failed = new NotebookRunner().Run("var a = ;");
        Assert.False(failed.Succeeded);
        Assert.Empty(SymbolTable.From([failed]).Defined);
    }

    [Fact]
    public void FormulaLineUsesExpressionSymbols()
    {
        var table = SymbolTable.From([Run("var f = x * x * Expression.Sin(x);")]);
        var r = table.Query("derivative of f");
        Assert.False(r.IsError, r.Error);
        var plain = new QueryEngine().Run("derivative of x^2 sin x");
        var expected = plain.Pods.First(p => p.Title == "Derivative").Latex!;
        var actual = r.Pods.First(p => p.Title == "Derivative").Latex!;
        // the derivative's right-hand side is the same function of x
        Assert.Equal(expected.Split(" = ")[^1], actual.Split(" = ")[^1]);
        var used = r.Pods[0];
        Assert.Equal("Notebook symbols used", used.Title);
        Assert.StartsWith("f = ", used.Latex);
    }

    [Fact]
    public void QueryWithoutSymbolsIsTheNormalQuery()
    {
        var r = new SymbolTable().Query("x^2 + 1");
        Assert.DoesNotContain(r.Pods, p => p.Title == "Notebook symbols used");
    }

    [Fact]
    public void NonExpressionSymbolsAreNotBound()
    {
        var table = SymbolTable.From([Run("var k = 5;")]);
        Assert.Empty(table.Bindings());
    }
}
