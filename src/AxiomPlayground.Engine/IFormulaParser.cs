using System.Diagnostics.CodeAnalysis;
using AxiomSharp.Core.Expressions;

namespace AxiomPlayground.Engine;

/// <summary>
/// Turns plain math text such as <c>x^2 sin x</c> or <c>2x+1</c> into an AxiomSharp <see cref="Expression"/>.
/// This is the single seam between the playground and the text front end: once AxiomSharp ships
/// <c>Expression.Parse</c>, add an adapter implementing this interface and register it in
/// <see cref="FormulaParsers.Default"/>; nothing else in the playground needs to change.
/// </summary>
public interface IFormulaParser
{
    /// <summary>Parses <paramref name="text"/>; throws <see cref="FormulaSyntaxException"/> on malformed input.</summary>
    Expression Parse(string text);

    /// <summary>Parses <paramref name="text"/>; returns false and a readable message instead of throwing.</summary>
    bool TryParse(string text, [NotNullWhen(true)] out Expression? expression, [NotNullWhen(false)] out string? error)
    {
        try
        {
            expression = Parse(text);
            error = null;
            return true;
        }
        catch (FormulaSyntaxException ex)
        {
            expression = null;
            error = ex.Message;
            return false;
        }
    }
}

/// <summary>Malformed formula text; <see cref="Position"/> is the zero-based character index of the problem.</summary>
public sealed class FormulaSyntaxException(string message, int position) : Exception(message)
{
    public int Position { get; } = position;
}

/// <summary>The one place where the active parser is chosen.</summary>
public static class FormulaParsers
{
    /// <summary>The parser used by the playground.</summary>
    public static IFormulaParser Default { get; set; } = new SimpleFormulaParser();
}
