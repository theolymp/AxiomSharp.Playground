using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;

namespace AxiomPlayground.Engine;

/// <summary>A piece of a signature with the class that colours it.</summary>
public sealed record SignaturePart(string Text, string? Style = null);

/// <summary>One overload of a symbol: its signature, documentation, an example and the page of the documentation site.</summary>
public sealed record SymbolVariant(IReadOnlyList<SignaturePart> Parts, DocEntry? Doc, string? Url, string? Example, string? More = null);

/// <summary>The value of a variable: typeset, as text, and a small plot for a function of one variable.</summary>
public sealed record SymbolValue(string Type, string Text, string? Latex, string? Plot);

/// <summary>A member of the "What can I do with this?" list; <see cref="Insert"/> is the code that calls it.</summary>
public sealed record MemberItem(string Name, string Summary, string Insert);

public sealed record MemberGroup(string Title, IReadOnlyList<MemberItem> Items);

/// <summary>What the cards of the editor show about a symbol. Everything comes from the library; nothing is made up.</summary>
public static class SymbolCards
{
    public const int VariantLimit = 12, GroupLimit = 6;

    private const string Site = "https://theolymp.github.io/AxiomSharp/api/";

    // the first group whose pattern matches the name takes the member
    private static readonly (string Title, Regex? Pattern)[] Groups =
    [
        ("Calculus", Rx("^(Differentiate|Derivative|Integrate|Limit|Series|Taylor|Gradient|Laplace|Fourier|Residue|Antiderivative)")),
        ("Rewrite", Rx("^(Simplify|Expand|Factor|Collect|Reduce|Substitute|Cancel|Apart|Together|Rewrite|Normalize|Rationalize)")),
        ("Solve and analyse", Rx("Solve|Roots?$|Zeros|Extrem|Eigen|Determinant|Inverse|Rank|Decompos|Stable|Poles")),
        ("Evaluate", Rx("^(Evaluate|Compile|Approximate|ToDouble|ToDecimal|Digits)")),
        ("Show", Rx("^(To(Latex|Typst|MathML|String|Svg)|Typeset)")),
        ("More", null),
    ];

