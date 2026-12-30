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

    [Fact]
    public void LaterCellSeesVariablesAndFunctionsOfEarlierCells()
    {
        var a = _runner.Run("var a = 20;\nint Twice(int v) => v * 2;\nvar f = x * x;");
        var b = _runner.Run("Twice(a) + 2", [a]);
        Assert.True(b.Succeeded, string.Join("; ", b.Errors));
        Assert.Equal("42", b.Text);
        var c = _runner.Run("f.Differentiate(x)", [a, b]);
        Assert.True(c.Succeeded, string.Join("; ", c.Errors));
    }

    [Fact]
    public void RedefinitionInALaterCellShadowsAndLastDefinitionWins()
    {
        var a = _runner.Run("var a = 1;");
        var b = _runner.Run("var a = 5;\na", [a]);
        Assert.Equal("5", b.Text);
        var c = _runner.Run("a", [a, b]);
        Assert.Equal("5", c.Text);
        Assert.Equal("1", _runner.Run("a", [a]).Text);
    }

    [Fact]
    public void FailedMiddleCellDoesNotPoisonTheState()
    {
        var a = _runner.Run("var a = 7;");
        var bad = _runner.Run("var q = a / 0;\nq", [a]);
        Assert.False(bad.Succeeded);
        var c = _runner.Run("a", [a, bad]);
        Assert.True(c.Succeeded, string.Join("; ", c.Errors));
        Assert.Equal("7", c.Text);
        Assert.DoesNotContain(SymbolTable.From([a, bad, c]).Defined, s => s.Name == "q");
    }

    [Fact]
    public async Task AsyncRunMatchesSyncRun()
    {
        var r = await _runner.RunAsync("var a = 20;\na + 22", null, new RunBudget(CancellationToken.None));
        Assert.True(r.Succeeded, string.Join("; ", r.Errors));
        Assert.Equal("42", r.Text);
    }

    [Fact]
    public async Task CancelledBeforeStartDoesNotRun()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var r = await _runner.RunAsync("1 + 1", null, new RunBudget(cts.Token));
        Assert.False(r.Succeeded);
        Assert.Equal("Stopped.", r.Errors[0]);
        var q = await new SymbolTable().QueryAsync("integrate x^2", new RunBudget(cts.Token));
        Assert.True(q.IsError);
    }

    [Fact]
    public async Task CellPollingTheBudgetStopsWhenTimeIsUp()
    {
        var r = await _runner.RunAsync("while (true) { CheckBudget(); }", null, new RunBudget(CancellationToken.None, TimeSpan.FromMilliseconds(300)));
        Assert.False(r.Succeeded);
        Assert.Contains("time budget", r.Errors[0]);
    }

    [Fact]
    public async Task BudgetExceededByAFiniteCellIsReported()
    {
        var r = await _runner.RunAsync("System.Threading.Thread.Sleep(200); 1", null, new RunBudget(CancellationToken.None, TimeSpan.FromMilliseconds(50)));
        Assert.False(r.Succeeded);
        Assert.Contains("time budget", r.Errors[0]);
    }

    [Fact]
    public async Task EndlessLoopWithoutPollingStopsAtTheBudget()
    {
        // the loop body gets a budget check inserted by the runner, so a plain while (true) { } ends at the limit
        var r = await _runner.RunAsync("while (true) { }", null, new RunBudget(CancellationToken.None, TimeSpan.FromMilliseconds(300)));
        Assert.False(r.Succeeded);
        Assert.Contains("time budget", r.Errors[0]);
    }

    [Fact]
    public async Task LoopWithoutBracesAndNestedLoopsStillRun()
    {
        // 3 * 4 = 12 iterations; a brace-less body and a for loop in a foreach both get checks and keep their meaning
        var r = await _runner.RunAsync("int n = 0; for (int i = 0; i < 3; i++) foreach (var j in new[] { 1, 2, 3, 4 }) n++; n", null, new RunBudget(CancellationToken.None));
        Assert.True(r.Succeeded, string.Join("; ", r.Errors));
        Assert.Equal("12", r.Text);
    }

    [Fact]
    public void EveryNotebookExampleRunsInAnyOrderInOneNotebook()
    {
        // examples with a file run with it in FileTests
        var cells = Examples.All.Where(e => e.Mode == "nb" && e.File is null).ToList();
        foreach (var order in new[] { cells, Enumerable.Reverse(cells).ToList() })
        {
            var above = new List<CellResult>();
            foreach (var example in order)
            {
                foreach (var code in example.Cells)
                {
                    var r = _runner.Run(code, above);
                    Assert.True(r.Succeeded, $"{example.Title}: {string.Join("; ", r.Errors)}");
                    above.Add(r);
                }
            }
            // and every example again below all the others
            foreach (var example in order)
            {
                var r = _runner.Run(example.Cells[0], above);
                Assert.True(r.Succeeded, $"{example.Title} (last): {string.Join("; ", r.Errors)}");
            }
        }
    }

    [Fact]
    public void NestedDeclarationsShadowInheritedNames()
    {
        var a = _runner.Run("var f = 1;\nvar s = 2;\nint Twice(int v) => v * 2;");
        var b = _runner.Run("var sum = 0;\nforeach (var f in new[] { 3, 4 }) sum += f;\nint.TryParse(\"5\", out var s);\nvar Twice = sum + s;\nTwice", [a]);
        Assert.True(b.Succeeded, string.Join("; ", b.Errors));
        Assert.Equal("12", b.Text);
    }

    [Fact]
    public void ErrorsAreAboutTheCellNotAboutTheTrailingExpression()
    {
        var a = _runner.Run("int Twice(int v)\n{\n    return v * 2;\n}");
        var r = _runner.Run("var q = 1;\nTwice(missing)", [a]);
        Assert.False(r.Succeeded);
        var error = Assert.Single(r.Errors);
        Assert.StartsWith("line 2", error);
        Assert.Contains("CS0103", error);
    }

    // sample 10..14: mean 12, variance 5/2, n = 5, so t = (12 - 10) / sqrt(1/2) = 2 sqrt 2 = 2.8284;
    // two-sided p for 4 degrees of freedom is about 0.0474, below 0.05
    [Fact]
    public void TheTTestExampleTypesetsItsStepsAndResult()
    {
        var r = _runner.Run(Examples.All.Single(e => e.Title == "A t-test with its steps").Text);
        Assert.True(r.Succeeded, string.Join("; ", r.Errors));
        Assert.Equal(@"t \approx 2.8284, \quad p \approx 0.0474, \quad \text{reject } H_0", r.Latex);
        Assert.Contains(r.Steps, s => s.Description == "Test statistic" && s.Latex is not null);
    }

    [Fact]
    public void ASolutionValueShowsItsStepsAsTypesettableData()
    {
        var r = _runner.Run(Examples.All.Single(e => e.Title == "A real integral by residues").Text);
        Assert.True(r.Succeeded, string.Join("; ", r.Errors));
        Assert.NotNull(r.Latex);
        Assert.Empty(r.Console);
        Assert.Contains(r.Steps, s => s.Description == "Residue theorem" && s.Latex is not null);
        Assert.Single(r.Steps, s => s.Description.StartsWith("Square-free decomposition", StringComparison.Ordinal));
        var back = PlaygroundProtocol.FromDto(PlaygroundProtocol.ToDto(r));
        Assert.Equal(r.Steps, back.Steps);
    }
}

