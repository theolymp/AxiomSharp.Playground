using System.Text.RegularExpressions;

namespace AxiomPlayground.Engine;

/// <summary>
/// The formula-line commands that draw a picture: <c>bode</c>, <c>step</c>, <c>slopefield</c>, <c>phase</c>,
/// <c>karnaugh</c>, <c>plot3d</c>, <c>contour</c>, <c>vectorfield</c> and <c>graph</c> with an edge list. The first operand is the text after the command word.
/// </summary>
internal static class VisualCommands
{
    private static Regex Rx(string pattern) => new(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    internal static readonly (Regex Pattern, IntentKind Kind)[] Words =
    [
        (Rx(@"^(?:please\s+)?bode(?:\s+(?:plot|diagram))?(?:\s+of)?\s+"), IntentKind.Bode),
        (Rx(@"^(?:please\s+)?step(?:\s+response)?(?:\s+of)?\s+"), IntentKind.StepResponse),
        (Rx(@"^(?:please\s+)?(?:slope|direction)\s*field(?:\s+of)?\s+(?:y'\s*=\s*)?"), IntentKind.SlopeField),
        (Rx(@"^(?:please\s+)?phase(?:\s*(?:portrait|plane))?(?:\s+of)?\s+"), IntentKind.Phase),
        (Rx(@"^(?:please\s+)?(?:karnaugh|kmap|k-map)(?:\s+map)?(?:\s+of)?\s+"), IntentKind.Karnaugh),
        (Rx(@"^(?:please\s+)?(?:plot3d|surface(?:\s+plot)?)(?:\s+of)?\s+(?:z\s*=\s*)?"), IntentKind.Surface),
        (Rx(@"^(?:please\s+)?contour(?:\s*(?:plot|lines))?(?:\s+of)?\s+"), IntentKind.Contour),
        (Rx(@"^(?:please\s+)?vector\s*field(?:\s+of)?\s+"), IntentKind.VectorField),
    ];

    private static readonly Regex GraphWord = Rx(@"^(?:please\s+)?(graph|digraph|draw\s+graph)\s+");

    /// <summary>One edge: <c>A-B</c>, <c>A->B</c>, optionally with a weight as in <c>A-B:4</c>.</summary>
    public static readonly Regex Edge = Rx(@"^([\p{L}\p{N}_]+)\s*(->|→|-)\s*([\p{L}\p{N}_]+)\s*(?::\s*(-?\d+(?:\.\d+|/\d+)?))?$");

    public static Intent? Detect(string text)
    {
        foreach (var (pattern, kind) in Words)
            if (pattern.Match(text) is { Success: true } m && m.Length < text.Length)
                return new Intent(kind, [text[m.Length..].Trim()]);

        // "graph sin x" and "graph x-1" stay function plots: an edge list needs a weight, an arrow,
        // several edges between capitalised or numbered vertices, or the word digraph
        if (GraphWord.Match(text) is { Success: true } g)
        {
            var body = text[g.Length..].Trim();
            var edges = body.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(item => Edge.Match(item)).ToList();
            bool directed = g.Groups[1].Value.StartsWith("di", StringComparison.OrdinalIgnoreCase);
            if (edges.Count > 0 && edges.All(e => e.Success)
                && (directed || edges.Any(e => e.Groups[4].Success || e.Groups[2].Value != "-")
                    || edges.Count > 1 && edges.All(e => !char.IsLower(e.Groups[1].Value[0]) && !char.IsLower(e.Groups[3].Value[0]))))
                return new Intent(IntentKind.Graph, [body], Variable: directed ? "directed" : null);
        }
        return null;
    }
}
