namespace AxiomPlayground.Engine;

/// <summary>One thing the command search can do: <see cref="Kind"/> says of what sort it is, <see cref="Key"/> which one.</summary>
public sealed record SearchEntry(string Kind, string Key, string Title, string Description, string Words = "");

/// <summary>Finds examples, functions and actions by words, in one list.</summary>
public static class CommandSearch
{
    /// <summary>The examples, the keywords of the formula line and its functions, from the lists the pages already show.</summary>
    public static IReadOnlyList<SearchEntry> Library { get; } =
    [
        .. Examples.All.Select(e => new SearchEntry("Example", e.Title, e.Title, e.Description, ExampleIndex.TopicOf(e).Name + " " + string.Join(" ", e.Subjects))),
        .. CommandCatalog.All.Select(c => new SearchEntry("Ask", c.Example, c.Syntax, c.Description, c.Name + " " + string.Join(" ", c.Keywords))),
        .. CommandCatalog.Functions.Select(f => new SearchEntry("Function", f.Example, f.Signature, f.Description, f.Name)),
    ];

    /// <summary>
    /// The entries that contain every word of <paramref name="query"/>, those with the words in their title first, at the
    /// start of a word before inside one. Without a query the first entries as they are.
    /// </summary>
    public static IReadOnlyList<SearchEntry> Find(IEnumerable<SearchEntry> entries, string query, int count = 12)
    {
        var words = (query ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return [.. entries.Select(e => (Entry: e, Score: Score(e, words))).Where(m => m.Score >= 0).OrderByDescending(m => m.Score).Take(count).Select(m => m.Entry)];
    }

    private static int Score(SearchEntry entry, string[] words)
    {
        int score = 0;
        foreach (var word in words)
        {
            int at = entry.Title.IndexOf(word, StringComparison.OrdinalIgnoreCase);
            if (at >= 0) score += at == 0 || !char.IsLetterOrDigit(entry.Title[at - 1]) ? 4 : 3;
            else if (entry.Words.Contains(word, StringComparison.OrdinalIgnoreCase)) score += 2;
            else if (entry.Description.Contains(word, StringComparison.OrdinalIgnoreCase)) score += 1;
            else return -1;
        }
        return score;
    }
}
