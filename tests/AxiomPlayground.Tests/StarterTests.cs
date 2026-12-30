using AxiomPlayground.Engine;
using Xunit;

namespace AxiomPlayground.Tests;

public class StarterTests
{
    [Fact]
    public void Every_starter_cell_runs()
    {
        var runner = new NotebookRunner();
        var results = new List<CellResult>();
        foreach (var cell in Starter.Cells)
        {
            results.Add(runner.Run(cell, results));
            Assert.True(results[^1].Succeeded, $"{cell}: {string.Join(" ", results[^1].Errors)}");
        }
        Assert.Equal(Precision.Exact, results[0].Precision);
        Assert.NotEmpty(NumberScrub.At(Starter.Cells[1], Starter.Cells[1].IndexOf("3 *", StringComparison.Ordinal)) is { } n ? n.ToString()! : "");
    }
}
