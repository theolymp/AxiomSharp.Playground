using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using AxiomPlayground.Engine;
using Xunit;

namespace AxiomPlayground.Tests;

public class CatalogueTests
{
    // modules that have nothing to show
    private static readonly string[] NothingToShow = ["Analyzers", "Generators"];

    // every module of the library; an example names a type of it, or it is listed below
    private static readonly string[] Modules =
    [
        "AdvancedFunctions", "AlgebraicStructures", "Algorithms", "Analyzers", "Antennas", "Audio", "Calculus", "Chemistry", "Circuits", "Color", "Combinatorics",
        "Astronomy", "Biology", "Languages", "Control", "Core", "Dynamics", "Earth", "Finance", "Formulas", "FunctionalAnalysis", "Generators", "Geometry", "GraphTheory", "LinearAlgebra", "Logic",
        "NumberSystems.Conversion", "NumberTheory", "NumericalAnalysis", "Optics", "Optimization", "Physics", "Quantum", "Realtime", "Sets",
        "SignalProcessing", "Statistics", "Streaming", "Topology", "Units", "Visualization",
    ];

    // to be emptied: modules that still have no example
    private static readonly string[] WithoutExample = WithoutExampleList.Modules;

    private static IEnumerable<Type> LibraryTypes() => Directory.GetFiles(AppContext.BaseDirectory, "AxiomSharp.*.dll")
        .SelectMany(file => Assembly.LoadFrom(file).GetExportedTypes());

    private static string Name(Type type) => type.FullName!["AxiomSharp.".Length..].Replace('`', '-');

    [Fact]
    public void TheIndexHoldsTheHeadsOfTheTopicFiles()
    {
        var expected = ExampleFile.Index(ExampleBodies.Files());
        var path = Path.Combine(ExampleBodies.Root, "src", "AxiomPlayground.Engine", "examples.index");
        if (Environment.GetEnvironmentVariable("WRITE_EXAMPLE_INDEX") is not null) File.WriteAllText(path, expected);
        Assert.Equal(expected, File.ReadAllText(path).ReplaceLineEndings("\n"));
    }

    [Fact]
    public void EveryTopicFileIsListedAndEveryExampleHasItsOwnAddress()
    {
        var files = Directory.GetFiles(ExampleBodies.Examples, "*.md", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(ExampleBodies.Examples, f).Replace('\\', '/')[..^3]);
        Assert.Equal(files.Order(StringComparer.Ordinal), Examples.Topics.Select(t => t.Path).Order(StringComparer.Ordinal));
        Assert.Equal(Examples.All.Count, Examples.Areas.Sum(a => a.Examples.Count()));
        Assert.All(Examples.Areas, a => Assert.NotEmpty(a.Topics));
        Assert.All(Examples.Topics, t => Assert.EndsWith(".", t.Sentence));
        Assert.Equal(Examples.All.Count, Examples.All.Select(e => e.Title).Distinct().Count());
        Assert.Equal(Examples.All.Count, Examples.All.Select(e => e.Slug).Distinct().Count());
        Assert.All(Examples.All, e =>
        {
            Assert.EndsWith(".", e.Description);
            Assert.NotEmpty(e.Subjects);
            Assert.All(e.Kinds, k => Assert.Contains(k, ExampleIndex.KindNames));
            Assert.Equal(e, ExampleRoute.Parse(ExampleRoute.Of(e).ToFragment())!.Find());
        });
    }

    /// <summary>The examples that were once lines of C#, moved without loss: mode, sentence, code and file of each.</summary>
    [Fact]
    public void TheExamplesMovedFromCodeAreUnchanged()
    {
        var path = Path.Combine(ExampleBodies.Root, "tests", "AxiomPlayground.Tests", "moved-examples.tsv");
        var examples = Examples.All.ToDictionary(e => e.Title, StringComparer.Ordinal);
        Assert.All(File.ReadAllLines(path), line =>
        {
            var parts = line.Split('\t');
            Assert.True(examples.TryGetValue(parts[0], out var e), parts[0]);
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\0', e.Mode, e.Description, e.Text, e.File ?? "")));
            Assert.True(parts[1] == Convert.ToHexStringLower(hash), parts[0]);
        });
    }

    // the library line is what the documentation links and the related examples go by
    [Fact]
    public void TheLibraryLineNamesTheTypesOfTheCode()
    {
        var types = LibraryTypes().GroupBy(t => t.Name.Split('`')[0], StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.OrderBy(t => t.IsGenericType).Select(Name).ToArray(), StringComparer.Ordinal);
        var all = LibraryTypes().Select(Name).ToHashSet(StringComparer.Ordinal);
        Assert.All(Examples.All, e =>
        {
            Assert.All(e.Library, type => Assert.True(all.Contains(type), $"{e.Title}: {type}"));
            if (e.Mode != "nb") return;
            var code = Regex.Replace(Regex.Replace(e.Text, "\"(?:[^\"\\\\]|\\\\.)*\"", "\"\""), "//.*", "");
            code = Regex.Replace(code, @"(?<=[\w\])])\.[A-Z]\w*", ""); // a member may share its name with a type
            code = Regex.Replace(code, @"(?<=[{,]\s*)[A-Z]\w*(?=\s*=[^=>])", ""); // so may a member set in an initialiser
            code = Regex.Replace(code, @"(?<=[(,]\s*)[A-Z]\w*(?=:[^:])", ""); // and the name of a tuple element
            code = Regex.Replace(code, @"(?<!new )\b(?:Mass|Arrow)\(", "("); // shape helpers of animations, not the types of these names
            var named = Regex.Matches(code, @"\b[A-Z]\w+").Select(m => types.GetValueOrDefault(m.Value)).OfType<string[]>().Distinct();
            // two modules may use the same simple name: one of them has to be listed
            var missing = named.Where(names => !names.Any(e.Library.Contains)).Select(names => names[0]);
            Assert.True(!missing.Any(), $"{e.Title}: {string.Join(", ", missing)}");
        });
    }

