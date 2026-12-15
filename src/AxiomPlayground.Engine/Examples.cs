namespace AxiomPlayground.Engine;

/// <summary>One entry of the examples gallery.</summary>
/// <param name="Mode"><c>ask</c> loads <paramref name="Text"/> into the formula line, <c>nb</c> adds it as a notebook cell.</param>
public sealed record Example(string Title, string Description, string Mode, string Text);

public static class Examples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        new("Product with a sine", "A plain formula is simplified, evaluated and graphed.", "ask", "x^2 sin x"),
        new("An integral by parts", "The antiderivative with the rule that produced each step.", "ask", "integrate x^2 sin x"),
        new("Derivative of a product", "Product rule, chain rule, then simplification.", "ask", "derivative of e^x cos x"),
        new("Quadratic equation", "Exact solutions with a numerical check.", "ask", "solve x^2 - 5x + 6 = 0"),
        new("Plot over a range", "Ranges accept expressions such as 2pi.", "ask", "plot sin x from 0 to 2pi"),
        new("Several curves", "Separate curves with commas.", "ask", "plot sin x, cos x, sin x cos x from -3 to 3"),
        new("Factor a polynomial", "Factorisation over the rationals.", "ask", "factor x^4 - 1"),
        new("Expand a power", "Binomial expansion.", "ask", "expand (x + 1)^5"),
        new("A definite integral", "Bounds with exact constants.", "ask", "integrate sin x from 0 to pi"),
        new("Exact arithmetic", "Rational numbers stay exact.", "ask", "1/3 + 1/4 + 1/5"),
        new("The Gaussian integral", "An improper integral with an exact value.", "ask", "integrate e^(-x^2) from -infinity to infinity"),
        new("A famous series value", "The area under 1/(1 + x^2) over the whole line is pi.", "ask", "integrate 1/(1 + x^2) from -infinity to infinity"),
        new("Partial fractions", "A rational function split into logarithms and an arctangent.", "ask", "integrate 1/(x^3 + 1)"),
        new("Factorials as integrals", "The integral of x^3 e^(-x) over the half-line is 3! = 6.", "ask", "integrate x^3 e^(-x) from 0 to infinity"),
        new("Cubic with three roots", "Exact roots found from rational candidates.", "ask", "solve x^3 - 6x^2 + 11x - 6 = 0"),
        new("Irrational roots", "Square roots stay exact.", "ask", "solve x^2 - 2x - 1 = 0"),
        new("Cyclotomic factors", "x^12 - 1 splits into six irreducible factors.", "ask", "factor x^12 - 1"),
        new("A famous limit", "sin x / x tends to 1 at 0.", "ask", "limit sin(x)/x as x -> 0"),
        new("Limit at infinity", "The compound-interest limit gives e.", "ask", "limit (1 + 1/x)^x as x -> infinity"),
        new("Taylor series", "e^x around 0 up to x^5.", "ask", "taylor series of e^x at 0 to order 5"),
        new("Matrix", "Determinant, inverse, eigenvalues, rank and more at once.", "ask", "[[2, 1], [1, 2]]"),
        new("Singular matrix", "Rank 2 of 3, no inverse.", "ask", "rank [[1, 2, 3], [4, 5, 6], [7, 8, 9]]"),
        new("Statistics", "Mean, median, quartiles, variance and standard deviation of a data set.", "ask", "statistics 2, 4, 4, 4, 5, 5, 7, 9"),
        new("A trigonometric identity", "cos^4 x - sin^4 x collapses to a double angle.", "ask", "simplify cos(x)^4 - sin(x)^4"),
        new("Triple angle", "sin 3x as a polynomial in sin x and cos x.", "ask", "expand sin(3x)"),
        new("Power to multiple angles", "sin^4 x as a sum of cosines of multiple angles.", "ask", "reduce sin(x)^4"),
        new("Chain rule twice", "A nested composition.", "ask", "derivative of sin(e^(x^2))"),
        new("Damped oscillation", "An envelope and the oscillation it bounds.", "ask", "plot e^(-x/4) sin(3x), e^(-x/4), -e^(-x/4) from 0 to 12"),
        new("Big exact numbers", "Large integers and fractions without rounding.", "ask", "2^100 / 3^20"),
        new("Build an expression in C#", "Operators on expressions, typeset result.", "nb",
            "var f = x * x * Expression.Sin(x);\nf.Differentiate(x)"),
        new("Parse inside a cell", "P(\"...\") uses the formula-line parser.", "nb",
            "var g = P(\"e^x cos x\");\ng.Integrate(x)"),
        new("Solve and print", "Console output appears below the cell.", "nb",
            "var r = new EquationSolver().Solve(P(\"x^3 - 6x^2 + 11x - 6\"), x);\nforeach (var s in r.Solutions) Console.WriteLine($\"x = {s}\");\nr"),
        new("Worked steps in C#", "Steps.Capture records the derivation.", "nb",
            "var s = Steps.Capture(() => P(\"x^3 sin x\").Differentiate(x));\nforeach (var step in s.Steps) Console.WriteLine(step.Description);\ns.Value"),
    ];
}
