using AxiomPlayground.Engine;
using AxiomSharp.Core.Expressions;
using Xunit;

namespace AxiomPlayground.Tests;

public class ExpressionDisplayTests
{
    // Simplify only sorts the terms of the derivative of x^2 sin x: "a = the same a" says nothing
    [Fact]
    public void ReorderedTermsAreNotShownTwice()
    {
        var x = Expression.Variable("x");
        var e = 2 * x * Expression.Sin(x) + Expression.Pow(x, 2) * Expression.Cos(x);
        Assert.Equal(e.ToLatex(), ExpressionDisplay.Show(e, new RunBudget(CancellationToken.None)));
        Assert.Contains("=", ExpressionDisplay.Show(x * x, new RunBudget(CancellationToken.None)));
    }

    private static Expression Product()
    {
        var x = Expression.Variable("x");
        return x * x * Expression.Sin(x);
    }

    [Fact]
    public void Show_puts_the_simplified_form_after_the_original()
    {
        // x * x * sin x simplifies to x^2 sin x: the display shows both, the value is not replaced
        var e = Product();
        var simple = e.Simplify().ToLatex();
        var shown = ExpressionDisplay.Show(e, new RunBudget(CancellationToken.None));
        Assert.Equal($"{e.ToLatex()} = {simple}", shown);
        Assert.Equal(Product().ToString(), e.ToString());
    }

    [Fact]
    public void Show_falls_back_to_the_original_when_the_budget_is_used_up()
    {
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        var e = Product();
        Assert.Equal(e.ToLatex(), ExpressionDisplay.Show(e, new RunBudget(cancel.Token)));
        Assert.Equal(e.ToLatex(), ExpressionDisplay.Operand(e, new RunBudget(cancel.Token)));
    }

    [Fact]
    public void Operand_takes_the_simplified_form_only_when_it_is_shorter()
    {
        var e = Product();
        var simple = e.Simplify().ToLatex();
        Assert.Equal(simple, ExpressionDisplay.Operand(e, new RunBudget(CancellationToken.None)));
        Assert.True(simple.Length < e.ToLatex().Length);
    }

    [Fact]
    public async Task A_cell_value_and_its_symbol_show_the_simplified_form_with_type_Expression()
    {
        var result = await new NotebookRunner().RunAsync("var f = x * x * Expression.Sin(x);\nf", [], new RunBudget(CancellationToken.None));
        Assert.True(result.Succeeded, string.Join(";", result.Errors));
        Assert.Contains(" = ", result.Latex);
        Assert.Equal(Product().ToString(), result.Text); // the value's own text is unchanged
        var symbol = Assert.Single(result.Symbols, s => s.Name == "f");
        Assert.Equal("Expression", symbol.Type);
        Assert.Contains(" = ", symbol.Latex);
    }

    [Fact]
    public void The_formula_line_shows_the_simplified_operand_of_a_derivative()
    {
        var parsed = FormulaParsers.Default.Parse("x*x*sin(x)");
        var operand = ExpressionDisplay.Operand(parsed, new RunBudget(CancellationToken.None));
        var result = new QueryEngine().Run("derivative of x*x*sin(x)");
        Assert.Null(result.Error);
        Assert.Contains($@"\left({operand}\right)", result.InterpretationLatex);
    }
}
