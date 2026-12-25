using AxiomSharp.Control;
using AxiomSharp.Core.Expressions;
using AxiomSharp.GraphTheory;

namespace AxiomPlayground.Engine;

/// <summary>Names every notebook cell can use without a declaration (imported with <c>using static</c>).</summary>
public static class NotebookHelpers
{
    /// <summary>The variable $x$, predefined in every cell.</summary>
    public static readonly VariableExpression x = Expression.Variable("x");
    /// <summary>The variable $y$, predefined in every cell.</summary>
    public static readonly VariableExpression y = Expression.Variable("y");
    /// <summary>The variable $z$, predefined in every cell.</summary>
    public static readonly VariableExpression z = Expression.Variable("z");
    /// <summary>The variable $t$, predefined in every cell.</summary>
    public static readonly VariableExpression t = Expression.Variable("t");
    /// <summary>The variable $n$, predefined in every cell.</summary>
    public static readonly VariableExpression n = Expression.Variable("n");

    /// <summary>
    /// Reads plain math text, as typed into the formula line, and returns the expression: <c>P("x^2 sin x")</c>. In code,
    /// operators and functions such as <c>x * x * Sin(x)</c> say the same without a string.
    /// </summary>
    /// <param name="text">The formula, for example <c>e^x cos x</c>.</param>
    /// <returns>The parsed expression.</returns>
    public static Expression P(string text) => FormulaParsers.Default.Parse(text);

    /// <summary>
    /// Bode plot (magnitude in dB, phase in degrees) over a logarithmic frequency axis; without a range it reaches one
    /// decade beyond the corner frequencies: <c>BodePlot(TransferFunction.From(1 / (s + 1), s))</c>.
    /// </summary>
    public static Picture BodePlot(TransferFunction g, double? from = null, double? to = null) => Plots.Bode(g, from, to);

    /// <summary>Unit step response from 0 to <paramref name="until"/>, from the exact inverse Laplace transform.</summary>
    public static Picture StepPlot(TransferFunction g, double until = 10) => Plots.StepResponse(g, until);

    /// <summary>
    /// Slope field of <c>y' = f(x, y)</c> with numerical solution curves through the given points:
    /// <c>SlopeField(x - y, [(0, 1), (0, -2)])</c>.
    /// </summary>
    public static Picture SlopeField(Expression slope, IReadOnlyList<(double X, double Y)>? through = null,
        double xMin = -3, double xMax = 3, double yMin = -3, double yMax = 3)
        => Plots.SlopeField(slope, through ?? [], xMin, xMax, yMin, yMax);

    /// <summary>Phase portrait of <c>x' = dx(x, y)</c>, <c>y' = dy(x, y)</c> with trajectories from the given points.</summary>
    public static Picture PhasePlot(Expression dx, Expression dy, IReadOnlyList<(double X, double Y)>? from = null,
        double xMin = -3, double xMax = 3, double yMin = -3, double yMax = 3)
        => Plots.Phase(dx, dy, from ?? [], xMin, xMax, yMin, yMax);

    /// <summary>Drawing of a graph; edges in <paramref name="highlight"/> (a spanning tree, a path) are emphasised.</summary>
    public static Picture GraphPlot<T>(Graph<T> graph, IEnumerable<Graph<T>.Edge<T>>? highlight = null) where T : IEquatable<T>
        => GraphDrawing.Draw(graph, highlight);

    /// <summary>Values of the top-level variables of the running cell, collected by the code the runner appends to the cell.</summary>
    public static readonly List<(string Name, object? Value)> Captured = [];

    /// <summary>The budget of the cell that is running asynchronously (null outside <see cref="NotebookRunner.RunAsync"/>).</summary>
    public static RunBudget? Budget { get; set; }

    /// <summary>Call inside long loops of a cell: throws when the time budget is used up or Stop was pressed.</summary>
    public static void CheckBudget() => Budget?.ThrowIfStopped();

    /// <summary>Variables inherited from the cells above the running cell.</summary>
    public static IReadOnlyDictionary<string, object?> Scope { get; set; } = new Dictionary<string, object?>();

    /// <summary>Called by the generated prelude of a cell to read an inherited variable; not meant for cell authors.</summary>
    public static object? __Get(string name) => Scope[name];

    /// <summary>Called by the generated code at the end of a cell; not meant for cell authors.</summary>
    public static void __Capture(string name, object? value) => Captured.Add((name, value));
}
