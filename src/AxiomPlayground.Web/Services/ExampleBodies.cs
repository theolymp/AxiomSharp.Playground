using AxiomPlayground.Engine;

namespace AxiomPlayground.Web.Services;

/// <summary>Fetches the code of examples when it is wanted: one file per topic, each once.</summary>
public sealed class ExampleBodies(HttpClient http)
{
    private readonly Dictionary<string, Task> _topics = [];

    public Task EnsureAsync(IEnumerable<string> topics) => Task.WhenAll(topics.Distinct().Select(Load).ToList());

    public Task EnsureAsync(Example example) => Load(example.Topic);

    public Task EnsureAllAsync() => EnsureAsync(Examples.Topics.Select(t => t.Path));

    private Task Load(string topic)
    {
        if (_topics.TryGetValue(topic, out var task) && !task.IsFaulted) return task;
        return _topics[topic] = Fetch(topic);
    }

    private async Task Fetch(string topic) => Examples.Provide(await http.GetStringAsync(Address.Of($"examples/{topic}.md")));
}
