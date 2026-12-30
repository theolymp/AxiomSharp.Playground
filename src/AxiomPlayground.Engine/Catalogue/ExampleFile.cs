using System.Text;

namespace AxiomPlayground.Engine;

/// <summary>A topic: its heading, one sentence and its examples in the order shown.</summary>
public sealed record ExampleTopic(string Path, string Name, string Sentence, IReadOnlyList<Example> Examples)
{
    public string Area => Path[..Path.IndexOf('/')];
}

/// <summary>
/// The text format of the examples. A topic file starts with <c># Name</c> and a sentence; every example is
/// <c>## Title</c>, a sentence, lines <c>key: value</c> (level, kinds, tags, library, file, expect) and the code in a
/// fence <c>ask</c> or <c>csharp</c>. The index is all heads in one file, each topic behind a line <c>@ area/topic</c>,
/// with <c>mode:</c> in place of the fences.
/// </summary>
public static class ExampleFile
{
    private const string Fence = "```";

    /// <summary>The head lines and the code of every example of a file.</summary>
    private static IEnumerable<(string Topic, string Name, string Sentence, List<string> Head, string? Code)> Entries(string text, string path)
    {
        var lines = text.ReplaceLineEndings("\n").Split('\n');
        string name = "", sentence = "";
        List<string>? head = null;
        string? code = null;
        for (int i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            if (line.StartsWith(Fence, StringComparison.Ordinal))
            {
                if (head is null) throw new FormatException($"{path}, line {i + 1}: code before the first example.");
                int end = Array.IndexOf(lines, Fence, i + 1);
                if (end < 0) throw new FormatException($"{path}, line {i + 1}: the code is not closed.");
                head.Add("mode: " + (line[Fence.Length..] == "ask" ? "ask" : "nb"));
                code = string.Join('\n', lines[(i + 1)..end]);
                i = end;
                continue;
            }
            if (line.StartsWith("@ ", StringComparison.Ordinal) || line.StartsWith("# ", StringComparison.Ordinal) || line.StartsWith("## ", StringComparison.Ordinal))
            {
                if (head is not null) yield return (path, name, sentence, head, code);
                (head, code) = (null, null);
                if (line[0] == '@') path = line[2..];
                else if (line[1] == ' ')
                {
                    name = line[2..];
                    sentence = lines[++i];
                }
                else head = [line[3..]];
                continue;
            }
            if (line.Length > 0) head?.Add(line);
        }
        if (head is not null) yield return (path, name, sentence, head, code);
    }

    /// <summary>The topics of an index.</summary>
    public static IReadOnlyList<ExampleTopic> ParseIndex(string index) => Entries(index, "")
        .GroupBy(e => (e.Topic, e.Name, e.Sentence))
        .Select(g => new ExampleTopic(g.Key.Topic, g.Key.Name, g.Key.Sentence, g.Select(e => Parse(e.Topic, e.Head)).ToList()))
        .ToList();

    /// <summary>The code of every example of a topic file, by title.</summary>
    public static IEnumerable<KeyValuePair<string, string>> Bodies(string topicFile) =>
        Entries(topicFile, "").Select(e => KeyValuePair.Create(e.Head[0],
            e.Code ?? throw new FormatException($"'{e.Head[0]}' has no code.")));

    /// <summary>The index of topic files, given with their <c>area/topic</c> path in the order shown.</summary>
    public static string Index(IEnumerable<(string Path, string Text)> files)
    {
        var index = new StringBuilder();
        foreach (var (path, text) in files)
        {
            index.Append("@ ").Append(path).Append('\n');
            string? topic = null;
            foreach (var e in Entries(text, path))
            {
                if (topic is null) index.Append("# ").Append(topic = e.Name).Append('\n').Append(e.Sentence).Append('\n');
                index.Append("## ").Append(string.Join('\n', e.Head)).Append('\n');
            }
        }
        return index.ToString();
    }

    private static Example Parse(string topic, List<string> head)
    {
        var values = head.Skip(2).Select(line => line.Split(':', 2)).ToDictionary(p => p[0], p => p[1].Trim(), StringComparer.Ordinal);
        string Value(string key) => values.GetValueOrDefault(key, "");
        IReadOnlyList<string> List(string key, char separator) => Value(key).Split(separator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return new Example(head[0], head[1], values["mode"], topic, Enum.Parse<ExampleLevel>(values["level"], ignoreCase: true),
            List("kinds", ' '), List("tags", ','), List("library", ','), values.GetValueOrDefault("file"), values.GetValueOrDefault("expect"));
    }
}
