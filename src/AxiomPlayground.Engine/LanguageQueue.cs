namespace AxiomPlayground.Engine;

/// <summary>
/// Order of the language requests of a page: at most one is in flight, and of each kind only the newest one waits; a
/// request that a newer one replaced is answered with null without being sent.
/// </summary>
public sealed class LanguageQueue
{
    private sealed record Waiting(Func<Task<string?>> Send, TaskCompletionSource<string?> Done);

    private readonly Dictionary<string, Waiting> _waiting = new(StringComparer.Ordinal);
    private bool _sending;

    public Task<string?> RunAsync(string kind, Func<Task<string?>> send)
    {
        if (_waiting.Remove(kind, out var replaced)) replaced.Done.SetResult(null);
        var done = new TaskCompletionSource<string?>();
        _waiting[kind] = new Waiting(send, done);
        if (!_sending) _ = DrainAsync();
        return done.Task;
    }

    private async Task DrainAsync()
    {
        _sending = true;
        while (_waiting.Count > 0)
        {
            var (kind, next) = _waiting.First();
            _waiting.Remove(kind);
            try { next.Done.SetResult(await next.Send()); }
            // a request the engine could not answer (Stop, crash) shows nothing
            catch (Exception) { next.Done.SetResult(null); }
        }
        _sending = false;
    }
}
