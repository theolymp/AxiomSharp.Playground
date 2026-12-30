using System.Text.RegularExpressions;

namespace AxiomPlayground.Engine;

/// <summary>A topic of the gallery: its heading, one sentence, and its examples from simple to advanced.</summary>
public sealed record GalleryTopic(string Name, string Sentence, IReadOnlyList<string> Titles);

/// <summary>
/// What the gallery shows of one topic: the picture cards, the text cards and how many examples a "Show all" button
/// would add.
/// </summary>
public sealed record GallerySection(GalleryTopic Topic, IReadOnlyList<Example> Pictures, IReadOnlyList<Example> Texts, int Hidden)
{
    public int Total => Pictures.Count + Texts.Count + Hidden;
}

/// <summary>What the visitor chose in the gallery; the page keeps it while an example is open.</summary>
public sealed class GalleryState
{
    public string Search { get; set; } = "";

    public string? Topic { get; set; }

    public string? Tag { get; set; }

    /// <summary>The topics the visitor opened in full.</summary>
    public HashSet<string> Expanded { get; } = new(StringComparer.Ordinal);

    /// <summary>Scroll position of the page when an example was opened.</summary>
    public double Scroll { get; set; }

    public bool Filtered => Search.Trim().Length > 0 || Tag is not null || Topic is not null;
}

/// <summary>Order, tags, pictures and search of the examples gallery.</summary>
public static class ExampleIndex
{
    /// <summary>Picture cards and text cards a topic shows before "Show all".</summary>
    public const int PicturesShown = 4, TextsShown = 6;

