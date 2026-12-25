using AxiomPlayground.Engine;
using Xunit;

namespace AxiomPlayground.Tests;

public class WarmUpTests
{
    [Fact]
    public void Steps_run_and_end()
    {
        int step = 0;
        while (WarmUp.Run(step)) step++;
        Assert.Equal(5, step);
        Assert.False(WarmUp.Run(-1));
    }

    [Fact]
    public async Task A_session_sees_nothing_of_the_warm_up()
    {
        for (int step = 0; WarmUp.Run(step); step++) { }
        var session = new PlaygroundSession();
        var result = await session.RunCellAsync("a", "f", ["a"]);
        Assert.False(result.Succeeded); // the f of the warm-up cell is not inherited
    }
}
