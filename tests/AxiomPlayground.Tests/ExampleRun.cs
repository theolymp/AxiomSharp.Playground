using Xunit;
using AxiomPlayground.Engine;

namespace AxiomPlayground.Tests;

/// <summary>Runs a notebook example the way the page does: an example with a file gets its file cell, with the real file.</summary>
public static class ExampleRun
{
    public static string Sounds { get; } = Find();

    private static string Find()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var sounds = Path.Combine(directory.FullName, "src", "AxiomPlayground.Web", "wwwroot", "sounds");
            if (Directory.Exists(sounds)) return sounds;
        }
        throw new DirectoryNotFoundException("The supplied sounds were not found.");
    }

    public static CellResult Of(Example example) => InSession(example).Result;

    /// <summary>The session too, for controls that move afterwards; the id of the code cell is <c>code</c>.</summary>
    public static (PlaygroundSession Session, CellResult Result) InSession(Example example)
    {
        var session = new PlaygroundSession();
        string[] order = ["code"];
        if (example.File is { } key)
        {
            var sample = SampleSound.Find(key)!;
            order = ["file", "code"];
            if (sample.File is { } file) Assert.Null(session.OpenFile("file", file, File.ReadAllBytes(Path.Combine(Sounds, file))).Error);
            Assert.Empty(session.RunCellAsync("file", new FileCell(false, key, true, key).ToString(), order).Result.Errors);
        }
        return (session, session.RunCellAsync("code", example.Text, order).Result);
    }
}