    public static IReadOnlyList<GalleryTopic> Topics { get; } =
    [
        new("Plots and graphs", "Type a function and see it: curves, surfaces, contours and fields.",
        [
            "Plot over a range", "Several curves", "Product with a sine", "Damped oscillation", "A surface", "Level lines",
            "A vector field",
        ]),
        new("Algebra and equations", "Exact numbers, roots and rewritten expressions, never rounded unless you ask.",
        [
            "Exact arithmetic", "Big exact numbers", "Quadratic equation", "Linear system", "Factor a polynomial", "Expand a power",
            "A trigonometric identity", "Triple angle", "Irrational roots", "Cubic with three roots", "Denesting a radical",
            "Power to multiple angles", "Build an expression in C#", "Read plain math text", "Solve and print", "Units in an equation",
            "LaTeX, Typst and MathML", "Cyclotomic factors", "Sophie Germain identity", "A cubic with trigonometric roots",
            "Certified roots",
        ]),
        new("Calculus", "Derivatives, integrals, limits and series, with the rule behind each step.",
        [
            "Derivative of a product", "Chain rule twice", "A definite integral", "An integral by parts", "A famous limit",
            "Taylor degree", "Taylor series", "Series of a composition", "Finite sum", "Sum up to n", "A finite product",
            "Infinite series", "Series with factorials", "Divergent series", "Limit at infinity", "Limit from one side",
            "Limit by repeated l'Hôpital", "Worked steps in C#", "Partial fractions", "An integral over a box",
            "The Gaussian integral", "A famous series value", "Factorials as integrals", "Dirichlet integral",
            "A logarithm over the half-line", "A binomial sum", "An integral over a period", "Cauchy principal value",
            "A real integral by residues", "Risch algorithm", "Proven non-elementary", "A square root of a cubic",
            "An antiderivative with one logarithm", "Sum over the roots of a quintic", "A power series with a letter",
            "Product of cosines", "A recurrence for a binomial sum", "An elliptic integral", "Fourier transform with a double pole",
        ]),
        new("Linear algebra", "Matrices with exact entries: determinants, eigenvalues and decompositions.",
        [
            "Matrix", "Determinant", "Inverse matrix", "Matrix arithmetic", "Singular matrix", "Eigenvalues",
            "Irrational eigenvalues", "Golden ratio as an eigenvalue", "Complex eigenvalues", "Exact Cholesky factor",
            "Symbolic eigenvalues", "Symbolic eigenvalues, 4x4", "Exact singular values", "Jordan normal form",
        ]),
        new("Differential equations", "From a slope field to exact solutions with initial and boundary values.",
        [
            "Direction field", "Slope field", "Damped pendulum", "Phase portrait", "Initial value problem", "Separable ODE",
            "First-order ODE with an integrating factor", "Damped oscillator", "Forced oscillation", "A boundary value problem",
            "An ODE by Laplace transform", "Heat equation with a source", "Poisson equation in a disk",
        ]),
        new("Signals, sound and control", "Hear a filter, turn its knobs, and check a control loop.",
        [
            "Equaliser on a piano recording", "Remove a hum from the piano", "A voice through a telephone", "A bird an octave lower", "Why a bell has no clear pitch", "Find the strokes of a drum loop", "The harmonics of a computed tune", 
            "Spectrum of a chord", "Equaliser desk", "Filter sweep on a sawtooth", "Comb filter and echo", "Add two sound levels",
            "Aliasing", "Spectral leakage and windows", "Spectrogram of a sweep", "Low-pass in time and spectrum",
            "Low-pass with sliders", "Peak equaliser with sliders", "Parametric equaliser", "Crossover for two loudspeakers",
            "Comb filter of two loudspeakers", "A and C weighting", "Room modes", "Loudness of a sine in LUFS",
            "Compressor curve", "Gain reduction on a burst", "Quantisation and dither", "Distortion of a clipped sine",
            "Total harmonic distortion", "Dynamic range of 16 bits", "Exact DFT next to the FFT",
            "Butterworth, Chebyshev and elliptic", "Poles, zeros and stability", "Bode diagram", "Bode plot",
            "Step answer of a system", "Step response", "Loop gain and stability", "Elliptic band-pass filter",
            "Binet's formula by Z-transform", "Best damping of a transfer function", "Exact LQR Riccati solution",
            "Exact Kalman filter",
        ]),
        new("Audio studio", "A small studio in the browser: chains over several cells, with knobs, live levels and WAV export.",
        [
            "Studio", "Bitcrusher", "Filter types compared", "What a compressor does", "Aliasing in distortion",
        ]),
        new("Sound effects", "One effect on each card and three chains: press Play and turn the knobs.",
        [
            "Echo", "Reverb", "Chorus", "Drum bus", "Ping-pong echo", "Tremolo", "Panner", "Stereo width", "Hard clipping",
            "Soft clipping", "Polynomial waveshaper", "Vibrato", "Flanger", "Compressor on drums", "Limiter",
            "A voice on an old radio", "Wide and far",
        ]),
        new("Numbers, statistics and chance", "Data, probabilities and number puzzles with exact answers.",
        [
            "Statistics", "Exact harmonic number", "A t-test with its steps", "Gambler's ruin", "Ways to pay an amount",
            "Largest number that cannot be made", "Exact permutation test", "Waiting line with three counters",
            "Entropy and Huffman code", "Capacity of a noisy channel", "Hidden states",
        ]),
        new("Logic, sets and graphs", "Minimal circuits, spanning trees, codes and games.",
        [
            "Karnaugh map from minterms", "Karnaugh map", "Weighted graph", "Minimum spanning tree", "Repair a transmission error",
            "Stable matching", "Nash equilibria", "Gluing sets: a pushout", "Tutte polynomial",
        ]),
        new("Geometry and quantum", "Polygons and curves, spins and error correction.",
        [
            "Subtract one polygon from another", "Implicit equation of a Bezier curve", "Coupling two spins",
            "Correct a quantum error",
        ]),
    ];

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

    /// <summary>The tags that filter the gallery, in the order shown.</summary>
    public static IReadOnlyList<string> TagNames { get; } = ["plot", "interactive", "sound", "steps", "exact", "code"];

