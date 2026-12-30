using System.Text.RegularExpressions;

namespace AxiomPlayground.Engine;

/// <summary>Kinds, pictures, related examples and documentation links of the catalogue.</summary>
public static class ExampleIndex
{
    private const string Documentation = "https://theolymp.github.io/AxiomSharp/api/";

    /// <summary>The examples shown first; one of them shows a formula instead of a picture.</summary>
    public static IReadOnlyList<string> Featured { get; } =
    [
        "Loop gain and stability", "Equaliser desk", "A surface", "Spectrogram of a sweep", "Taylor degree",
        "Sum over the roots of a quintic",
    ];

    /// <summary>The typeset result of a featured example without a picture, in LaTeX; null for the others.</summary>
    public static string? FeaturedFormula(Example e) => e.Title == "Sum over the roots of a quintic"
        ? @"\int \frac{dx}{x^5-x+1} = \sum_{\alpha^5-\alpha+1=0} \frac{\ln(x-\alpha)}{5\alpha^4-1}"
        : null;

    /// <summary>Questions an empty formula line offers, by area.</summary>
    public static IReadOnlyList<(string Area, string[] Questions)> Questions { get; } =
    [
        ("Mathematics", ["integrate x^2 sin x", "solve x^2 - 5x + 6 = 0", "plot3d sin(x) cos(y)"]),
        ("Control", ["bode 10/(s^2 + s + 10)", "step 10/(s^2 + s + 10) to 12"]),
        ("Electronics", ["karnaugh 0,1,2,5,8,9,10 vars a,b,c,d"]),
        ("Data and chance", ["statistics 2, 4, 4, 4, 5, 5, 7, 9"]),
        ("Computer science", ["graph A-B:4, A-C:1, C-B:2, B-D:5, C-D:8, D-E:3, C-E:9"]),
    ];

    /// <summary>The kinds that filter the catalogue, in the order shown.</summary>
    public static IReadOnlyList<string> KindNames { get; } = ["interactive", "sound", "plot", "steps", "proof"];

    public static string LevelName(ExampleLevel level) => level switch
    {
        ExampleLevel.First => "first steps",
        ExampleLevel.Further => "further",
        _ => "advanced",
    };

    /// <summary>True for the examples that draw or are interactive; their card has a thumbnail of their output.</summary>
    public static bool HasPicture(Example e) => e.Kinds.Contains("plot") || e.Kinds.Contains("interactive");

    /// <summary>A title as a part of an address or a file name.</summary>
    public static string Slug(string title) => Regex.Replace(title.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');

    /// <summary>File name of the thumbnail below <c>thumbs/</c>.</summary>
    public static string Thumbnail(Example e) => e.Slug + ".svg";

    public static ExampleTopic TopicOf(Example e) => Examples.Topics.First(t => t.Path == e.Topic);

    /// <summary>The examples that share the most library types and words with this one.</summary>
    public static IReadOnlyList<Example> Related(Example example, int count = 4) => Examples.All
        .Where(e => e.Title != example.Title)
        .Select(e => (e, Score: 3 * e.Library.Intersect(example.Library).Count() + 2 * e.Subjects.Intersect(example.Subjects).Count()
            + (e.Topic == example.Topic ? 1 : 0)))
        .Where(p => p.Score > 0)
        .OrderByDescending(p => p.Score)
        .Take(count)
        .Select(p => p.e)
        .ToList();

    /// <summary>The documentation page of a library type given as in <see cref="Example.Library"/>.</summary>
    public static string DocumentationUrl(string type) => $"{Documentation}AxiomSharp.{type}.html";

    /// <summary>The name of a library type without namespace and arity.</summary>
    public static string TypeName(string type) => type[(type.LastIndexOf('.') + 1)..].Split('-')[0];
}
