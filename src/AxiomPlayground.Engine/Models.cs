namespace AxiomPlayground.Engine;

public enum PodKind { Math, Text, Plot, Steps, Tree }

/// <summary>One step of a worked solution; <see cref="Latex"/> is null for text-only steps.</summary>
public sealed record StepView(int Depth, string Description, string? Latex);

/// <summary>A value drawn as a picture: the SVG plot and the sources that reproduce it in a document.</summary>
public sealed record Picture(string Svg, string Typst, string Latex);

/// <summary>One titled block of a result card.</summary>
public sealed record Pod(string Title, PodKind Kind, string? Latex = null, string? Text = null, string? Svg = null,
    IReadOnlyList<StepView>? Steps = null, ExprNode? Tree = null)
{
    public static Pod Math(string title, string latex) => new(title, PodKind.Math, Latex: latex);
    public static Pod Note(string title, string text) => new(title, PodKind.Text, Text: text);
    public static Pod Plot(string title, string svg) => new(title, PodKind.Plot, Svg: svg);
    public static Pod ExpressionTree(string title, ExprNode tree) => new(title, PodKind.Tree, Tree: tree);
    public static Pod Worked(string title, IReadOnlyList<StepView> steps) => new(title, PodKind.Steps, Steps: steps);
}

/// <summary>The outcome of one formula-line query.</summary>
public sealed record QueryResult(string Input, Intent? Intent, string? InterpretationLatex, IReadOnlyList<Pod> Pods, string? Error)
{
    public bool IsError => Error is not null;
}
