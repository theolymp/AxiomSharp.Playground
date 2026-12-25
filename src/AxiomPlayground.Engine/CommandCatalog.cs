namespace AxiomPlayground.Engine;

/// <summary>One part of a command: the placeholder as it stands in the syntax, what it means, and the word that introduces it.</summary>
public sealed record CommandParameter(string Label, string Description, string? Keyword = null);

/// <summary>
/// One command of the formula line. <see cref="Keywords"/> are the words that start it (the first is offered for completion),
/// <see cref="Parameters"/> its parts in order; the first one is the main input.
/// </summary>
public sealed record CommandInfo(string Name, IntentKind Kind, IReadOnlyList<string> Keywords, string Syntax, string Description,
    IReadOnlyList<CommandParameter> Parameters, string Result, string Example);

/// <summary>The commands and functions of the formula line, used by completion, signature help and the help view.</summary>
public static class CommandCatalog
{
    private static CommandParameter P(string label, string description, string? keyword = null) => new(label, description, keyword);

    private static readonly CommandParameter Formula = P("<formula>", "An expression in plain math text, such as x^2 sin x.");

    public static readonly IReadOnlyList<CommandInfo> All =
    [
        new("Evaluate", IntentKind.Evaluate, ["evaluate", "calculate", "compute", "eval", "what is"], "<formula>",
            "Evaluates a formula exactly. Typing the formula alone does the same.", [Formula],
            "The simplified value, a decimal approximation and a plot where it fits.", "evaluate 1/3 + 1/6"),
        new("Simplify", IntentKind.Simplify, ["simplify"], "simplify <formula>", "Rewrites a formula in a simpler form.", [Formula],
            "The simplified formula.", "simplify (x^2 - 1)/(x - 1)"),
        new("Expand", IntentKind.Expand, ["expand"], "expand <formula>", "Multiplies out products and powers.", [Formula],
            "The expanded formula.", "expand (x+1)^5"),
        new("Factor", IntentKind.Factor, ["factor", "factorize", "factorise", "factorization of", "factorisation of"], "factor <polynomial>",
            "Factors a polynomial over the rationals.", [P("<polynomial>", "A polynomial such as x^4 - 1.")], "The product of the factors.", "factor x^4 - 1"),
        new("Reduce", IntentKind.Reduce, ["reduce", "linearize", "linearise"], "reduce <formula>",
            "Reduces a formula, for example lowers powers of trigonometric functions to multiple angles.", [Formula],
            "The reduced formula.", "reduce sin(x)^2"),
        new("Differentiate", IntentKind.Differentiate, ["derivative of", "differentiate", "derive", "diff", "the derivative of"],
            "derivative of <formula> [with respect to <variable>]", "Differentiates a formula; d/dx <formula> works too.",
            [Formula, P("<variable>", "The variable to differentiate by; x is assumed.", "with respect to")],
            "The derivative with worked steps.", "derivative of e^x cos x"),
        new("Integrate", IntentKind.Integrate, ["integrate", "integral of", "antiderivative of", "the integral of", "∫"],
            "integrate <formula> [from <a> to <b>]", "Finds an antiderivative, or the definite integral with bounds.",
            [Formula, P("<a>", "Lower bound of the definite integral.", "from"), P("<b>", "Upper bound.", "to")],
            "The antiderivative or the value of the integral, with worked steps.", "integrate x^2 sin x"),
        new("Box integral", IntentKind.BoxIntegral, ["integrate"], "integrate <formula> over [<a>, <b>] x [<c>, <d>]",
            "Integrates over a box in two or more variables; named ranges (for x from 0 to 1, y from 0 to 2) work too.",
            [Formula, P("[<a>, <b>] x [<c>, <d>]", "One interval per variable.", "over")],
            "The exact value where the iterated integral works and a quasi-Monte Carlo estimate with its standard error.",
            "integrate x^2 y over [0,1] x [0,2]"),
        new("Solve", IntentKind.Solve, ["solve", "find the roots of", "roots of", "zeros of", "find the zeros of"], "solve <equation>",
            "Solves an equation or finds the zeros of a formula.", [P("<equation>", "An equation such as x^2 - 5x + 6 = 0.")],
            "The solutions with worked steps.", "solve x^2 - 5x + 6 = 0"),
        new("System of equations", IntentKind.System, ["solve"], "solve <equation>, <equation>, ...", "Solves several equations together.",
            [P("<equation>", "The first equation."), P("<equation>, ...", "Further equations, separated by commas.", ",")],
            "The values of the unknowns.", "solve x + y = 3, x - y = 1"),
        new("Differential equation", IntentKind.Ode, ["solve", "ode", "differential equation", "initial value problem", "boundary value problem"],
            "<equation with y'> [with <conditions>]", "Solves an ordinary differential equation written with y', y'' or dy/dx.",
            [P("<equation with y'>", "For example y'' + y = 0."), P("<conditions>", "Initial or boundary values such as y(0) = 1.", "with")],
            "The general or the particular solution.", "solve y'' + y = 0, y(0) = 1, y'(0) = 0"),
        new("Limit", IntentKind.Limit, ["limit", "lim", "the limit"], "limit <formula> as <variable> -> <point> [from the left|right]",
            "The limit of a formula at a point or at infinity.",
            [Formula, P("<variable> -> <point>", "Where the variable goes, for example x -> 0 or x -> infinity.", "as")],
            "The limit, or why it does not exist.", "limit sin(x)/x as x -> 0"),
        new("Taylor series", IntentKind.Series, ["taylor series of", "maclaurin series", "series expansion of", "series", "taylor polynomial", "taylor expansion"],
            "taylor series of <formula> [at <point>] [to order <n>]", "Expands a formula into its Taylor polynomial.",
            [Formula, P("<point>", "The expansion point; 0 is assumed.", "at"), P("<n>", "The highest power.", "order")],
            "The Taylor polynomial.", "taylor series of e^x at 0 to order 5"),
        new("Sum", IntentKind.Sum, ["sum", "summation", "series sum"], "sum <term> from <k> = <a> to <b>",
            "Finite sums, closed forms with a symbolic bound, and infinite series.",
            [P("<term>", "The summand, for example k^2."), P("<k> = <a>", "Index and first value.", "from"), P("<b>", "Last value, a letter or infinity.", "to")],
            "The value or closed form, with its conditions.", "sum k^2 from k = 1 to n"),
        new("Product", IntentKind.Product, ["product", "prod"], "product <factor> from <k> = <a> to <b>",
            "Finite and infinite products, closed forms with a symbolic bound.",
            [P("<factor>", "The factor, for example 1 - 1/k^2."), P("<k> = <a>", "Index and first value.", "from"), P("<b>", "Last value, a letter or infinity.", "to")],
            "The value or closed form, with its conditions.", "product (1 - 1/k^2) from k = 2 to 10"),
        new("Recurrence", IntentKind.Recurrence, ["recurrence", "recurrence relation"], "recurrence <summand> [over <index>] [in <variable>]",
            "Finds a recurrence for a sum by creative telescoping.",
            [P("<summand>", "A hypergeometric summand such as binom(n,k)^3."), P("<index>", "The summation index.", "over"), P("<variable>", "The variable of the recurrence.", "in")],
            "The recurrence and its certificate.", "recurrence binom(n,k)^3"),
        new("Matrix", IntentKind.Matrix, ["det", "determinant", "inverse", "eigenvalues", "characteristic polynomial", "rank", "transpose", "rref"],
            "<operation> [[a, b], [c, d]]", "One operation on a matrix written as a list of rows.",
            [P("[[a, b], [c, d]]", "The matrix, row by row.")], "The result of the operation.", "det [[1, 2], [3, 4]]"),
        new("Matrix arithmetic", IntentKind.MatrixArithmetic, ["eigenvalues", "eigen", "characteristic polynomial", "det", "inverse"],
            "<matrix expression>", "Calculates with matrices: + - * / ^, parentheses, ^T, det, inverse, transpose, trace, rank, rref.",
            [P("<matrix expression>", "For example [[1, 2], [3, 4]] * [[0, 1], [1, 0]].")], "The resulting matrix or number.",
            "[[1, 2], [3, 4]] * [[0, 1], [1, 0]]"),
        new("Statistics", IntentKind.Statistics, ["statistics", "stats", "describe", "data", "mean", "average", "median", "mode", "variance", "standard deviation"],
            "statistics <numbers>", "Descriptive statistics of a list of numbers.", [P("<numbers>", "Numbers separated by commas.")],
            "Mean, median, mode, variance, standard deviation and quartiles.", "statistics 2, 4, 4, 4, 5, 5, 7, 9"),
        new("Plot", IntentKind.Plot, ["plot", "graph", "draw", "sketch"], "plot <formula>, ... [from <a> to <b>]",
            "Draws one or more curves; other letters become sliders.",
            [P("<formula>, ...", "Formulas in x, separated by commas."), P("<a>", "Left end of the interval.", "from"), P("<b>", "Right end.", "to")],
            "An interactive plot.", "plot sin x from 0 to 2pi"),
        new("Surface", IntentKind.Surface, ["plot3d", "surface", "surface plot"], "plot3d <formula in x and y>", "Draws a surface z = f(x, y).",
            [P("<formula in x and y>", "For example sin(x) cos(y).")], "A surface that can be turned and zoomed.", "plot3d sin(x) cos(y)"),
        new("Contour", IntentKind.Contour, ["contour", "contour plot", "contour lines"], "contour <formula> [from <a> to <b>]",
            "Level lines of a function of x and y.",
            [P("<formula>", "A formula in x and y."), P("<a>", "Lower end of the square.", "from"), P("<b>", "Upper end.", "to")],
            "A plot of the level lines.", "contour x^2 - y^2 from -3 to 3"),
        new("Vector field", IntentKind.VectorField, ["vectorfield", "vector field"], "vectorfield <p>, <q>", "Draws the arrows of a plane field.",
            [P("<p>", "First component, in x and y."), P("<q>", "Second component.", ",")], "A picture of the field.", "vectorfield -y, x"),
        new("Bode diagram", IntentKind.Bode, ["bode", "bode plot", "bode diagram"], "bode <G(s)>", "Frequency response of a transfer function.",
            [P("<G(s)>", "A rational function of s such as 10/(s^2+s+10).")], "Magnitude and phase over the frequency.", "bode 10/(s^2+s+10)"),
        new("Step response", IntentKind.StepResponse, ["step", "step response"], "step <G(s)> [to <time>]", "Step response of a transfer function.",
            [P("<G(s)>", "A rational function of s."), P("<time>", "How long to simulate.", "to")], "A plot over the time.", "step 10/(s^2+s+10) to 12"),
        new("Slope field", IntentKind.SlopeField, ["slopefield", "slope field", "direction field"], "slopefield <f(x, y)> [through <points>]",
            "Direction field of y' = f(x, y) with solution curves.",
            [P("<f(x, y)>", "The slope, for example x - y."), P("<points>", "Initial points such as (0, 1), (0, -1).", "through")],
            "The field with the curves through the points.", "slopefield x - y through (0, 1)"),
        new("Phase portrait", IntentKind.Phase, ["phase", "phase portrait", "phase plane"], "phase x' = <p>, y' = <q> [from <points>]",
            "Phase portrait of a plane system.",
            [P("x' = <p>", "Rate of change of x."), P("y' = <q>", "Rate of change of y.", ","), P("<points>", "Initial points.", "from")],
            "The field with trajectories.", "phase x' = y, y' = -x"),
        new("Karnaugh map", IntentKind.Karnaugh, ["karnaugh", "kmap", "k-map"], "karnaugh <minterms> [vars <names>]",
            "Minimises a Boolean function on a Karnaugh map.",
            [P("<minterms>", "The minterm numbers or a Boolean formula."), P("<names>", "Variable names, for example a,b,c,d.", "vars")],
            "The map and the minimal form.", "karnaugh 0,1,2,5 vars a,b,c,d"),
        new("Graph drawing", IntentKind.Graph, ["graph", "digraph", "draw graph"], "graph <edges>", "Draws a graph given by its edges.",
            [P("<edges>", "Edges such as A-B:4, B-C:2; A->B is directed.")], "A drawing of the graph.", "graph A-B:4, B-C:2"),
    ];

