using System.Text.Json;
using AxiomPlayground.Engine;
using Xunit;

namespace AxiomPlayground.Tests;

public class PlaygroundProtocolTests
{
    private static async Task<WorkerReply> Send(PlaygroundSession session, object request) =>
        JsonSerializer.Deserialize<WorkerReply>(await PlaygroundProtocol.HandleAsync(session, JsonSerializer.Serialize(request, PlaygroundProtocol.Json)), PlaygroundProtocol.Json)!;

    private static Task<WorkerReply> Cell(PlaygroundSession session, string id, string code, params string[] order) =>
        Send(session, new WorkerRequest("cell", id, code, order.Length == 0 ? [id] : order));

    [Fact]
    public async Task A_cell_reply_survives_the_json_round_trip()
    {
        // 1 + 2 is 3 in the cell value and in the plain text; the reply carries no live objects
        var reply = await Cell(new PlaygroundSession(), "c1", "1 + 2");
        Assert.Equal("cell", reply.Op);
        Assert.Equal("c1", reply.Id);
        Assert.Null(reply.Error);
        Assert.NotNull(reply.Cell);
        Assert.Equal("3", reply.Cell!.Text);
        Assert.Empty(reply.Cell.Errors);
    }

    [Fact]
    public async Task A_failing_cell_reports_its_compiler_errors_as_data()
    {
        var reply = await Cell(new PlaygroundSession(), "bad", "int x = \"text\";");
        Assert.NotEmpty(reply.Cell!.Errors);
        Assert.Contains(reply.Cell.Errors, e => e.Contains("CS0029", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_formula_query_uses_the_symbols_of_the_cells_above()
    {
        // the cell defines the expression f; the formula line differentiates it by name
        var session = new PlaygroundSession();
        await Cell(session, "a", "var f = x * x * Expression.Sin(x);\nf");
        var reply = await Send(session, new WorkerRequest("query", Input: "derivative of f"));
        Assert.NotNull(reply.Query);
        Assert.Null(reply.Query!.Error);
        Assert.False(string.IsNullOrEmpty(reply.Query.Kind));
        Assert.Contains(reply.Query.Pods, p => p.Title.Contains("Notebook symbols", StringComparison.Ordinal));
    }

    [Fact]
    public async Task An_unknown_operation_gets_an_error_reply()
    {
        var reply = await Send(new PlaygroundSession(), new WorkerRequest("explode"));
        Assert.Equal("Unknown operation: explode", reply.Error);
    }

    [Fact]
    public async Task Malformed_JSON_gets_an_error_reply_instead_of_an_exception()
    {
        var json = await PlaygroundProtocol.HandleAsync(new PlaygroundSession(), "{ not json");
        var reply = JsonSerializer.Deserialize<WorkerReply>(json, PlaygroundProtocol.Json)!;
        Assert.Equal("error", reply.Op);
        Assert.NotNull(reply.Error);
    }

    [Fact]
    public async Task A_cell_without_id_is_refused()
    {
        var reply = await Send(new PlaygroundSession(), new WorkerRequest("cell", Code: "1"));
        Assert.Equal("A cell needs an id.", reply.Error);
    }

    [Fact]
    public async Task Replay_on_a_fresh_session_rebuilds_the_values_of_the_successful_cells()
    {
        // the first session runs the notebook, a restart loses everything, the page replays the ledger in order
        var order = new[] { "one", "broken", "two" };
        var ledger = new CellLedger();
        var before = new PlaygroundSession();
        foreach (var (id, code) in new[] { ("one", "var k = 2;\nk"), ("broken", "throw new System.Exception(\"no\");"), ("two", "k * 10") })
        {
            var reply = await Cell(before, id, code, order);
            ledger.Record(id, code, reply.Cell!.Errors.Count == 0);
        }

        var after = new PlaygroundSession();
        var replayed = new List<string>();
        foreach (var (id, code) in ledger.ReplayPlan(order))
        {
            replayed.Add(id);
            await Cell(after, id, code, order);
        }

        Assert.Equal(["one", "two"], replayed);
        var value = await Cell(after, "two", "k * 10", order);
        Assert.Equal("20", value.Cell!.Text);
    }
}

public class CellLedgerTests
{
    [Fact]
    public void Only_cells_whose_last_run_succeeded_are_replayed_in_notebook_order()
    {
        var ledger = new CellLedger();
        ledger.Record("b", "2", true);
        ledger.Record("a", "1", true);
        ledger.Record("c", "3", false);
        Assert.Equal([("a", "1"), ("b", "2")], ledger.ReplayPlan(["a", "b", "c"]));
    }

    [Fact]
    public void A_later_failed_run_drops_the_cell_from_the_replay()
    {
        var ledger = new CellLedger();
        ledger.Record("a", "1", true);
        ledger.Record("a", "1 +", false);
        Assert.Empty(ledger.ReplayPlan(["a"]));
    }

    [Fact]
    public void The_replay_uses_the_source_of_the_last_successful_run()
    {
        var ledger = new CellLedger();
        ledger.Record("a", "old", true);
        ledger.Record("a", "new", true);
        Assert.Equal([("a", "new")], ledger.ReplayPlan(["a"]));
    }

    [Fact]
    public void Forgotten_and_unknown_cells_are_not_replayed()
    {
        var ledger = new CellLedger();
        ledger.Record("a", "1", true);
        ledger.Forget("a");
        Assert.Empty(ledger.ReplayPlan(["a", "never-run"]));
    }
}
