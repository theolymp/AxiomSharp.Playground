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
    public static (PlaygroundSession Session, CellResult Result) InSession(Example example, ICollection<CellResult>? every = null)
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
        // the cells of an example run one after the other; the last one is "code"
        var cells = example.Cells;
        var ids = order.Take(order.Length - 1).Concat(Enumerable.Range(1, cells.Count - 1).Select(i => "cell" + i)).Append("code").ToArray();
        CellResult result = null!;
        for (int i = 0; i < cells.Count; i++)
        {
            result = session.RunCellAsync(ids[ids.Length - cells.Count + i], cells[i], ids).Result;
            every?.Add(result);
            Assert.True(result.Succeeded, $"{example.Title}, cell {i + 1}: {string.Join("; ", result.Errors)}");
            Assert.Null(result.Picture?.Panel?.Output.Error);
        }
        return (session, result);
    }
}
