namespace AxiomPlayground.Engine;

/// <summary>What a new notebook holds: an exact result, a number to drag with its picture, a knob, and the four ways to set a value.</summary>
public static class Starter
{
    public static IReadOnlyList<string> Cells { get; } =
    [
        "var f = x * x * Sin(x);\nf.Differentiate(x)",
        "// drag the 3 sideways\nLinePlot(\"sin 3u\", -3, 3, (\"sin\", u => Math.Sin(3 * u)))",
        "var degree = Knob(\"degree\", 1, 9, 3, step: 2);\nLive(degree, v => Sin(x).Taylor(x, 0, v.Whole(degree)))",
        "// amount, knob, slider and number field, side by side; all values are exact\n"
        + "var price = Amount(\"price\", 30_000.Euros(), step: 500.Euros());\n"
        + "var rate = Knob(\"rate\", 0m, 10m, 3.5m, 1, \"%\");\n"
        + "var down = Slider(\"down\", 0m, 100m, 20m, 0, \"%\");\n"
        + "var years = Number(\"years\", 1, 10, 4);\n"
        + "Live([price, rate, down, years], v =>\n"
        + "{\n"
        + "    var loan = v.Money(price).Value * (1 - v.Exact(down));\n"
        + "    var interest = loan * v.Exact(rate) * v.Exact(years);\n"
        + "    return $\"loan {loan.Euros()}, simple interest {interest.Euros().Rounded(MidpointRounding.AwayFromZero)}\";\n"
        + "})",
    ];
}
