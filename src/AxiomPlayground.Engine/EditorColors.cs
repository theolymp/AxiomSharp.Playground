using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace AxiomPlayground.Engine;

/// <summary>
/// One coloured stretch of editor text. <see cref="Class"/> says what it is (k keyword, t type, f function or method,
/// v variable, p parameter, s string, n number, c comment; empty for none); <see cref="Card"/> is set when the name has
/// a hover card worth opening: a library member with documentation or a variable with a value.
/// </summary>
public sealed record ColorSpan(int From, int To, string Class, bool Card = false);

public sealed partial class LanguageService
{
    /// <summary>Colours of a cell by what its words mean to the compiler, with the cells above in view.</summary>
    public IReadOnlyList<ColorSpan> Colors(string code, IEnumerable<CellResult?>? above = null)
    {
        var s = Analyze(code, 0, above);
        var cell = new Microsoft.CodeAnalysis.Text.TextSpan(s.Start, s.Length);
        var spans = new List<ColorSpan>();
        void Add(Microsoft.CodeAnalysis.Text.TextSpan at, string kind, bool card = false)
        {
            if (at.Length > 0 && at.Start >= cell.Start && at.End <= cell.End && (kind.Length > 0 || card))
                spans.Add(new ColorSpan(at.Start - s.Start, at.End - s.Start, kind, card));
        }

        foreach (var trivia in s.Root.DescendantTrivia(cell, descendIntoTrivia: false))
            if (trivia.Kind() is SyntaxKind.SingleLineCommentTrivia or SyntaxKind.MultiLineCommentTrivia
                or SyntaxKind.SingleLineDocumentationCommentTrivia or SyntaxKind.MultiLineDocumentationCommentTrivia)
                Add(trivia.Span, "c");

        foreach (var token in s.Root.DescendantTokens(cell))
        {
            switch (token.Kind())
            {
                case SyntaxKind.NumericLiteralToken: Add(token.Span, "n"); break;
                case SyntaxKind.StringLiteralToken or SyntaxKind.CharacterLiteralToken or SyntaxKind.InterpolatedStringTextToken
                    or SyntaxKind.InterpolatedStringStartToken or SyntaxKind.InterpolatedVerbatimStringStartToken
                    or SyntaxKind.InterpolatedStringEndToken or SyntaxKind.SingleLineRawStringLiteralToken
                    or SyntaxKind.MultiLineRawStringLiteralToken or SyntaxKind.Utf8StringLiteralToken: Add(token.Span, "s"); break;
                case SyntaxKind.IdentifierToken: Name(token); break;
                default:
                    if (SyntaxFacts.IsKeywordKind(token.Kind())) Add(token.Span, "k");
                    break;
            }
        }
        return spans.OrderBy(c => c.From).ToList();

        void Name(SyntaxToken token)
        {
            var node = token.Parent!;
            if (node is IdentifierNameSyntax { IsVar: true } && s.Model.GetSymbolInfo(node).Symbol is ITypeSymbol
                || token.Text == "nameof" && s.Model.GetSymbolInfo(node).Symbol is null)
            {
                Add(token.Span, "k");
                return;
            }
            var symbol = s.Model.GetDeclaredSymbol(node);
            if (symbol is null)
            {
                SyntaxNode named = node.Parent is MemberAccessExpressionSyntax access && access.Name == node ? access : node;
                var info = s.Model.GetSymbolInfo(named);
                symbol = info.Symbol ?? info.CandidateSymbols.FirstOrDefault() ?? s.Model.GetMemberGroup(named).FirstOrDefault();
            }
            if (symbol is IMethodSymbol { MethodKind: MethodKind.Constructor } constructor) symbol = constructor.ContainingType;
            if (symbol is null || symbol.Name.StartsWith("__", StringComparison.Ordinal)) return;
            bool own = IsFromCellAbove(symbol);
            var kind = symbol switch
            {
                ITypeSymbol => "t",
                IMethodSymbol => "f",
                IParameterSymbol => "p",
                ILocalSymbol or IRangeVariableSymbol => "v",
                IFieldSymbol when own => "v",
                _ => "",
            };
            var card = own ? SymbolCards.Value(symbol.Name, above) is not null
                : symbol.Locations.All(l => !l.IsInSource) && docs.Find(DocIndex.IdOf(symbol)) is not null;
            Add(token.Span, kind, card);
        }
    }
}

public static partial class FormulaAssist
{
    private static readonly Regex Words = new(@"(?<word>\p{L}[\p{L}\p{N}_]*)|(?<number>\d+(\.\d+)?)", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    /// <summary>Colours of a formula line: the functions and commands it knows, and numbers.</summary>
    public static IReadOnlyList<ColorSpan> Colors(string text) =>
        Words.Matches(text).Select(m => m.Groups["number"].Success ? new ColorSpan(m.Index, m.Index + m.Length, "n")
            : Describe(text, m.Index) is not null ? new ColorSpan(m.Index, m.Index + m.Length, "f", true) : null)
            .OfType<ColorSpan>().ToList();
}
