using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AxiomPlayground.Engine;

/// <summary>A part of a text, marked when the search matched it.</summary>
public sealed record TextPart(string Text, bool Marked);

/// <summary>
/// Search over titles, sentences, subject words, topics, library names and code. Every word of the query (or group of
/// words with a synonym) has to be found; synonyms and abbreviations count for less than the words themselves, and a
/// word of five letters or more may have one typing error.
/// </summary>
public sealed class ExampleSearch
{
    // words that mean the same here; an entry is also reached by the broader word after the bar
    private static readonly string[] SynonymLines =
    [
        "eigenvalue,eigenvalues,characteristic value,characteristic root", "low-pass,lowpass,low pass|filter",
        "high-pass,highpass,high pass|filter", "band-pass,bandpass,band pass|filter", "equaliser,equalizer",
        "fourier,spectrum,frequency content", "derivative,differentiate,differentiation", "integral,integrate,antiderivative",
        "equation,solve", "factorise,factorize,factorisation,factorization", "simplify,rewrite", "graph,network",
        "plot,draw,chart,picture", "root,roots,zero,zeros", "ode,differential equation,differential equations",
        "pde,partial differential equation", "noise,hiss", "volume,loudness,level", "distortion,clipping,overdrive",
        "echo,delay", "probability,chance,odds", "average,mean", "matrix,matrices", "series,sum,summation", "prime,number theory",
        "truth table,boolean,karnaugh", "compression,huffman", "pid,controller,feedback", "sound,audio",
    ];

    private static readonly (string[] Words, string[] Broader)[] Synonyms = [.. SynonymLines.Select(line =>
    {
        var halves = line.Split('|');
        return (halves[0].Split(','), halves.Length > 1 ? halves[1].Split(',') : []);
    }), .. Abbreviations()];

    private static IEnumerable<(string[], string[])> Abbreviations()
    {
        using var stream = typeof(ExampleSearch).Assembly.GetManifestResourceStream("abbreviations.json");
        if (stream is null) yield break;
        using var json = JsonDocument.Parse(stream);
        foreach (var entry in json.RootElement.EnumerateObject())
            yield return ([Normalize(entry.Name), Normalize(entry.Value.GetString()!)], []);
    }

    /// <summary>One word or phrase the query asks for, with what also counts for it.</summary>
    private sealed record Term(string Text, IReadOnlyList<(string Word, double Weight)> Alternatives);

    private readonly List<Term> _terms;

    public ExampleSearch(string query)
    {
        var words = Normalize(query).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        _terms = [];
        for (int at = 0; at < words.Length;)
        {
            // the longest run of words that has synonyms is one term
            int length = words.Length - at;
            while (length > 1 && !Synonyms.Any(s => s.Words.Contains(string.Join(' ', words, at, length)))) length--;
            var text = string.Join(' ', words, at, length);
            var alternatives = new List<(string, double)> { (text, 1) };
            var singular = text.Length > 3 && text[^1] == 's' ? text[..^1] : text;
            if (singular != text) alternatives.Add((singular, 1));
            foreach (var (group, broader) in Synonyms.Where(s => s.Words.Contains(text) || s.Words.Contains(singular)))
            {
                alternatives.AddRange(group.Where(w => w != text && w != singular).Select(w => (w, 0.7)));
                alternatives.AddRange(broader.Select(w => (w, 0.3)));
            }
            _terms.Add(new(text, alternatives));
            at += length;
        }
    }

    public bool Empty => _terms.Count == 0;

    private static string Normalize(string text) => Regex.Replace(text.ToLowerInvariant(), @"[^\p{L}\p{Nd}#+\-]+", " ").Trim();

    private static IEnumerable<(string Text, double Weight)> Fields(Example e)
    {
        var topic = ExampleIndex.TopicOf(e);
        yield return (e.Title, 10);
        yield return (string.Join(", ", e.Subjects), 5);
        yield return (string.Join(", ", e.Library.Select(ExampleIndex.TypeName)), 4);
        yield return (e.Description, 3);
        yield return ($"{topic.Name}, {string.Join(", ", e.Kinds)}", 2);
        if (e.Loaded) yield return (e.Text, 1);
    }

    // short words and abbreviations have to start a word, longer ones may stand inside one
    private static bool Occurs(string field, string word)
    {
        for (int at = field.IndexOf(word, StringComparison.Ordinal); at >= 0; at = field.IndexOf(word, at + 1, StringComparison.Ordinal))
        {
            bool start = at == 0 || !char.IsLetterOrDigit(field[at - 1]);
            bool end = at + word.Length == field.Length || !char.IsLetterOrDigit(field[at + word.Length]);
            if (word.Length > 4 || start && (word.Length > 2 || end)) return true;
        }
        return false;
    }

