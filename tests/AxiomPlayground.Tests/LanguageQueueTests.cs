using System.Text.Json;
using AxiomPlayground.Engine;
using Xunit;

namespace AxiomPlayground.Tests;

public class LanguageQueueTests
{
    [Fact]
    public async Task Only_one_request_is_in_flight_and_the_newest_of_a_kind_waits()
    {
        var queue = new LanguageQueue();
        var first = new TaskCompletionSource<string?>();
        var sent = new List<string>();
        Func<Task<string?>> Send(string name, Task<string?> answer) => () => { sent.Add(name); return answer; };

        var a = queue.RunAsync("complete", Send("a", first.Task));
        var b = queue.RunAsync("complete", Send("b", Task.FromResult<string?>("b")));
        var c = queue.RunAsync("complete", Send("c", Task.FromResult<string?>("c")));

        Assert.Equal(["a"], sent);
        Assert.Null(await b); // replaced by c before it was sent
        first.SetResult("a");
        Assert.Equal("a", await a);
        Assert.Equal("c", await c);
        Assert.Equal(["a", "c"], sent);
    }

    [Fact]
    public async Task A_request_the_engine_cannot_answer_gives_null_and_the_queue_goes_on()
    {
        var queue = new LanguageQueue();

        Assert.Null(await queue.RunAsync("info", () => Task.FromException<string?>(new InvalidOperationException("Stopped."))));
        Assert.Equal("ok", await queue.RunAsync("info", () => Task.FromResult<string?>("ok")));
    }

    [Fact]
    public async Task The_protocol_answers_language_requests_with_the_variables_of_the_cells_above()
    {
        var session = new PlaygroundSession();
        var cell = await session.RunCellAsync("1", "var radius = 2;", ["1", "2"]);
        Assert.True(cell.Succeeded && cell.Values.ContainsKey("radius"), string.Join(" ", cell.Errors) + " values: " + string.Join(",", cell.Values.Keys));

        var completion = await Ask(session, new WorkerRequest("complete", "2", "rad", ["1", "2"], Position: 3));
        var info = await Ask(session, new WorkerRequest("info", "2", "Sin(x)", ["1", "2"], Position: 1));
        var doc = await Ask(session, new WorkerRequest("doc", Input: "M:No.Such"));

        Assert.Contains(completion.Completion!.Items, i => i.Label == "radius");
        Assert.Equal("Sin", info.Info!.Name);
        Assert.Null(doc.Doc);
    }

    private static string Json(WorkerRequest request) => JsonSerializer.Serialize(request, PlaygroundProtocol.Json);

    private static async Task<AssistDto> Ask(PlaygroundSession session, WorkerRequest request)
    {
        var reply = JsonSerializer.Deserialize<WorkerReply>(
            await PlaygroundProtocol.HandleAsync(session, Json(request)), PlaygroundProtocol.Json)!;
        Assert.Null(reply.Error);
        return reply.Assist!;
    }
}
