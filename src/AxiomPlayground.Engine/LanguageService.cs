using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace AxiomPlayground.Engine;

/// <summary>One completion proposal. <see cref="Rank"/>: 0 cell and playground names, 1 AxiomSharp, 2 the rest, 3 keywords.</summary>
public sealed record CompletionItem(string Label, string Kind, string Detail, int Rank, string? DocId = null, string? Summary = null, int Overloads = 1);

/// <summary>Proposals that replace the text from <see cref="From"/> (an offset into the cell) to the cursor.</summary>
public sealed record Completion(int From, IReadOnlyList<CompletionItem> Items, bool Partial = false);

/// <summary>One parameter as it appears in a signature.</summary>
public sealed record ParameterHelp(string Label, string Name);

/// <summary>One overload; <see cref="ActiveParameter"/> is -1 when the argument at the cursor has no parameter.</summary>
public sealed record SignatureItem(string Label, IReadOnlyList<ParameterHelp> Parameters, int ActiveParameter, DocEntry? Doc);

public sealed record SignatureHelp(IReadOnlyList<SignatureItem> Signatures, int ActiveSignature);

/// <summary>What a name in the cell is: signature, documentation and the span of the name.</summary>
public sealed record SymbolDetails(string Name, string Kind, string Signature, DocEntry? Doc, int Overloads, int From, int To)
{
    /// <summary>The overloads to leaf through; the first one is the one at the cursor.</summary>
    public IReadOnlyList<SymbolVariant>? Variants { get; init; }

    /// <summary>The value of a variable of a cell above.</summary>
    public SymbolValue? Value { get; init; }

    /// <summary>True when "What can I do with this?" has something to list.</summary>
    public bool HasMembers { get; init; }
}

/// <summary>
/// Completion, signature help and symbol information for cell code, from Roslyn's semantic model over the same header,
/// usings, helpers and inherited variables that <see cref="NotebookRunner"/> compiles. Variables of the cells above are
/// known once those cells have run.
/// </summary>
public sealed partial class LanguageService(DocIndex docs)
{
    private sealed record Source(SemanticModel Model, SyntaxNode Root, int Start, int Length, int Position);

    private static CSharpCompilation? _base;

    /// <summary>Signatures of the symbols already shown; the full list has thousands of them.</summary>
    private static readonly ConditionalWeakTable<ISymbol, string> SignatureTexts = new();

    // the members a gallery cell calls, found once per cell
    private static readonly ConcurrentDictionary<string, HashSet<string>> Called = new(StringComparer.Ordinal);

    private static bool Calls(string cell, string? id) => id is not null && Called.GetOrAdd(cell, static text =>
    {
        var s = Analyze(text, 0, null);
        return s.Root.DescendantNodes().OfType<InvocationExpressionSyntax>()
            .Select(call => s.Model.GetSymbolInfo(call).Symbol is { } member ? DocIndex.IdOf(member) : null)
            .OfType<string>().ToHashSet(StringComparer.Ordinal);
    }).Contains(id);

