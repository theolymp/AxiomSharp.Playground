namespace AxiomPlayground.Engine;

public enum PodKind { Math, Text, Plot, Steps, Tree }

/// <summary>One step of a worked solution; <see cref="Latex"/> is null for text-only steps.</summary>
public sealed record StepView(int Depth, string Description, string? Latex);

/// <summary>
/// A value drawn as a picture: the SVG and, where the library can write them, Typst and LaTeX source of the plotted
/// object (the Karnaugh map itself; the formula behind a Bode, response or field plot; none for a graph). <see cref="Live"/>
/// is set where the page can redraw the picture. <see cref="Clips"/> are sounds with a player each, <see cref="Notes"/> are
/// lines of text above the drawing.
/// <see cref="Motion"/> is an animation the page plays; <see cref="Svg"/> is then its still picture.
/// </summary>
public sealed record Picture(string Svg, string? Typst = null, string? Latex = null, LivePlot? Live = null,
    IReadOnlyList<AudioClip>? Clips = null, IReadOnlyList<string>? Notes = null, PanelView? Panel = null, Motion? Motion = null);

/// <summary>A sound to play: its waveform, a WAV file in base64 and what the card has to say about it.</summary>
public sealed record AudioClip(string Label, string Svg, string Wav, IReadOnlyList<string> Notes);

/// <summary>One titled block of a result card.</summary>
public sealed record Pod(string Title, PodKind Kind, string? Latex = null, string? Text = null, string? Svg = null,
    IReadOnlyList<StepView>? Steps = null, ExprNode? Tree = null, string? Typst = null, LivePlot? Live = null)
{
    public static Pod Math(string title, string latex) => new(title, PodKind.Math, Latex: latex);
    public static Pod Note(string title, string text) => new(title, PodKind.Text, Text: text);
    public static Pod Plot(string title, string svg) => new(title, PodKind.Plot, Svg: svg);
    public static Pod Interactive(string title, string svg, LivePlot? live) => new(title, PodKind.Plot, Svg: svg, Live: live);
    public static Pod ExpressionTree(string title, ExprNode tree) => new(title, PodKind.Tree, Tree: tree);
    public static Pod Worked(string title, IReadOnlyList<StepView> steps) => new(title, PodKind.Steps, Steps: steps);
}

/// <summary>The outcome of one formula-line query.</summary>
public sealed record QueryResult(string Input, Intent? Intent, string? InterpretationLatex, IReadOnlyList<Pod> Pods, string? Error)
{
    public bool IsError => Error is not null;
}
