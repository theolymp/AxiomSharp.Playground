using System.Runtime.CompilerServices;
using AxiomPlayground.Engine;

namespace AxiomPlayground.Tests;

/// <summary>The topic files of the web page, read from the source tree and made available to every test.</summary>
public static class ExampleBodies
{
    public static string Root { get; } = Find();

    public static string Examples => Path.Combine(Root, "src", "AxiomPlayground.Web", "wwwroot", "examples");

    public static IReadOnlyList<(string Path, string Text)> Files() =>
        // from the file, not from the engine: a new "@ area/topic" line has no examples yet and the engine leaves it out
        File.ReadLines(Path.Combine(Root, "src", "AxiomPlayground.Engine", "examples.index"))
            .Where(line => line.StartsWith("@ ", StringComparison.Ordinal))
            .Select(line => (line[2..], File.ReadAllText(Path.Combine(Examples, line[2..] + ".md")))).ToList();

    [ModuleInitializer]
    internal static void Provide()
    {
        foreach (var (_, text) in Files()) AxiomPlayground.Engine.Examples.Provide(text);
    }

    private static string Find()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "AxiomPlayground.slnx"))) directory = directory.Parent;
        return directory?.FullName ?? throw new DirectoryNotFoundException("The repository was not found.");
    }
}
