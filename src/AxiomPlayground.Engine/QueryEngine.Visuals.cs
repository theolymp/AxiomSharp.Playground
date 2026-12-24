using System.Globalization;
using System.Text.RegularExpressions;
using AxiomSharp.Control;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.GraphTheory;
using AxiomSharp.Logic;

namespace AxiomPlayground.Engine;

public sealed partial class QueryEngine
{
    private static Regex Tail(string pattern) => new(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private static readonly Regex RangeTail = Tail(@"\s+from\s+(.+?)\s+to\s+(.+)$");
    private static readonly Regex UntilTail = Tail(@"\s+(?:to|until)\s+(?:t\s*=\s*)?([^=]+)$");
    private static readonly Regex ThroughTail = Tail(@"\s+(?:through|starting\s+at|at)\s+(\(.*\))$");
    private static readonly Regex VarsTail = Tail(@"\s+(?:vars?|variables)\s+([\p{L}\p{N}_]+(?:\s*,\s*[\p{L}\p{N}_]+)*)$");
    private static readonly Regex DontCareTail = Tail(@"\s+(?:don'?t\s*cares?|dc)\s+([\d\s,]+)$");
    private static readonly Regex MintermList = Tail(@"^(?:m\s*)?\(?\s*(\d+(?:\s*,\s*\d+)*)\s*\)?$");

    private double Number(string text)
    {
        var e = _parser.Parse(text.Trim());
        double d = e.GetVariables().IsEmpty ? e.EvaluateDouble() : double.NaN;
        return double.IsFinite(d) ? d : throw new InputException($"'{text.Trim()}' is not a number.");
    }

    private (double Lower, double Upper)? TakeRange(ref string body)
    {
        if (RangeTail.Match(body) is not { Success: true } m) return null;
        var range = (Number(m.Groups[1].Value), Number(m.Groups[2].Value));
        body = body[..m.Index];
        return range;
    }

    private static List<string> Items(string text)
    {
        var items = new List<string>();
        int depth = 0, start = 0;
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == '(') depth++;
            else if (text[i] == ')') depth--;
            else if (text[i] == ',' && depth == 0) { items.Add(text[start..i].Trim()); start = i + 1; }
        }
        items.Add(text[start..].Trim());
        return items;
    }

    private List<(double X, double Y)>? TakePoints(ref string body)
    {
        if (ThroughTail.Match(body) is not { Success: true } m) return null;
        var points = Items(m.Groups[1].Value).Select(p =>
            p.StartsWith('(') && p.EndsWith(')') && Items(p[1..^1]) is [var x, var y]
                ? (Number(x), Number(y))
                : throw new InputException("Start points are written (x, y), for example: through (0, 1), (1, -1).")).ToList();
        if (points.Count > 40) throw new InputException("At most 40 start points.");
        body = body[..m.Index];
        return points;
    }

    private static QueryResult Drawn(string input, Intent intent, string title, Picture picture)
        => Card(input, intent, picture.Latex ?? title,
        [
            Pod.Plot(title, picture.Svg),
            .. picture.Latex is { } latex ? new[] { Pod.Math("Formula", latex) } : [],
        ]);

    private TransferFunction Transfer(string body)
    {
        var e = _parser.Parse(body);
        var names = e.GetVariables().ToList();
        if (names.Count > 1) throw new InputException("A transfer function has one variable, for example 10/(s^2 + s + 10).");
        return TransferFunction.From(e, Expression.Variable(names.FirstOrDefault() ?? "s"));
    }

    private QueryResult BodeQuery(string input, Intent intent)
    {
        var body = intent.Operands[0];
        var range = TakeRange(ref body);
        if (range is { } r && !(r.Lower > 0 && r.Upper > r.Lower)) throw new InputException("Frequencies must satisfy 0 < from < to.");
        return Drawn(input, intent, "Bode plot", Plots.Bode(Transfer(body), range?.Lower, range?.Upper));
    }

    private QueryResult StepQuery(string input, Intent intent)
    {
        var body = intent.Operands[0];
        double until = 10;
        if (TakeRange(ref body) is { } r) until = r.Upper;
        else if (UntilTail.Match(body) is { Success: true } m) { until = Number(m.Groups[1].Value); body = body[..m.Index]; }
        return Drawn(input, intent, "Step response", Plots.StepResponse(Transfer(body), until));
    }

    private QueryResult SlopeFieldQuery(string input, Intent intent)
    {
        var body = intent.Operands[0];
        var range = TakeRange(ref body);
        var points = TakePoints(ref body);
        range ??= TakeRange(ref body);
        var (lo, hi) = range ?? (-3, 3);
        return Drawn(input, intent, "Slope field", Plots.SlopeField(_parser.Parse(body), points ?? [(0, 1), (0, 0), (0, -1)], lo, hi, lo, hi));
    }

    private QueryResult PhaseQuery(string input, Intent intent)
    {
        var body = intent.Operands[0];
        var range = TakeRange(ref body);
        var points = TakePoints(ref body);
        range ??= TakeRange(ref body);
        var (lo, hi) = range ?? (-4, 4);
        var sides = Items(body.Replace(';', ','));
        if (sides.Count != 2) throw new InputException("A phase portrait needs both right-hand sides, for example: phase x' = y, y' = -sin x - y/4.");
        var rhs = sides.Select(s => _parser.Parse(Regex.Replace(s, @"^\s*[xy]\s*'\s*=", ""))).ToList();
        var (a, b) = (lo + 0.2 * (hi - lo), hi - 0.2 * (hi - lo));
        return Drawn(input, intent, "Phase portrait", Plots.Phase(rhs[0], rhs[1], points ?? [(a, a), (a, b), (b, a), (b, b)], lo, hi, lo, hi));
    }

    // the library reads symbols; the words people type are translated
    private static string Words(string text) => Regex.Replace(text, @"\b(and|or|not|xor)\b",
        m => m.Value.ToLowerInvariant() switch { "and" => "&&", "or" => "||", "not" => "!", _ => "^" }, RegexOptions.IgnoreCase);

    private QueryResult KarnaughQuery(string input, Intent intent)
    {
        var body = intent.Operands[0];
        string[]? variables = null;
        int[] dontCares = [];
        static int[] Numbers(string s) => s.Split([',', ' '], StringSplitOptions.RemoveEmptyEntries)
            .Select(n => int.Parse(n, CultureInfo.InvariantCulture)).ToArray();
        // the two clauses may come in either order
        for (int i = 0; i < 2; i++)
        {
            if (VarsTail.Match(body) is { Success: true } v)
            {
                variables = v.Groups[1].Value.Split(',', StringSplitOptions.TrimEntries);
                body = body[..v.Index];
            }
            if (DontCareTail.Match(body) is { Success: true } d) { dontCares = Numbers(d.Groups[1].Value); body = body[..d.Index]; }
        }
        var map = MintermList.Match(body.Trim()) is { Success: true } m
            ? KarnaughMap.From(Numbers(m.Groups[1].Value), dontCares, variables)
            : KarnaughMap.From(BooleanExpression.Parse(Words(body)));
        return Card(input, intent, $"f({string.Join(", ", map.Variables)})",
        [
            Pod.Plot("Karnaugh map", map.ToSvg()),
            Pod.Note("Minimal sum of products", map.MinimalDnf.ToString()!),
            Pod.Note("Minimal product of sums", map.MinimalCnf.ToString()!),
        ]);
    }

    private QueryResult GraphQuery(string input, Intent intent)
    {
        bool directed = intent.Variable == "directed";
        var edges = intent.Operands[0].Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(item => VisualCommands.Edge.Match(item)).ToList();
        directed |= edges.Any(e => e.Groups[2].Value != "-");
        if (edges.Count > 300) throw new InputException("At most 300 edges.");
        var list = edges.Select(e => (e.Groups[1].Value, e.Groups[3].Value,
            e.Groups[4].Success ? ((ConstantExpression)_parser.Parse(e.Groups[4].Value).Simplify()).Value : Rational.One)).ToArray();
        var graph = directed ? Graph<string>.Directed(list) : Graph<string>.Undirected(list);
        var tree = !directed && edges.Any(e => e.Groups[4].Success) ? GraphAlgorithms.KruskalMST(graph) : null;
        var pods = new List<Pod>
        {
            Pod.Plot(tree is null ? "Graph" : "Graph with its minimum spanning tree", GraphDrawing.Draw(graph, tree).Svg),
            Pod.Note("Size", $"{graph.Vertices.Count()} vertices, {list.Length} edges"),
        };
        if (tree is not null)
            pods.Add(Pod.Math("Weight of the spanning tree", tree.Aggregate(Rational.Zero, (sum, e) => sum + e.Weight).ToString()));
        return Card(input, intent, $@"\text{{{(directed ? "directed graph" : "graph")}}}", pods);
    }
}