    /// <summary>A function of the formula syntax.</summary>
    public sealed record FunctionInfo(string Name, IReadOnlyList<CommandParameter> Parameters, string Description, string Example)
    {
        public string Signature => Name + "(" + string.Join(", ", Parameters.Select(p => p.Label)) + ")";
    }

    private static FunctionInfo F(string name, string description, params string[] parameters) =>
        new(name, parameters.Select(p => P(p, "")).ToList(), description, name + "(" + string.Join(", ", parameters) + ")");

    public static readonly IReadOnlyList<FunctionInfo> Functions =
    [
        F("sin", "Sine (radians).", "x"), F("cos", "Cosine (radians).", "x"), F("tan", "Tangent.", "x"),
        F("asin", "Inverse sine.", "x"), F("acos", "Inverse cosine.", "x"), F("atan", "Inverse tangent.", "x"),
        F("sinh", "Hyperbolic sine.", "x"), F("cosh", "Hyperbolic cosine.", "x"), F("tanh", "Hyperbolic tangent.", "x"),
        F("exp", "The exponential function e^x.", "x"), F("ln", "Natural logarithm.", "x"), F("sqrt", "Square root.", "x"),
        F("abs", "Absolute value.", "x"), F("floor", "The largest integer not above x.", "x"), F("ceil", "The smallest integer not below x.", "x"),
        F("binom", "Binomial coefficient n over k, in sums and recurrences.", "n", "k"),
    ];
}
