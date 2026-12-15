using AxiomPlayground.Engine;
using Xunit;

namespace AxiomPlayground.Tests;

public class NotebookRunnerTests
{
    private readonly NotebookRunner _runner = new();

    [Fact]
    public void ExpressionValueIsTypeset()
    {
        var r = _runner.Run("(x * x).Differentiate(x)");
        Assert.True(r.Succeeded, string.Join("; ", r.Errors));
        Assert.NotNull(r.Latex);
    }

    [Fact]
    public void StatementsReturnLastExpression()
    {
        var r = _runner.Run("var a = 20;\nvar b = 22;\na + b;");
        Assert.True(r.Succeeded, string.Join("; ", r.Errors));
        Assert.Equal("42", r.Text);
    }

    [Fact]
    public void VoidLastStatementAndConsoleOutput()
    {
        var r = _runner.Run("Console.WriteLine(\"hi\");");
        Assert.True(r.Succeeded, string.Join("; ", r.Errors));
        Assert.Equal("hi", r.Console.Trim());
    }

    [Fact]
    public void CompileErrorsAreReported()
    {
        var r = _runner.Run("var a = ;");
        Assert.False(r.Succeeded);
        Assert.Contains(r.Errors, e => e.StartsWith("line 1"));
    }

    [Fact]
    public void RuntimeExceptionsAreReported()
    {
        var r = _runner.Run("int z = 0;\n1 / z");
        Assert.False(r.Succeeded);
        Assert.Contains("DivideByZero", r.Errors[0]);
    }

    [Fact]
    public void ParserIsAvailableInCells()
    {
        var r = _runner.Run("P(\"x^2 sin x\").Integrate(x)");
        Assert.True(r.Succeeded, string.Join("; ", r.Errors));
    }
}
