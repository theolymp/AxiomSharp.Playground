using System.Collections.Concurrent;

namespace AxiomPlayground.Engine;

/// <summary>An area of the catalogue and its topics in the order shown.</summary>
public sealed record ExampleArea(string Slug, string Name, IReadOnlyList<ExampleTopic> Topics)
{
    public IEnumerable<Example> Examples => Topics.SelectMany(t => t.Examples);
}

/// <summary>
/// The examples of the playground. They live as text files <c>examples/area/topic.md</c> of the web page (format:
/// <see cref="ExampleFile"/>). The engine holds the index of their heads; whoever needs code provides the files.
/// </summary>
public static class Examples
{
    private static readonly ConcurrentDictionary<string, string> BodiesByTitle = new(StringComparer.Ordinal);

    private static readonly (string Slug, string Name)[] AreaNames =
    [
        ("mathematics", "Mathematics"), ("signals", "Signals and sound"), ("electronics", "Electronics"), ("control", "Control"),
        ("physics", "Physics"), ("chemistry", "Chemistry"), ("biology", "Biology"), ("earth", "Earth"), ("finance", "Finance"), ("data", "Data and chance"), ("computer-science", "Computer science"), ("geometry", "Geometry"),
    ];

    public static IReadOnlyList<ExampleTopic> Topics { get; } = ExampleFile.ParseIndex(ReadIndex());

    public static IReadOnlyList<ExampleArea> Areas { get; } =
        AreaNames.Select(a => new ExampleArea(a.Slug, a.Name, Topics.Where(t => t.Area == a.Slug).ToList())).ToList();

    public static IReadOnlyList<Example> All { get; } = Topics.SelectMany(t => t.Examples).ToList();

    /// <summary>Makes the code of the examples of one topic file available.</summary>
    public static void Provide(string topicFile)
    {
        foreach (var (title, code) in ExampleFile.Bodies(topicFile)) BodiesByTitle[title] = code;
    }

    internal static string? Body(string title) => BodiesByTitle.GetValueOrDefault(title);

    private static string ReadIndex()
    {
        using var stream = typeof(Examples).Assembly.GetManifestResourceStream("examples.index")
            ?? throw new InvalidOperationException("The index of the examples is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
