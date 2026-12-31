using AxiomPlayground.Engine;
using Xunit;

namespace AxiomPlayground.Tests;

/// <summary>Cells name the variables as the library's generator does in a project; see <c>NameCapture</c>.</summary>
public class NameCaptureTests
{
    private static CellResult Run(string code, params CellResult[] above)
    {
        var result = new NotebookRunner().Run(code, above);
        Assert.True(result.Succeeded, string.Join("; ", result.Errors));
        return result;
    }

    [Theory]
    // one variable, a tuple, a tuple on the left and on the right, a nested one
    [InlineData("var x = Var.New(); x", "x")]
    [InlineData("var (r, theta) = (Var.New(), Var.New()); r + theta", "(r + theta)")]
    [InlineData("(var p, var q) = (Var.New(), Var.New()); p + q", "(p + q)")]
    [InlineData("var (a, (b, c)) = (Var.New(), (Var.New(), Var.New())); a + b + c", "((a + b) + c)")]
    [InlineData("VariableExpression u; u = Var.New(); u", "u")]
    // a domain next to the name, by position and by name
    [InlineData("var n = Var.New(Domain.PositiveReals); n", "n")]
    [InlineData("var m = Var.New(domain: Domain.PositiveReals); m", "m")]
    // an explicit name wins
    [InlineData("var x = Var.New(\"speed\"); x", "speed")]
    // scopes
    [InlineData("using var scope = SymbolScope.Begin(); var k = scope.Variable(); k", "k")]
    [InlineData("using var scope = SymbolScope.Begin(); var k = scope.Variable(Domain.PositiveReals); k", "k")]
    public void TheVariableTakesTheNameOfItsDeclaration(string code, string shown) => Assert.Equal(shown, Run(code).Text);

    [Fact]
    public void TheDomainStaysWithTheName()
        => Assert.Equal("n", Run("var n = Var.New(Domain.PositiveReals); (n * n).Simplify(); Fn.Sqrt(n * n).Simplify()").Text);

    [Fact]
    public void AMethodMarkedCapturesNameNamesItsResult()
    {
        var result = Run("var r1 = Part.Resistor(100.Ohms()); var named = Part.Resistor(100.Ohms(), name: \"load\"); $\"{r1.Name} {named.Name}\"");
        Assert.Equal("r1 load", result.Text);
    }

    [Fact]
    public void ALaterCellSeesTheSameVariable()
    {
        var first = Run("var (s, w) = (Var.New(), Var.New()); var f = s * s + w;");
        var second = Run("f.Differentiate(s).Simplify()", first);
        Assert.Equal("(2 * s)", second.Text);
        Assert.Equal(["f", "s", "w"], first.Symbols.Select(x => x.Name).Order());
        Assert.DoesNotContain(first.Symbols, x => x.Text.Contains('#'));
    }

    [Fact]
    public void ErrorsKeepTheirPlace()
    {
        var result = new NotebookRunner().Run("var x = Var.New();\nvar y = Var.New();\nx + qq");
        Assert.False(result.Succeeded);
        Assert.StartsWith("line 3:", result.Errors[0]);
        Assert.Contains("'qq'", result.Errors[0]);
    }
}