    /// <summary>How well the example matches; 0 when a word of the query is found nowhere.</summary>
    public double Score(Example e)
    {
        if (Empty) return 1;
        var fields = Fields(e).Select(f => (Text: f.Text.ToLowerInvariant(), f.Weight)).ToList();
        double total = 0;
        foreach (var term in _terms)
        {
            double best = 0;
            foreach (var (word, weight) in term.Alternatives)
                foreach (var field in fields)
                    if (field.Weight * weight > best && Occurs(field.Text, word)) best = field.Weight * weight;
            // a typing error: compare with the words of the head
            if (best == 0 && term.Text.Length >= 5)
                best = fields.Where(f => f.Weight > 1).Where(f => Words(f.Text).Any(w => Near(term.Text, w)))
                    .Select(f => f.Weight * 0.2).DefaultIfEmpty(0).Max();
            if (best == 0) return 0;
            total += best;
        }
        return total;
    }

    /// <summary>The matching examples, the best first; without a query all of them in their order.</summary>
    public IReadOnlyList<Example> Rank(IEnumerable<Example> examples) =>
        examples.Select(e => (e, Score: Score(e))).Where(p => p.Score > 0).OrderByDescending(p => p.Score).Select(p => p.e).ToList();

    private static IEnumerable<string> Words(string text) => Normalize(text).Split(' ', '-');

    // one typing error, also against the word without its plural s
    private static bool Near(string typed, string word) => OneError(typed, word) || word.Length > 4 && word[^1] == 's' && OneError(typed, word[..^1]);

    // one letter missing, added, changed or two neighbours swapped
    private static bool OneError(string a, string b)
    {
        if (Math.Abs(a.Length - b.Length) > 1) return false;
        int i = 0;
        while (i < a.Length && i < b.Length && a[i] == b[i]) i++;
        if (a.Length == b.Length)
            return i == a.Length || a[(i + 1)..] == b[(i + 1)..]
                || i + 1 < a.Length && a[i] == b[i + 1] && a[i + 1] == b[i] && a[(i + 2)..] == b[(i + 2)..];
        var (longer, shorter) = a.Length > b.Length ? (a, b) : (b, a);
        return longer[(i + 1)..] == shorter[i..];
    }

    /// <summary>The text cut at the matches; only whole words are marked.</summary>
    public IReadOnlyList<TextPart> Mark(string text)
    {
        var parts = new List<TextPart>();
        var plain = new StringBuilder();
        foreach (Match piece in Regex.Matches(text, @"[\p{L}\p{Nd}]+|[^\p{L}\p{Nd}]+"))
        {
            var word = piece.Value.ToLowerInvariant();
            bool hit = char.IsLetterOrDigit(word[0]) && _terms.Any(t => t.Alternatives.Any(a => a.Weight >= 0.7
                && a.Word.Split(' ', '-').Any(w => w.Length > 1 && (w.Length > 3 ? word.StartsWith(w, StringComparison.Ordinal) : word == w)))
                || t.Text.Length >= 5 && Near(t.Text, word));
            if (!hit) { plain.Append(piece.Value); continue; }
            if (plain.Length > 0) parts.Add(new(plain.ToString(), false));
            plain.Clear();
            parts.Add(new(piece.Value, true));
        }
        if (plain.Length > 0) parts.Add(new(plain.ToString(), false));
        return parts;
    }

    /// <summary>The topics whose words are most like the query, for a search that finds nothing.</summary>
    public IReadOnlyList<ExampleTopic> Nearest(int count = 3)
    {
        static HashSet<string> Trigrams(string word) => Enumerable.Range(0, word.Length).Select(i => $" {word} ".Substring(i, 3)).ToHashSet();
        // word against word, so that a topic with many examples is not nearer only because it has more text
        static double Alike(HashSet<string> a, HashSet<string> b) => 2.0 * a.Count(b.Contains) / (a.Count + b.Count);
        var wanted = Words(string.Join(' ', _terms.Select(t => t.Text))).Where(w => w.Length > 1).Select(Trigrams).ToList();
        return Examples.Topics
            .Select(t =>
            {
                var words = Words($"{t.Name} {t.Sentence} {string.Join(' ', t.Examples.SelectMany(e => e.Subjects))}").Where(w => w.Length > 1).Distinct().Select(Trigrams).ToList();
                return (t, Score: wanted.Sum(w => words.Count == 0 ? 0 : words.Max(o => Alike(w, o))));
            })
            .OrderByDescending(p => p.Score).Take(count).Select(p => p.t).ToList();
    }
}
