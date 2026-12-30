using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace AxiomPlayground.Engine;

/// <summary>A number literal of a cell: the range it takes in the code and its text, with the sign when it has one.</summary>
public sealed record NumberLiteral(int From, int To, string Text, bool Signed);

/// <summary>
/// Changing a number of a cell in steps, as dragging it does. A step is one unit of the last digit written: $0.01$ for
/// <c>0.05</c>, $1$ for <c>3</c>.
/// </summary>
public static class NumberScrub
{
    /// <summary>The literal that <paramref name="position"/> touches; none in strings, comments, hexadecimal or binary numbers.</summary>
    public static NumberLiteral? At(string code, int position)
    {
        SyntaxToken previous = default, beforePrevious = default;
        foreach (var token in SyntaxFactory.ParseTokens(code))
        {
            if (token.SpanStart > position) return null;
            if (token.IsKind(SyntaxKind.NumericLiteralToken) && position <= token.Span.End)
            {
                if (!Parts(token.Text, out _, out _)) return null;
                return previous.IsKind(SyntaxKind.MinusToken) && !EndsOperand(beforePrevious)
                    ? new(previous.SpanStart, token.Span.End, code[previous.SpanStart..token.Span.End], true)
                    : new(token.SpanStart, token.Span.End, token.Text, false);
            }
            (beforePrevious, previous) = (previous, token);
        }
        return null;
    }

    /// <summary>
    /// The literal <paramref name="steps"/> steps further, written with the same digits after the point and the same
    /// exponent and suffix. A number that had no sign and turns negative is put in parentheses.
    /// </summary>
    public static string Step(string text, int steps, bool signed)
    {
        bool negative = signed && text.StartsWith('-');
        string digits = negative ? text[1..].TrimStart() : text;
        if (steps == 0 || !Parts(digits, out var mantissa, out var rest)) return text;
        int point = mantissa.IndexOf('.');
        int places = point < 0 ? 0 : mantissa.Length - point - 1;
        try
        {
            decimal unit = 1;
            for (int i = 0; i < places; i++) unit /= 10;
            decimal value = decimal.Parse(mantissa, CultureInfo.InvariantCulture);
            value = (negative ? -value : value) + steps * unit;
            // an unsigned type cannot go below zero
            if (value < 0 && rest.Contains('u', StringComparison.OrdinalIgnoreCase)) value = 0;
            string written = value.ToString("F" + places, CultureInfo.InvariantCulture) + rest;
            return value < 0 && !signed ? $"({written})" : written;
        }
        catch (OverflowException) { return text; }
    }

    // splits a decimal literal into the part that is stepped and the exponent with the suffix
    private static bool Parts(string literal, out string mantissa, out string rest)
    {
        int end = 0;
        while (end < literal.Length && (char.IsAsciiDigit(literal[end]) || literal[end] == '.')) end++;
        (mantissa, rest) = (literal[..end], literal[end..]);
        // 0x1F, 0b101 and 1_000 are written that way for a reason: leave them alone
        return end > 0 && (rest.Length == 0 || "eEmMdDfFlLuU".Contains(rest[0]));
    }

    private static bool EndsOperand(SyntaxToken token) =>
        token.IsKind(SyntaxKind.IdentifierToken) || token.IsKind(SyntaxKind.NumericLiteralToken)
        || token.IsKind(SyntaxKind.CloseParenToken) || token.IsKind(SyntaxKind.CloseBracketToken) || token.IsKind(SyntaxKind.CloseBraceToken);
}
