using AxiomPlayground.Engine;
using Xunit;

namespace AxiomPlayground.Tests;

public class NextStepsTests
{
    private static readonly NotebookRunner Runner = new();

    private static void AssertStepsRun(string code, params string[] labels)
    {
        var result = Runner.Run(code);
        Assert.Equal(labels, result.Next.Select(s => s.Label));
        foreach (var step in result.Next)
        {
            var next = Runner.Run(step.Code, [result]);
            Assert.True(next.Succeeded, $"{step.Code}: {string.Join(" ", next.Errors)}");
        }
    }

    [Fact]
    public void An_expression_can_be_differentiated_integrated_factored_and_plotted() =>
        AssertStepsRun("var f = x * x - 1;\nf", "Differentiate", "Integrate", "Factor", "Plot");

    [Fact]
    public void A_variable_of_the_cell_is_known_below()
    {
        var result = Runner.Run("var s = Expression.Variable(\"s\");\nvar f = s * s + s;\nf");
        Assert.True(result.Succeeded, string.Join(" ", result.Errors));
        Assert.Contains(result.Next, step => step.Code.Contains("Differentiate(s)"));
    }

    [Fact]
    public void A_matrix_offers_determinant_eigenvalues_and_inverse() =>
        AssertStepsRun("new Matrix(new Expression[,] { { 2, 1 }, { 1, 2 } })", "Determinant", "Eigenvalues", "Inverse");

    [Fact]
    public void A_singular_matrix_has_no_inverse() =>
        Assert.DoesNotContain(Runner.Run("new Matrix(new Expression[,] { { 1, 1 }, { 1, 1 } })").Next, step => step.Label == "Inverse");

    [Fact]
    public void A_transfer_function_offers_bode_poles_and_step_response() =>
        AssertStepsRun("var s = Expression.Variable(\"s\");\nTransferFunction.From(1 / (s + 1), s)", "Bode plot", "Poles", "Step response");

    [Theory]
    [InlineData("1 + 1")]
    [InlineData("x * y")]
    [InlineData("var a = 2;")]
    public void Nothing_is_offered_where_nothing_fits(string code) => Assert.Empty(Runner.Run(code).Next);
}
