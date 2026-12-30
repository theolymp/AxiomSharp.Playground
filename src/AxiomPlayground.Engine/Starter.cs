namespace AxiomPlayground.Engine;

/// <summary>What a new notebook holds: an exact result, a number to drag with its picture, and a knob.</summary>
public static class Starter
{
    public static IReadOnlyList<string> Cells { get; } =
    [
        "var f = x * x * Sin(x);\nf.Differentiate(x)",
        "// drag the 3 sideways\nLinePlot(\"sin 3u\", -3, 3, (\"sin\", u => Math.Sin(3 * u)))",
        "var degree = Knob(\"degree\", 1, 9, 3, step: 2);\nLive(degree, v => Sin(x).Taylor(x, 0, v.Whole(degree)))",
    ];
}