public class NotebookInheritedFunctionTests
{
    private static (CellResult First, CellResult Second) Run(string first, string second)
    {
        var runner = new NotebookRunner();
        var a = runner.Run(first);
        Assert.True(a.Errors.Count == 0, string.Join("; ", a.Errors));
        return (a, runner.Run(second, [a]));
    }

    [Theory]
    // a value of an internal type, a deconstruction, a declaration assigned later
    [InlineData("var m = Enumerable.Range(1, 4).Where(i => i > 1); int g() => m.Count(); g()")]
    [InlineData("var (a, b) = (1, 2); int g() => a + b; g()")]
    [InlineData("int a; a = 3; int g() => a; g()")]
    public void AFunctionThatUsesAVariableOfItsCellWorksInLaterCells(string first)
    {
        var (a, b) = Run(first, "g()");
        Assert.True(b.Errors.Count == 0, string.Join("; ", b.Errors));
        Assert.Equal(a.Text, b.Text);
    }

    [Fact]
    public void AFunctionThatCannotBeCarriedOverDoesNotBreakLaterCells()
    {
        const string first = "var p = new { X = 1 }; int g() => p.X; int h() => g() + 1; int k() => 5; h()";
        var (_, other) = Run(first, "k() + 1");
        Assert.True(other.Errors.Count == 0, string.Join("; ", other.Errors));
        Assert.Equal("6", other.Text);

        var (_, used) = Run(first, "g()");
        Assert.Contains(used.Errors, e => e.Contains("The function 'g' of a cell above cannot be used here"));
    }
}
