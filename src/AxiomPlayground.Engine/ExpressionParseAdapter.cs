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
            return ExpOfE(Expression.Parse(text));
        }
        catch (FormatException ex)
        {
            throw new FormulaSyntaxException(ex.Message, 0);
        }
    }

    /// <summary>
    /// Rewrites e^t to exp(t): the library keeps <c>e^x</c> as a power of the constant e, whose derivative then carries
    /// a useless ln(e). Remove once the library normalises this itself.
    /// </summary>
    private static Expression ExpOfE(Expression e)
    {
        var children = e.GetChildren();
        if (children.Count > 0) e = e.WithChildren([.. children.Select(ExpOfE)]);
        return e is PowerExpression { Base: FunctionExpression { FunctionName: "e" } } p ? Expression.Exp(p.Exponent) : e;
    }
}
