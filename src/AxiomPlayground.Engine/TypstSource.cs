using System.Collections;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Notation;
using AxiomSharp.Core.NumberSystems;

namespace AxiomPlayground.Engine;

/// <summary>Typst source of results and cell values, written by the library.</summary>
internal static class TypstSource
{
    /// <summary>Typst of a typeset formula, or null when the library cannot convert it.</summary>
    public static string? FromLatex(string? latex)
    {
        if (string.IsNullOrEmpty(latex)) return null;
        // the typeset formula stands on its own when the library cannot write it as Typst
        try { return LatexReader.Parse(latex).ToTypst(); }
        catch (Exception) { return null; }
    }

    /// <summary>
    /// Typst of a cell value: math objects write their own, lists of math values are written as a tuple, everything
    /// else is converted from its <paramref name="latex"/> form.
    /// </summary>
    public static string? Of(object? value, string? latex)
    {
        try
        {
            return value switch
            {
                AxiomSharp.LinearAlgebra.Matrix m => m.ToTypst(),
                AxiomSharp.LinearAlgebra.Vector => FromLatex(latex),
                Expression e => e.ToTypst(),
                IMathFormattable m => m.ToTypst(),
                Rational r => Expression.Constant(r).ToTypst(),
                string => null,
                IEnumerable list => List(list),
                _ => FromLatex(latex),
            };
        }
        catch (Exception) { return null; }
    }

    private static string? List(IEnumerable list)
    {
        var items = list.Cast<object?>().Select(o => o is Expression or IMathFormattable or Rational ? Of(o, null) : null).ToList();
        return items.Count > 0 && items.All(i => i is not null) ? $"({string.Join(", ", items)})" : null;
    }
}
