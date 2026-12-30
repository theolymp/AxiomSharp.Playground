namespace AxiomPlayground.Engine;

/// <summary>How much an example asks of its reader.</summary>
public enum ExampleLevel
{
    First,
    Further,
    Advanced,
}

/// <summary>
/// One entry of the examples catalogue. Its head (everything but the code) is in the index that is loaded with the page;
/// the code comes from the file of its topic, see <see cref="Examples.Provide"/>.
/// </summary>
/// <param name="Mode"><c>ask</c> loads the text into the formula line, <c>nb</c> adds it as a notebook cell.</param>
/// <param name="Topic">Area and topic as in the address and the file name, for example <c>mathematics/calculus</c>.</param>
/// <param name="Kinds">What it is like: see <see cref="ExampleIndex.KindNames"/>.</param>
/// <param name="Subjects">Words to find it by.</param>
/// <param name="Library">The library types its code names, without the leading <c>AxiomSharp.</c>.</param>
/// <param name="Expect">A result kind and a key value that a run of the example shows; the tests check it.</param>
public sealed record Example(
    string Title, string Description, string Mode, string Topic, ExampleLevel Level, IReadOnlyList<string> Kinds,
    IReadOnlyList<string> Subjects, IReadOnlyList<string> Library, string? File, string? Expect)
{
    /// <summary>The line that separates the cells of an example with several of them.</summary>
    public const string NextCell = "// --- next cell ---";

    /// <summary>The code; only available after the file of its topic was provided.</summary>
    public string Text => Examples.Body(Title) ?? throw new InvalidOperationException($"The code of '{Title}' is not loaded.");

    public bool Loaded => Examples.Body(Title) is not null;

    public IReadOnlyList<string> Cells => Text.Split("\n" + NextCell + "\n");

    /// <summary>The part of the address after the topic.</summary>
    public string Slug => ExampleIndex.Slug(Title);
}
