using System.Text.RegularExpressions;

namespace AxiomPlayground.Engine;

/// <summary>Topics, pictures and search for the examples gallery.</summary>
public static class ExampleIndex
{
    // the first matching rule wins, so the narrower subjects come before algebra and calculus
    private static readonly (string Topic, Regex Pattern)[] Rules =
    [
        ("Control and signals", Rx(@"^bode|^step |bode|step response|LQR|Kalman|transfer function|band-pass|sound level|LUFS|Fourier|Z-transform")),
        ("Logic, sets and graphs", Rx(@"karnaugh|^graph |spanning tree|Tutte|pushout|stable matching")),
        ("Differential equations", Rx(@"y''?\s*[+=]|slope\s*field|phase|\bODE\b|Heat equation|Poisson|value problem|oscillat")),
        ("Linear algebra", Rx(@"matrix|eigen|determinant|singular value|\bdet\b|inverse|\[\[|Cholesky|Jordan|Linear system")),
        ("Geometry and quantum", Rx(@"polygon|Bezier|spins|quantum")),
        ("Numbers and statistics", Rx(@"statistics|t-test|Gambler|Waiting line|Entropy|permutation test|ways to pay|cannot be made|Exact arithmetic|Big exact|harmonic number|notations|MathML")),
        ("Plots", Rx(@"^plot|^plot3d|^contour|^vectorfield|^Product with a sine")),
        ("Calculus", Rx(@"integr|derivative|diff|limit|\blim\b|series|recurrence|\bsum\b|^product|taylor|residue|principal value|Chain rule|Worked steps")),
        ("Algebra", Rx(@".")),
    ];

    private static readonly Regex PictureCommand = Rx(@"^(plot|plot3d|bode|step|slopefield|phase|karnaugh|graph|contour|vectorfield)\b");

    private static Regex Rx(string pattern) => new(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    /// <summary>The topic chips, in the order shown.</summary>
    public static IReadOnlyList<string> Topics { get; } =
        ["Plots", "Calculus", "Algebra", "Differential equations", "Linear algebra", "Control and signals", "Signals and audio", "Logic, sets and graphs", "Geometry and quantum", "Numbers and statistics", "Notebook"];

    public static string Topic(Example e) => e.Group ?? Rules.First(r => r.Pattern.IsMatch(e.Text) || r.Pattern.IsMatch(e.Title)).Topic;

    /// <summary>True for the examples whose answer is a picture; they have a thumbnail.</summary>
    public static bool HasPicture(Example e) => e.Drawn || e.Mode == "ask" && PictureCommand.IsMatch(e.Text);

    /// <summary>File name of the thumbnail below <c>thumbs/</c>.</summary>
    public static string Thumbnail(Example e) => Regex.Replace(e.Title.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-') + ".svg";

    /// <summary>Every word of the search must occur in the title, description, text or topic; the Notebook chip selects by mode.</summary>
    public static bool Matches(Example e, string search, string? topic)
    {
        if (topic is not null && (topic == "Notebook" ? e.Mode != "nb" : Topic(e) != topic)) return false;
        var all = $"{e.Title}\n{e.Description}\n{e.Text}\n{Topic(e)}";
        return search.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(w => all.Contains(w, StringComparison.OrdinalIgnoreCase));
    }
}
