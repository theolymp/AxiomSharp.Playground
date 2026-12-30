using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace AxiomPlayground.Engine;

/// <summary>A named piece of documentation: a parameter, a type parameter or an exception.</summary>
public sealed record DocItem(string Name, string Text);

/// <summary>The documentation of one symbol as plain text; formulas stay LaTeX between dollar signs.</summary>
public sealed record DocEntry(string? Summary = null, IReadOnlyList<DocItem>? Parameters = null, IReadOnlyList<DocItem>? TypeParameters = null,
    string? Returns = null, IReadOnlyList<DocItem>? Exceptions = null, string? Remarks = null, string? Example = null);

/// <summary>Documentation by documentation comment id, loaded from the JSON files that <see cref="DocBuilder"/> writes.</summary>
public sealed class DocIndex
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    private readonly Dictionary<string, DocEntry> _entries = new(StringComparer.Ordinal);

    public int Count => _entries.Count;

    /// <summary>Adds the entries of one JSON file.</summary>
    public void Add(string json) => Add(JsonSerializer.Deserialize<Dictionary<string, DocEntry>>(json, Json) ?? []);

    public void Add(IReadOnlyDictionary<string, DocEntry> entries)
    {
        foreach (var (id, entry) in entries) _entries[id] = entry;
    }

    public DocEntry? Find(string? id) => id is null ? null : _entries.GetValueOrDefault(id);

    /// <summary>The documentation id a symbol is filed under (the definition, for constructed and reduced methods).</summary>
    public static string? IdOf(ISymbol symbol)
    {
        if (symbol is IMethodSymbol { ReducedFrom: { } from }) symbol = from;
        return symbol.OriginalDefinition.GetDocumentationCommentId();
    }
}

/// <summary>
/// Turns the XML documentation files of AxiomSharp and the engine into the compact index: only public symbols of the
/// referenced assemblies, inherited documentation resolved, markup reduced to plain text.
/// </summary>
public static partial class DocBuilder
{
    /// <summary>The entries per assembly, from the XML files in <paramref name="xmlDirectory"/>.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyDictionary<string, DocEntry>> Build(string xmlDirectory)
    {
        var compilation = CSharpCompilation.Create("Docs", references: NotebookRunner.References());
        var assemblies = compilation.References.Select(compilation.GetAssemblyOrModuleSymbol).OfType<IAssemblySymbol>()
            .Where(a => a.Name.StartsWith("AxiomSharp", StringComparison.Ordinal) || a.Name == "AxiomPlayground.Engine")
            .OrderBy(a => a.Name, StringComparer.Ordinal).ToList();
        var raw = new Dictionary<string, XElement>(StringComparer.Ordinal);
        foreach (var assembly in assemblies)
        {
            var path = Path.Combine(xmlDirectory, assembly.Name + ".xml");
            if (!File.Exists(path)) continue;
            foreach (var member in XDocument.Load(path, LoadOptions.PreserveWhitespace).Descendants("member"))
                if (member.Attribute("name")?.Value is { } name) raw[name] = member;
        }
        var result = new Dictionary<string, IReadOnlyDictionary<string, DocEntry>>(StringComparer.Ordinal);
        foreach (var assembly in assemblies)
        {
            var entries = new SortedDictionary<string, DocEntry>(StringComparer.Ordinal);
            foreach (var symbol in Public(assembly.GlobalNamespace))
            {
                if (DocIndex.IdOf(symbol) is not { } id || Resolve(symbol, raw, 0) is not { } element) continue;
                var entry = Render(element);
                if (entry != new DocEntry()) entries[id] = entry;
            }
            if (entries.Count > 0) result[assembly.Name] = entries;
        }
        return result;
    }

