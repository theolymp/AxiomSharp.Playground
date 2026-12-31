using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.RegularExpressions;
using AxiomPlayground.Engine;
using Xunit;
using Xunit.Abstractions;

namespace AxiomPlayground.Tests;

/// <summary>
/// Every example is run and shows what its <c>expect</c> line says: a result kind (<c>math</c>, <c>text</c>, <c>plot</c>,
/// <c>panel</c>, <c>console</c>) and a part of it in quotes. Formula questions run in parallel; notebook cells cannot,
/// because a run takes over the console of the process.
/// </summary>
public class ExampleRunTests(ITestOutputHelper output)
{
    // an unnamed variable is shown as #n: in a text, a formula (\#n), the label of a picture or the symbol table;
    // hex colours and the delays of Verilog are not that
    private static readonly Regex Unnamed = new(@"(?<![&\w])(?<!assign )#(?!\d{6})\d", RegexOptions.Compiled);

    private static IEnumerable<string> Shown(CellResult cell)
    {
        var output = cell.Picture?.Panel?.Output;
        return new[] { cell.Latex, cell.Text, cell.Console, Words(cell.Picture?.Svg), output?.Latex, output?.Text, output?.Console, Words(output?.Picture?.Svg) }
            .Concat(cell.Symbols.SelectMany(s => new[] { s.Name, s.Text, s.Latex }))
            .Concat(cell.Steps.SelectMany(s => new[] { s.Description, s.Latex }))
            .OfType<string>();
    }

    private static IEnumerable<(string Kind, string Value)> Results(Example e)
    {
        if (e.Mode == "ask")
        {
            var answer = new QueryEngine().Run(e.Text);
            Assert.True(answer.Error is null, $"{e.Title}: {answer.Error}");
            foreach (var pod in answer.Pods)
            {
                if (pod.Kind == PodKind.Plot) yield return ("plot", Words(pod.Svg));
                else yield return (pod.Kind == PodKind.Text ? "text" : "math", $"{pod.Latex} {pod.Text}");
            }
            yield break;
        }
        var every = new List<CellResult>();
        var cell = ExampleRun.InSession(e, every).Result;
        foreach (var shown in every.SelectMany(Shown).Where(s => Unnamed.IsMatch(s))) yield return ("unnamed", shown);
        if (cell.Latex is { Length: > 0 }) yield return ("math", cell.Latex);
        if (cell.Text is { Length: > 0 }) yield return ("text", cell.Text);
        if (cell.Console is { Length: > 0 }) yield return ("console", cell.Console);
        if (cell.Picture?.Svg is { Length: > 0 } svg) yield return ("plot", Words(svg));
        if (cell.Picture?.Panel is { } panel) yield return ("panel", string.Join(", ", panel.Controls.Select(c => c.Name)));
    }

    // what a picture says: its title, legend, labels and numbers
    private static string Words(string? svg) =>
        string.Join(" | ", Regex.Matches(svg ?? "", "<text[^>]*>([^<]+)</text>").Select(m => m.Groups[1].Value).Distinct());

    [Fact]
    public void EveryExampleShowsWhatItExpects()
    {
        var clock = Stopwatch.StartNew();
        var failures = new ConcurrentBag<string>();
        var actual = new ConcurrentDictionary<string, List<(string, string)>>();
        void Check(Example e)
        {
            try
            {
                var results = actual[e.Title] = Results(e).ToList();
                foreach (var (_, value) in results.Where(r => r.Item1 == "unnamed" || (e.Mode == "ask" && Unnamed.IsMatch(r.Item2))))
                    failures.Add($"{e.Title}: shows an unnamed variable: {value}");
                var expect = Regex.Match(e.Expect ?? "", "^(\\w+) \"(.*)\"$");
                if (!expect.Success) failures.Add($"{e.Title}: no expect line");
                else if (!results.Any(r => r.Item1 == expect.Groups[1].Value && r.Item2.ReplaceLineEndings(" ").Contains(expect.Groups[2].Value, StringComparison.Ordinal)))
                    failures.Add($"{e.Title}: expected {e.Expect}, got {string.Join("; ", results.Select(r => $"{r.Item1} {r.Item2}"))}");
            }
            catch (Exception error) { failures.Add($"{e.Title}: {error.Message}"); }
        }
        Parallel.ForEach(Examples.All.Where(e => e.Mode == "ask"), Check);
        foreach (var e in Examples.All.Where(e => e.Mode == "nb")) Check(e);
        output.WriteLine($"{Examples.All.Count} examples in {clock.Elapsed.TotalSeconds:F1} s");
        if (Environment.GetEnvironmentVariable("WRITE_RESULTS") is { } file)
            File.WriteAllText(file, System.Text.Json.JsonSerializer.Serialize(actual.ToDictionary(p => p.Key, p => p.Value.Select(r => new[] { r.Item1, r.Item2 }))));
        Assert.True(failures.IsEmpty, string.Join("\n", failures.Order(StringComparer.Ordinal).Take(20)));
    }
}
