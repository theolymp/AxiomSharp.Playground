using AxiomSharp.Core.Expressions;

namespace AxiomPlayground.Engine;

/// <summary>Adapter over AxiomSharp's own <c>Expression.Parse</c>; the library's FormatException becomes a <see cref="FormulaSyntaxException"/>.</summary>
public sealed class ExpressionParseAdapter : IFormulaParser
{
    public Expression Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        try
        {
            return Expression.Parse(text);
        }
        catch (FormatException ex)
        {
            throw new FormulaSyntaxException(ex.Message, 0);
        }
    }
}
