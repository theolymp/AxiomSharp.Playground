using AxiomSharp.Core.Expressions;

namespace AxiomPlayground.Engine;

/// <summary>
/// How an expression is shown: its LaTeX, with the simplified form next to it when <c>Simplify()</c> changes it. The value
/// itself is never replaced. Simplify runs under the current run budget (<see cref="NotebookHelpers.Budget"/> unless one is
/// given): when the budget is used up, or Simplify fails, the original form is shown.
/// </summary>
public static class ExpressionDisplay
{
    /// <summary>A LaTeX form longer than this is shown in simplified form only.</summary>
    public const int LongLimit = 120;

    /// <summary>The simplified expression, or null when the budget is used up or Simplify fails.</summary>
    public static Expression? Simplified(Expression e, RunBudget? budget = null)
    {
        budget ??= NotebookHelpers.Budget;
        if (budget?.Stopped is not null) return null;
        try
        {
            var simple = e.Simplify();
            return budget?.Stopped is null ? simple : null;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }

    /// <summary>The operand as a left-hand side shows it: the simplified form when that LaTeX is shorter.</summary>
    public static string Operand(Expression e, RunBudget? budget = null)
    {
        string original = e.ToLatex();
        if (Simplified(e, budget) is not { } simple) return original;
        string shorter = simple.ToLatex();
        return shorter.Length < original.Length ? shorter : original;
    }

    /// <summary>
    /// "original = simplified" when Simplify changes the form; only the simplified form when the original is longer than
    /// <see cref="LongLimit"/>; the original when nothing but the order changes or no simplified form is available.
    /// </summary>
    public static string Show(Expression e, RunBudget? budget = null)
    {
        string original = e.ToLatex();
        if (Simplified(e, budget) is not { } simple) return original;
        string simpleLatex = simple.ToLatex();
        if (simpleLatex == original || SameSigns(simpleLatex, original)) return original;
        return original.Length > LongLimit ? simpleLatex : $"{original} = {simpleLatex}";
    }

    // the same characters in another order: terms or factors were only sorted; a multiplication dot can come or go with it
    private static bool SameSigns(string a, string b) => Signs(a).SequenceEqual(Signs(b));

    private static IEnumerable<char> Signs(string latex) => latex.Replace(@"\cdot", "", StringComparison.Ordinal).Where(c => c != ' ').Order();
}
