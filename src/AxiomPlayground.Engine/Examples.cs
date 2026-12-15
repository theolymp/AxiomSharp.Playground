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