    private static Regex Rx(string pattern) => new(pattern, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    public static bool InLibrary(ISymbol symbol) => symbol.ContainingAssembly?.Name.StartsWith("AxiomSharp", StringComparison.Ordinal) == true;

    /// <summary>The type whose members a symbol offers: of a variable or property its type, of a type itself.</summary>
    public static ITypeSymbol? ValueType(ISymbol symbol) => symbol switch
    {
        ILocalSymbol l => l.Type,
        IFieldSymbol f => f.Type,
        IPropertySymbol p => p.Type,
        IParameterSymbol p => p.Type,
        ITypeSymbol t => t,
        _ => null,
    };

    public static SymbolVariant Variant(ISymbol symbol, SymbolDisplayFormat format, DocEntry? doc, Func<string, bool> calls) =>
        new(Parts(symbol, format), doc, Url(symbol), doc?.Example ?? ExampleFor(symbol, calls), MoreFor(symbol));

    /// <summary>The signature with a style per piece; the classes of the cell frame are left out.</summary>
    public static IReadOnlyList<SignaturePart> Parts(ISymbol symbol, SymbolDisplayFormat format)
    {
        var parts = symbol.ToDisplayParts(format);
        var result = new List<SignaturePart>();
        for (int i = 0; i < parts.Length; i++)
        {
            var text = parts[i].ToString();
            if (text is "__Cell" or "NotebookHelpers" && i + 1 < parts.Length && parts[i + 1].ToString() == ".") { i++; continue; }
            var style = parts[i].Kind switch
            {
                SymbolDisplayPartKind.Keyword => "tk-k",
                SymbolDisplayPartKind.ClassName or SymbolDisplayPartKind.StructName or SymbolDisplayPartKind.InterfaceName
                    or SymbolDisplayPartKind.EnumName or SymbolDisplayPartKind.DelegateName or SymbolDisplayPartKind.TypeParameterName
                    or SymbolDisplayPartKind.RecordClassName or SymbolDisplayPartKind.RecordStructName => "tk-t",
                SymbolDisplayPartKind.MethodName or SymbolDisplayPartKind.ExtensionMethodName or SymbolDisplayPartKind.PropertyName => "sig-name",
                SymbolDisplayPartKind.ParameterName => "sig-param",
                SymbolDisplayPartKind.StringLiteral => "tk-s",
                SymbolDisplayPartKind.NumericLiteral => "tk-n",
                _ => null,
            };
            result.Add(new SignaturePart(text, style));
        }
        return result;
    }

    /// <summary>The page of the type on the documentation site; null for symbols outside AxiomSharp.</summary>
    public static string? Url(ISymbol symbol)
    {
        if (!InLibrary(symbol)) return null;
        var type = symbol as INamedTypeSymbol ?? symbol.ContainingType;
        if (type is { IsExtension: true }) type = type.ContainingType;
        if (type is null || type.DeclaredAccessibility != Accessibility.Public) return null;
        var name = type.OriginalDefinition.MetadataName.Replace('`', '-');
        for (var outer = type.ContainingType; outer is not null; outer = outer.ContainingType) name = outer.OriginalDefinition.MetadataName.Replace('`', '-') + "." + name;
        return $"{Site}{type.ContainingNamespace.ToDisplayString()}.{name}.html";
    }

    // the catalogue filtered to the examples that name this function or type
    private static string? MoreFor(ISymbol symbol)
    {
        if (symbol.Name.Length < 3 || !InLibrary(symbol)) return null;
        var name = new Regex($@"\b{Regex.Escape(symbol.Name)}\b", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
        return Examples.All.Any(e => e.Mode == "nb" && e.Loaded && name.IsMatch(e.Text))
            ? new ExampleRoute(Query: symbol.Name).ToFragment()
            : null;
    }

    // for members without an example in their documentation: the shortest gallery cell that really calls this overload
    private static string? ExampleFor(ISymbol symbol, Func<string, bool> calls)
    {
        if (symbol is not IMethodSymbol || symbol.Name.Length < 3) return null;
        if (!InLibrary(symbol) && symbol.ContainingAssembly?.Name != "AxiomPlayground.Engine") return null;
        var call = new Regex($@"\b{Regex.Escape(symbol.Name)}(<\w+>)?[(.]", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
        return Examples.All.Where(e => e.Mode == "nb" && e.Loaded && call.IsMatch(e.Text) && e.Text.Split('\n').Length <= 6)
            .OrderBy(e => e.Text.Length).Select(e => e.Text).Take(4).FirstOrDefault(calls);
    }

    /// <summary>The value of the variable <paramref name="name"/> as the cells above last left it.</summary>
    public static SymbolValue? Value(string name, IEnumerable<CellResult?>? above)
    {
        var symbol = SymbolTable.From(above ?? []).Defined.LastOrDefault(s => s.Name == name && s.Cell > 0);
        return symbol is null ? null : new SymbolValue(symbol.Type, symbol.Text, symbol.Latex, TinyPlot(symbol));
    }

    private const string PlotStyle = "<style>.plot-frame{fill:#fff;stroke:#5b7478}.plot-grid{stroke:#dde8e5}"
        + ".plot-axis{stroke:#5b7478;stroke-width:1.3}.plot-tick,.plot-legend,.plot-title{fill:#4d6468;font:14px sans-serif}</style>";

    private static string? TinyPlot(NotebookSymbol symbol)
    {
        if (symbol.Value is not { } f || f.GetVariables() is not { Count: 1 } variables) return null;
        if (f.ToString() == variables.First()) return null;
        try
        {
            var curve = new Curve(symbol.Name, DoubleEvaluator.Compile(f, variables.First()));
            var svg = SvgPlot.Render([curve], -5, 5, height: 220);
            // the card shows it as an image, out of reach of the page's stylesheet
            return svg.Insert(svg.IndexOf('>') + 1, PlotStyle);
        }
        // a function the evaluator does not know has no plot
        catch (Exception) { return null; }
    }

    /// <summary>
    /// The documented members of a library type, grouped by what they are for; inside a group the ones the examples use
    /// most come first.
    /// </summary>
    public static IReadOnlyList<MemberGroup> Group(IEnumerable<ISymbol> members, string? receiver, Func<ISymbol, DocEntry?> doc)
    {
        var usable = members
            .Where(m => m.DeclaredAccessibility == Accessibility.Public && InLibrary(m)
                && m is IMethodSymbol { MethodKind: MethodKind.Ordinary or MethodKind.ReducedExtension } or IPropertySymbol { IsIndexer: false }
                && (!m.IsStatic || m is IMethodSymbol { MethodKind: MethodKind.ReducedExtension })
                && m.Name is not ("Equals" or "GetHashCode" or "Deconstruct" or "CompareTo" or "Accept"))
            .GroupBy(m => m.Name, StringComparer.Ordinal)
            .Select(g => (Member: g.OrderBy(m => (m as IMethodSymbol)?.Parameters.Length ?? 0).First(), All: g.ToList()))
            .Select(p => (p.Member, Summary: FirstSentence(p.All.Select(m => doc(m)?.Summary).FirstOrDefault(s => s is not null))))
            .Where(p => p.Summary is not null)
            .ToList();
        var used = Examples.All.Where(e => e.Mode == "nb" && e.Loaded).Select(e => e.Text).ToList();
        int Uses(string name) => used.Count(t => t.Contains("." + name, StringComparison.Ordinal));
        return usable
            .GroupBy(p => Groups.First(g => g.Pattern?.IsMatch(p.Member.Name) != false).Title)
            .OrderBy(g => Array.FindIndex(Groups, x => x.Title == g.Key))
            .Select(g => new MemberGroup(g.Key, g.OrderByDescending(p => Uses(p.Member.Name)).ThenBy(p => p.Member.Name, StringComparer.Ordinal)
                .Take(GroupLimit).Select(p => new MemberItem(p.Member.Name, p.Summary!, Call(p.Member, receiver))).ToList()))
            .ToList();
    }

    private static string Call(ISymbol member, string? receiver)
    {
        var target = receiver ?? member.ContainingType.Name;
        return member is IMethodSymbol m
            ? $"{target}.{m.Name}({string.Join(", ", m.Parameters.Where(p => !p.IsOptional && !p.IsParams).Select(p => p.Name))})"
            : $"{target}.{member.Name}";
    }

    // formulas between dollar signs may contain dots, so only a dot outside of them ends the sentence
    public static string? FirstSentence(string? summary)
    {
        if (summary is null) return null;
        bool formula = false;
        for (int i = 0; i < summary.Length; i++)
        {
            if (summary[i] == '$') formula = !formula;
            else if (!formula && (summary[i] == '\n' || summary[i] == '.' && (i + 1 == summary.Length || char.IsWhiteSpace(summary[i + 1]))))
                return summary[..(summary[i] == '\n' ? i : i + 1)];
        }
        return summary;
    }
}