    /// <summary>Writes one JSON file per assembly and returns the file names.</summary>
    public static IReadOnlyList<string> Write(string xmlDirectory, string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);
        var files = new List<string>();
        foreach (var (assembly, entries) in Build(xmlDirectory))
        {
            var file = assembly + ".json";
            File.WriteAllText(Path.Combine(outputDirectory, file), JsonSerializer.Serialize(entries, DocIndex.Json));
            files.Add(file);
        }
        return files;
    }

    private static IEnumerable<ISymbol> Public(INamespaceOrTypeSymbol container)
    {
        foreach (var member in container.GetMembers())
        {
            if (member is INamespaceSymbol ns)
            {
                foreach (var s in Public(ns)) yield return s;
                continue;
            }
            if (member.DeclaredAccessibility is not (Accessibility.Public or Accessibility.Protected)) continue;
            yield return member;
            if (member is INamedTypeSymbol type)
                foreach (var s in Public(type)) yield return s;
        }
        // extension blocks are nested types that GetMembers does not list
        if (container is INamedTypeSymbol outer)
            foreach (var block in outer.GetTypeMembers().Where(t => t.IsExtension))
                foreach (var s in block.GetMembers().Where(m => m.DeclaredAccessibility == Accessibility.Public))
                    yield return s;
    }

    private static XElement? Resolve(ISymbol symbol, Dictionary<string, XElement> raw, int depth)
    {
        if (depth > 8) return null;
        var element = DocIndex.IdOf(symbol) is { } id ? raw.GetValueOrDefault(id) : null;
        var inherit = element?.Element("inheritdoc");
        if (element is not null && inherit is null) return element;
        if (inherit?.Attribute("cref")?.Value is { } cref) return Follow(cref, raw, 0);
        foreach (var source in Bases(symbol))
            if (Resolve(source, raw, depth + 1) is { } found) return found;
        return null;
    }

    private static XElement? Follow(string cref, Dictionary<string, XElement> raw, int depth)
    {
        if (depth > 8 || !raw.TryGetValue(cref, out var element)) return null;
        return element.Element("inheritdoc")?.Attribute("cref")?.Value is { } next ? Follow(next, raw, depth + 1) : element;
    }

    private static IEnumerable<ISymbol> Bases(ISymbol symbol)
    {
        ISymbol? overridden = symbol switch
        {
            IMethodSymbol m => m.OverriddenMethod,
            IPropertySymbol p => p.OverriddenProperty,
            IEventSymbol e => e.OverriddenEvent,
            _ => null,
        };
        if (overridden is not null) yield return overridden;
        if (symbol is INamedTypeSymbol type)
        {
            if (type.BaseType is { } b) yield return b;
            foreach (var i in type.Interfaces) yield return i;
        }
        else if (symbol.ContainingType is { } owner)
        {
            foreach (var i in owner.AllInterfaces)
                foreach (var member in i.GetMembers(symbol.Name))
                    if (SymbolEqualityComparer.Default.Equals(owner.FindImplementationForInterfaceMember(member), symbol))
                        yield return member;
        }
    }

    private static DocEntry Render(XElement member)
    {
        IReadOnlyList<DocItem>? Items(string tag, string attribute)
        {
            var items = member.Elements(tag)
                .Select(e => new DocItem(tag == "exception" ? ShortName(e.Attribute(attribute)?.Value ?? "") : e.Attribute(attribute)?.Value ?? "", Text(e) ?? ""))
                .ToList();
            return items.Count > 0 ? items : null;
        }
        return new DocEntry(Text(member.Element("summary")), Items("param", "name"), Items("typeparam", "name"),
            Text(member.Element("returns") ?? member.Element("value")), Items("exception", "cref"), Text(member.Element("remarks")),
            Code(member.Element("example")));
    }

    // the code of an example, with its indentation removed; an example without code is left out
    private static string? Code(XElement? example)
    {
        if (example?.Descendants("code").FirstOrDefault()?.Value is not { } code) return null;
        var lines = code.Replace("\r", "", StringComparison.Ordinal).Split('\n').SkipWhile(string.IsNullOrWhiteSpace).Reverse()
            .SkipWhile(string.IsNullOrWhiteSpace).Reverse().ToList();
        if (lines.Count == 0) return null;
        int indent = lines.Where(l => !string.IsNullOrWhiteSpace(l)).Min(l => l.Length - l.TrimStart().Length);
        return string.Join("\n", lines.Select(l => l.Length >= indent ? l[indent..] : l));
    }

    private static string? Text(XElement? element)
    {
        if (element is null) return null;
        var sb = new StringBuilder();
        Append(element, sb);
        // MathText splits on single dollar signs
        var text = sb.ToString().Replace("$$", "$", StringComparison.Ordinal);
        var paragraphs = text.Split('\u2029').Select(p => Space().Replace(p, " ").Trim()).Where(p => p.Length > 0);
        var joined = string.Join("\n", paragraphs);
        return joined.Length == 0 ? null : joined;
    }

    private static void Append(XElement element, StringBuilder sb)
    {
        foreach (var node in element.Nodes())
        {
            if (node is XText text) { sb.Append(text.Value); continue; }
            if (node is not XElement e) continue;
            switch (e.Name.LocalName)
            {
                case "see" or "seealso":
                    if (e.Value.Length > 0) Append(e, sb);
                    else sb.Append(e.Attribute("cref") is { } c ? ShortName(c.Value) : e.Attribute("langword")?.Value ?? e.Attribute("href")?.Value);
                    break;
                case "paramref" or "typeparamref": sb.Append(e.Attribute("name")?.Value); break;
                case "para" or "code" or "list": sb.Append('\u2029'); Append(e, sb); sb.Append('\u2029'); break;
                case "item": sb.Append('\u2029').Append("- "); Append(e, sb); break;
                case "term": Append(e, sb); sb.Append(": "); break;
                default: Append(e, sb); break;
            }
        }
    }

    // "M:A.B.Type`1.Method(System.Int32)" -> "Method"; a type keeps its own name
    private static string ShortName(string cref)
    {
        var name = cref.Length > 2 && cref[1] == ':' ? cref[2..] : cref;
        int paren = name.IndexOf('(');
        if (paren >= 0) name = name[..paren];
        var parts = Arity().Replace(name, "").Split('.');
        if (parts[^1] is "#ctor" && parts.Length > 1) return parts[^2];
        return parts[^1];
    }

    [GeneratedRegex(@"[ \t\r\n]+")]
    private static partial Regex Space();

    [GeneratedRegex(@"`+\d+|\{[^}]*\}")]
    private static partial Regex Arity();
}