    private static readonly Regex Interactive = Rx(@"\b(Knob|Live|Rack|SliderResponse)\(|^plot3d\b");
    private static readonly Regex Sound = Rx(@"\b(Rack|Listen)\(");
    private static readonly Regex Steps = Rx(@"^(solve|integrate|derivative|limit|simplify|inverse|taylor)\b|\bSteps\b|TTest");
    private static readonly Regex PictureCommand = Rx(@"^(plot|plot3d|bode|step|slopefield|phase|karnaugh|graph|contour|vectorfield)\b");

    private static Regex Rx(string pattern) => new(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private static readonly Dictionary<string, (GalleryTopic Topic, int Position)> Places =
        Topics.SelectMany(t => t.Titles.Select((title, i) => (title, t, i))).ToDictionary(p => p.title, p => (p.t, p.i), StringComparer.Ordinal);

    public static string Topic(Example e) => Places[e.Title].Topic.Name;

    /// <summary>
    /// What an example is like: it draws (plot), answers to knobs, sliders or a mouse (interactive), makes sound, shows
    /// its steps, computes exactly, or is C# code (code).
    /// </summary>
    public static IReadOnlyList<string> Tags(Example e)
    {
        var interactive = Interactive.IsMatch(e.Text);
        var plot = e.Drawn || e.Mode == "ask" && PictureCommand.IsMatch(e.Text);
        var steps = Steps.IsMatch(e.Text);
        var exact = !plot && !interactive || e.Description.Contains("exact", StringComparison.OrdinalIgnoreCase);
        return TagNames.Where(tag => tag switch
        {
            "plot" => plot,
            "interactive" => interactive,
            "sound" => Sound.IsMatch(e.Text),
            "steps" => steps,
            "exact" => exact,
            _ => e.Mode == "nb",
        }).ToList();
    }

    /// <summary>True for the examples that draw or are interactive; their card has a thumbnail of their output.</summary>
    public static bool HasPicture(Example e) => Tags(e) is var tags && (tags.Contains("plot") || tags.Contains("interactive"));

    /// <summary>File name of the thumbnail below <c>thumbs/</c>.</summary>
    public static string Thumbnail(Example e) => Regex.Replace(e.Title.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-') + ".svg";

    /// <summary>
    /// Every word of the search must occur in the title, description, text (so also every function name it calls), topic
    /// or tags.
    /// </summary>
    public static bool Matches(Example e, string search, string? topic = null, string? tag = null)
    {
        if (topic is not null && Topic(e) != topic) return false;
        if (tag is not null && !Tags(e).Contains(tag)) return false;
        var all = $"{e.Title}\n{e.Description}\n{e.Text}\n{Topic(e)}\n{string.Join(' ', Tags(e))}";
        return search.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(w => all.Contains(w, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// The sections to show: topics in order, inside a topic the picture cards before the text cards, each from simple to
    /// advanced. Without a filter a topic is cut short until the visitor opens it.
    /// </summary>
    public static IReadOnlyList<GallerySection> Sections(IEnumerable<Example> examples, GalleryState state)
    {
        var found = examples.Where(e => Matches(e, state.Search, state.Topic, state.Tag))
            .OrderBy(e => Places[e.Title].Position).ToList();
        var sections = new List<GallerySection>();
        foreach (var topic in Topics)
        {
            var own = found.Where(e => Places[e.Title].Topic == topic).ToList();
            if (own.Count == 0) continue;
            var pictures = own.Where(HasPicture).ToList();
            var texts = own.Where(e => !HasPicture(e)).ToList();
            if (!state.Filtered && !state.Expanded.Contains(topic.Name))
            {
                pictures = pictures.Take(PicturesShown).ToList();
                texts = texts.Take(TextsShown).ToList();
            }
            sections.Add(new GallerySection(topic, pictures, texts, own.Count - pictures.Count - texts.Count));
        }
        return sections;
    }
}