    private static Source Analyze(string code, int position, IEnumerable<CellResult?>? above)
    {
        position = Math.Clamp(position, 0, code.Length);
        var (statements, types) = NotebookRunner.SplitTypes(code);
        var (prefix, suffix) = NotebookRunner.Frame(above, types);
        var tree = CSharpSyntaxTree.ParseText(prefix + statements + suffix, new CSharpParseOptions(LanguageVersion.Latest));
        // one base compilation: the symbols of the references are bound once, not for every request
        _base ??= CSharpCompilation.Create("Assist", [], NotebookRunner.References(),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, concurrentBuild: false));
        var compilation = _base.AddSyntaxTrees(tree);
        return new Source(compilation.GetSemanticModel(tree), tree.GetRoot(), prefix.Length, code.Length, prefix.Length + position);
    }

    private static bool InTextOrComment(Source s)
    {
        var trivia = s.Root.FindTrivia(Math.Max(s.Start, s.Position - 1));
        if (trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) && s.Position > trivia.SpanStart) return true;
        if (trivia.IsKind(SyntaxKind.MultiLineCommentTrivia) && s.Position > trivia.SpanStart && s.Position < trivia.Span.End) return true;
        var token = s.Root.FindToken(Math.Max(s.Start, s.Position - 1));
        return token.Kind() is SyntaxKind.StringLiteralToken or SyntaxKind.CharacterLiteralToken or SyntaxKind.InterpolatedStringTextToken
            && s.Position > token.SpanStart && (s.Position < token.Span.End || !token.Text.EndsWith('"'));
    }

    public Completion Complete(string code, int position, IEnumerable<CellResult?>? above = null)
    {
        var s = Analyze(code, position, above);
        var text = s.Root.SyntaxTree.GetText();
        int from = s.Position;
        while (from > s.Start && SyntaxFacts.IsIdentifierPartCharacter(text[from - 1])) from--;
        var none = new Completion(from - s.Start, []);
        if (InTextOrComment(s) || (from < s.Position && char.IsDigit(text[from]))) return none;

        var before = s.Root.FindToken(from).GetPreviousToken();
        if (s.Root.FindToken(from) is var at && at.Span.End <= from) before = at;
        IEnumerable<ISymbol> symbols;
        var keywords = false;
        if (before.IsKind(SyntaxKind.DotToken))
        {
            var left = before.Parent switch
            {
                MemberAccessExpressionSyntax m => m.Expression,
                QualifiedNameSyntax q => q.Left,
                MemberBindingExpressionSyntax b => b.Parent?.FirstAncestorOrSelf<ConditionalAccessExpressionSyntax>()?.Expression,
                _ => (SyntaxNode?)null,
            };
            if (left is null) return none;
            if (s.Model.GetSymbolInfo(left).Symbol is INamespaceOrTypeSymbol container)
                symbols = s.Model.LookupSymbols(from, container, includeReducedExtensionMethods: true).Where(m => m is INamespaceOrTypeSymbol || m.IsStatic);
            else if (s.Model.GetTypeInfo(left).Type is { TypeKind: not TypeKind.Error } type)
                symbols = s.Model.LookupSymbols(from, type, includeReducedExtensionMethods: true)
                    .Where(m => m is not INamedTypeSymbol && !m.IsStatic);
            else return none;
        }
        else if (before.IsKind(SyntaxKind.NewKeyword))
            symbols = s.Model.LookupNamespacesAndTypes(from);
        else
        {
            keywords = true;
            symbols = s.Model.LookupSymbols(from);
        }

        // signatures and documentation are the expensive part, so only names that match the typed letters get them; the types
        // of .NET, thousands of them, wait for a second letter
        var typed = text.ToString(TextSpan.FromBounds(from, s.Position));
        bool everything = !keywords || typed.Length > 1;
        var names = symbols.Where(m => Matches(m.Name, typed) && Offered(m, s) && (everything || Rank(m) < 2))
            .GroupBy(m => m.Name, StringComparer.Ordinal)
            .OrderBy(g => g.Min(Rank))
            .ThenBy(g => !g.Key.StartsWith(typed, StringComparison.OrdinalIgnoreCase))
            .ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
            .ToList();
        bool partial = !everything || names.Count > MaxItems;
        var items = names.Take(MaxItems)
            .Select(g => Item(g.OrderBy(Rank).ThenBy(m => (m as IMethodSymbol)?.Parameters.Length ?? 0).ToList()))
            .ToList();
        if (keywords) items.AddRange(Keywords.Where(k => Matches(k, typed)).Select(k => new CompletionItem(k, "keyword", "", 3)));
        return new Completion(from - s.Start, [.. items.OrderBy(i => i.Rank).ThenBy(i => i.Label, StringComparer.OrdinalIgnoreCase)], partial);
    }

    private const int MaxItems = 400;

    /// <summary>Whether the typed letters occur in the name in this order, ignoring case (the rule of the editor's own filter).</summary>
    private static bool Matches(string name, string typed)
    {
        int next = 0;
        foreach (char c in name)
            if (next < typed.Length && char.ToUpperInvariant(c) == char.ToUpperInvariant(typed[next])) next++;
        return next == typed.Length;
    }

    private static readonly string[] Keywords =
        ["var", "new", "if", "else", "for", "foreach", "while", "return", "true", "false", "null", "int", "double", "string", "bool"];

    private static readonly HashSet<string> Hidden = new(StringComparer.Ordinal)
    {
        "Equals", "GetHashCode", "GetType", "ReferenceEquals", "MemberwiseClone", "Finalize", "Captured", "Budget", "Scope", "CheckBudget",
    };

    private static bool Offered(ISymbol m, Source s)
    {
        if (!m.CanBeReferencedByName || m.Name.StartsWith("__", StringComparison.Ordinal) || Hidden.Contains(m.Name)) return false;
        if (m is IMethodSymbol { MethodKind: not (MethodKind.Ordinary or MethodKind.ReducedExtension or MethodKind.LocalFunction) }) return false;
        // a local is in scope for Roslyn in the whole block, also above its declaration
        if (m is ILocalSymbol local && local.DeclaringSyntaxReferences.FirstOrDefault() is { } d && d.Span.End >= s.Position) return false;
        return m is not INamedTypeSymbol { IsExtension: true };
    }

    private static int Rank(ISymbol m)
    {
        if (m.Locations.Any(l => l.IsInSource)) return 0;
        if (m.ContainingType?.Name == nameof(NotebookHelpers)) return 0;
        var assembly = (m as IAliasSymbol)?.Target.ContainingAssembly ?? m.ContainingAssembly;
        return assembly?.Name.StartsWith("AxiomSharp", StringComparison.Ordinal) == true ? 1 : 2;
    }

    private CompletionItem Item(IReadOnlyList<ISymbol> overloads)
    {
        var m = overloads[0];
        int rank = Rank(m);
        var id = DocIndex.IdOf(m);
        var summary = rank <= 1 ? overloads.Select(o => docs.Find(DocIndex.IdOf(o))?.Summary).FirstOrDefault(t => t is not null) : null;
        return new CompletionItem(m.Name, KindOf(m), SignatureTexts.GetValue(m, Signature), rank, id, summary, overloads.Count);
    }

    private static string KindOf(ISymbol m) => m switch
    {
        IMethodSymbol => "method",
        IPropertySymbol => "property",
        IFieldSymbol => "field",
        ILocalSymbol or IParameterSymbol => "variable",
        INamespaceSymbol => "namespace",
        IAliasSymbol => "type",
        INamedTypeSymbol t => t.TypeKind switch { TypeKind.Interface => "interface", TypeKind.Enum => "enum", _ => "type" },
        IEventSymbol => "event",
        _ => "name",
    };

    private static readonly SymbolDisplayFormat Format = new(
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters,
        memberOptions: SymbolDisplayMemberOptions.IncludeParameters | SymbolDisplayMemberOptions.IncludeType | SymbolDisplayMemberOptions.IncludeContainingType,
        parameterOptions: SymbolDisplayParameterOptions.IncludeType | SymbolDisplayParameterOptions.IncludeName
            | SymbolDisplayParameterOptions.IncludeParamsRefOut | SymbolDisplayParameterOptions.IncludeDefaultValue
            | SymbolDisplayParameterOptions.IncludeOptionalBrackets,
        kindOptions: SymbolDisplayKindOptions.IncludeTypeKeyword,
        localOptions: SymbolDisplayLocalOptions.IncludeType,
        delegateStyle: SymbolDisplayDelegateStyle.NameAndSignature,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.UseSpecialTypes);

    private static string Signature(ISymbol m)
    {
        // the containing class of the cell and of the helpers says nothing to the reader
        var text = m.ToDisplayString(Format);
        return text.Replace("__Cell.", "", StringComparison.Ordinal).Replace("NotebookHelpers.", "", StringComparison.Ordinal);
    }

    public SignatureHelp? Signatures(string code, int position, IEnumerable<CellResult?>? above = null)
    {
        var s = Analyze(code, position, above);
        var token = s.Root.FindToken(Math.Max(s.Start, s.Position - 1));
        for (var node = token.Parent; node is not null; node = node.Parent)
        {
            if (node is not BaseArgumentListSyntax list) continue;
            var (open, close) = list switch
            {
                ArgumentListSyntax a => (a.OpenParenToken, a.CloseParenToken),
                BracketedArgumentListSyntax b => (b.OpenBracketToken, b.CloseBracketToken),
                _ => default,
            };
            if (s.Position < open.Span.End || (!close.IsMissing && s.Position > close.SpanStart)) continue;

            var methods = Candidates(s, list.Parent!, out var chosen);
            if (methods.Count == 0) continue;
            var separators = list.Arguments.GetSeparators().Count(c => c.Span.End <= s.Position);
            var argument = separators < list.Arguments.Count ? list.Arguments[separators] : null;
            var named = argument?.NameColon?.Name.Identifier.ValueText;
            var items = methods.Select(m =>
            {
                var parameters = m.Parameters.Select(p => new ParameterHelp(p.ToDisplayString(Format), p.Name)).ToList();
                int active = named is not null ? parameters.FindIndex(p => p.Name == named)
                    : separators < parameters.Count ? separators
                    : m.Parameters.LastOrDefault()?.IsParams == true ? parameters.Count - 1 : -1;
                var label = m.MethodKind == MethodKind.Constructor
                    ? $"new {m.ContainingType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)}({string.Join(", ", parameters.Select(p => p.Label))})"
                    : Signature(m);
                return new SignatureItem(label, parameters, active, docs.Find(DocIndex.IdOf(m)));
            }).ToList();

            // the overload the compiler picked if it still fits what is typed, otherwise the first that does
            int selected = methods.FindIndex(m => SymbolEqualityComparer.Default.Equals(m, chosen));
            if (selected < 0 || items[selected].ActiveParameter < 0) selected = items.FindIndex(i => i.ActiveParameter >= 0);
            return new SignatureHelp(items, Math.Max(0, selected));
        }
        return null;
    }

    private static List<IMethodSymbol> Candidates(Source s, SyntaxNode call, out ISymbol? chosen)
    {
        chosen = s.Model.GetSymbolInfo(call).Symbol;
        IEnumerable<ISymbol> found = [];
        switch (call)
        {
            case InvocationExpressionSyntax invocation:
                found = s.Model.GetMemberGroup(invocation.Expression);
                if (!found.Any()) found = s.Model.GetSymbolInfo(invocation).CandidateSymbols;
                if (!found.Any() && s.Model.GetTypeInfo(invocation.Expression).Type is INamedTypeSymbol { DelegateInvokeMethod: { } invoke })
                    found = [invoke];
                break;
            case BaseObjectCreationExpressionSyntax creation:
                if ((creation is ObjectCreationExpressionSyntax o ? s.Model.GetSymbolInfo(o.Type).Symbol : s.Model.GetTypeInfo(creation).Type) is INamedTypeSymbol type)
                    found = type.InstanceConstructors.Where(c => c.DeclaredAccessibility == Accessibility.Public);
                break;
        }
        return found.OfType<IMethodSymbol>().OrderBy(m => m.Parameters.Length).ToList();
    }

    public SymbolDetails? Describe(string code, int position, IEnumerable<CellResult?>? above = null)
    {
        var s = Analyze(code, position, above);
        if (InTextOrComment(s)) return null;
        var token = s.Root.FindToken(Math.Min(s.Position, s.Start + s.Length));
        if (!token.IsKind(SyntaxKind.IdentifierToken) && s.Position > s.Start) token = s.Root.FindToken(s.Position - 1);
        if (!token.IsKind(SyntaxKind.IdentifierToken) || token.SpanStart < s.Start || token.Span.End > s.Start + s.Length) return null;
        var node = token.Parent!;
        ISymbol? symbol = s.Model.GetDeclaredSymbol(node);
        IReadOnlyList<ISymbol> group = [];
        if (symbol is null)
        {
            SyntaxNode named = node.Parent is MemberAccessExpressionSyntax access && access.Name == node ? access : node;
            var info = s.Model.GetSymbolInfo(named);
            group = s.Model.GetMemberGroup(named);
            symbol = info.Symbol ?? info.CandidateSymbols.FirstOrDefault() ?? group.FirstOrDefault();
        }
        if (symbol is IMethodSymbol { MethodKind: MethodKind.Constructor } constructor) symbol = constructor.ContainingType;
        if (symbol is null || symbol.Name.StartsWith("__", StringComparison.Ordinal)) return null;
        var doc = docs.Find(DocIndex.IdOf(symbol));
        var variants = new[] { symbol }.Concat(group.Where(m => !SymbolEqualityComparer.Default.Equals(m, symbol)
                && !SymbolEqualityComparer.Default.Equals(m, (symbol as IMethodSymbol)?.ConstructedFrom))).Take(SymbolCards.VariantLimit)
            // only the overload shown first looks for an example in the gallery: that compiles cells
            .Select((m, i) => SymbolCards.Variant(m, Format, docs.Find(DocIndex.IdOf(m)),
                cell => i == 0 && Calls(cell, DocIndex.IdOf(m)))).ToList();
        return new SymbolDetails(symbol.Name, KindOf(symbol), Signature(symbol), doc, Math.Max(1, group.Count),
            token.SpanStart - s.Start, token.Span.End - s.Start)
        {
            Variants = variants,
            Value = symbol is IFieldSymbol or ILocalSymbol && IsFromCellAbove(symbol) ? SymbolCards.Value(symbol.Name, above) : null,
            HasMembers = SymbolCards.ValueType(symbol) is { } type && SymbolCards.InLibrary(type),
        };
    }

    // variables of the cells above are fields of the frame, so a local of this cell never gets their value
    private static bool IsFromCellAbove(ISymbol symbol) => symbol is IFieldSymbol { ContainingType.Name: "__Cell" };

    /// <summary>"What can I do with this?": the most useful members of the value or type at the cursor, in groups.</summary>
    public IReadOnlyList<MemberGroup> Members(string code, int position, IEnumerable<CellResult?>? above = null)
    {
        var s = Analyze(code, position, above);
        var token = s.Root.FindToken(Math.Min(s.Position, s.Start + s.Length));
        if (!token.IsKind(SyntaxKind.IdentifierToken) && s.Position > s.Start) token = s.Root.FindToken(s.Position - 1);
        if (!token.IsKind(SyntaxKind.IdentifierToken)) return [];
        var symbol = s.Model.GetDeclaredSymbol(token.Parent!) ?? s.Model.GetSymbolInfo(token.Parent!).Symbol;
        if (symbol is null || SymbolCards.ValueType(symbol) is not { } type) return [];
        var found = s.Model.LookupSymbols(token.SpanStart, type, includeReducedExtensionMethods: true);
        var receiver = symbol is INamedTypeSymbol ? null : symbol.Name;
        return SymbolCards.Group(found, receiver, m => docs.Find(DocIndex.IdOf(m)));
    }
}