    [Fact]
    public void EveryModuleHasAnExample()
    {
        var module = LibraryTypes().ToDictionary(Name, t => t.Assembly.GetName().Name!["AxiomSharp.".Length..], StringComparer.Ordinal);
        var shown = Examples.All.SelectMany(e => e.Library).Select(type => module[type]).ToHashSet(StringComparer.Ordinal);
        Assert.Empty(module.Values.Except(Modules));
        var missing = Modules.Except(NothingToShow).Where(m => !shown.Contains(m)).Order(StringComparer.Ordinal);
        // a module that got its first example leaves the list
        Assert.Equal(string.Join(" ", WithoutExample), string.Join(" ", missing));
    }

    // the kinds are what the filters offer: they have to say what the code does
    [Fact]
    public void TheKindsSayWhatTheCodeDoes()
    {
        var wrong = Examples.All.SelectMany(e => new[]
        {
            (Kind: "interactive", Does: Regex.IsMatch(e.Text, @"\b(Knob|Live|Rack|SliderResponse)\(|^plot3d\b")),
            (Kind: "sound", Does: Regex.IsMatch(e.Text, @"\b(Rack|Listen)\(")),
            (Kind: "steps", Does: Regex.IsMatch(e.Text, @"^(solve|integrate|derivative|limit|simplify|inverse|taylor)\b|\bSteps\b|TTest")),
        }.Where(k => k.Does != e.Kinds.Contains(k.Kind)).Select(k => $"{e.Title} {k.Kind} {k.Does}"));
        Assert.Equal("", string.Join("; ", wrong));
    }

    [Theory]
    [InlineData("eigenvalue", "Eigenvalues")]
    [InlineData("characteristic value", "Eigenvalues")]
    [InlineData("eigenvlaue", "Eigenvalues")]
    [InlineData("low-pass", "Low-pass with sliders")]
    [InlineData("lowpass", "Low-pass with sliders")]
    [InlineData("SVD", "Exact singular values")]
    [InlineData("singular value decomposition", "Exact singular values")]
    [InlineData("SpectrumPlot", "Spectrum of a chord")]
    [InlineData("BODE resonant", "Bode diagram")]
    public void SearchFindsWordsSynonymsAbbreviationsAndTypingErrors(string query, string title)
        => Assert.Contains(title, new ExampleSearch(query).Rank(Examples.All).Take(12).Select(e => e.Title));

    [Fact]
    public void SearchRanksMarksAndSuggests()
    {
        Assert.Contains("eigenvalue", new ExampleSearch("eigenvalue").Rank(Examples.All)[0].Title, StringComparison.OrdinalIgnoreCase);
        // the broader word of a synonym is found too, behind the word itself
        var lowPass = new ExampleSearch("low-pass").Rank(Examples.All).Select(e => e.Title).ToList();
        Assert.True(lowPass.IndexOf("Filter types compared") >= 0);
        Assert.True(lowPass.IndexOf("Low-pass with sliders") < lowPass.IndexOf("Sum over the roots of a quintic") || !lowPass.Contains("Sum over the roots of a quintic"));

        Assert.Equal([new TextPart("Irrational ", false), new TextPart("eigenvalues", true)], new ExampleSearch("eigenvalue").Mark("Irrational eigenvalues"));

        var nothing = new ExampleSearch("quantumfoam gravity");
        Assert.Empty(nothing.Rank(Examples.All));
        Assert.Contains("physics/quantum", nothing.Nearest().Select(t => t.Path));
    }

    [Theory]
    [InlineData("#examples")]
    [InlineData("#examples/mathematics")]
    [InlineData("#examples/mathematics/calculus?q=series%20%26%20sums&kind=steps&level=advanced")]
    [InlineData("#examples/signals/filters/low-pass-with-sliders")]
    public void AddressesReadBackAsWritten(string fragment) => Assert.Equal(fragment, ExampleRoute.Parse(fragment)!.ToFragment());

    [Fact]
    public void SharedLinksAreNotAddressesOfTheCatalogue()
        => Assert.Null(ExampleRoute.Parse("#" + ShareLink.ToFragment(new ShareState("nb", "", ["1 + 1"], null))));

    [Fact]
    public void RelatedExamplesAndQuestions()
    {
        var related = ExampleIndex.Related(Examples.All.Single(e => e.Title == "Eigenvalues"));
        Assert.Equal(4, related.Count);
        Assert.DoesNotContain(related, e => e.Title == "Eigenvalues");
        Assert.All(ExampleIndex.Questions.SelectMany(a => a.Questions), q => Assert.Null(new QueryEngine().Run(q).Error));
    }
}
