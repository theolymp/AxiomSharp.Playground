using AxiomSharp.Calculus;
using AxiomSharp.Combinatorics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using AxiomSharp.LinearAlgebra;
using AxiomSharp.NumericalAnalysis;

namespace AxiomPlayground.Engine;

public sealed partial class QueryEngine
{
    private static Matrix<Rational>? RationalEntries(Matrix m)
    {
        var entries = new Rational[m.Rows, m.Columns];
        for (int i = 0; i < m.Rows; i++)
            for (int j = 0; j < m.Columns; j++)
            {
                if (m[i, j].Simplify() is not ConstantExpression c) return null;
                entries[i, j] = c.Value;
            }
        return new Matrix<Rational>(entries);
    }

    private static void AddRationalEigenvalues(List<Pod> pods, List<StepView> steps, Matrix<Rational> m, bool showSteps)
    {
        var captured = Steps.Capture(() =>
        {
            var system = m.Eigen();
            return (System: system, Others: system.NonRationalEigenvalues());
        });
        var (rational, others) = captured.Value;
        static string Times(int k) => k > 1 ? $@"\ (\text{{multiplicity }} {k})" : "";
        var values = rational.Eigenspaces.OrderByDescending(e => e.Value)
            .Select(e => $@"\lambda = {Expression.Constant(e.Value).ToLatex()}{Times(e.AlgebraicMultiplicity)}").ToList();
        bool approximate = false;
        var decimals = new List<string>();
        foreach (var e in others)
        {
            double re = e.Approximation.Re.ToDouble(), im = e.Approximation.Im.ToDouble();
            string unit = Math.Abs(im) == 1 ? "i" : $"{Format(Math.Abs(im))} i";
            string number = e.Approximation.Im.IsZero ? Format(re)
                : re == 0 ? (im < 0 ? "-" : "") + unit
                : Format(re) + (im < 0 ? " - " : " + ") + unit;
            if (e.IsExact || e.IsClosedForm)
            {
                values.Add($@"\lambda = {e.Value.ToLatex()}{Times(e.AlgebraicMultiplicity)}");
                decimals.Add($@"\lambda \approx {number}");
            }
            else
            {
                approximate = true;
                values.Add($@"\lambda \approx {number}{Times(e.AlgebraicMultiplicity)}");
            }
        }
        pods.Add(Pod.Math("Eigenvalues", string.Join(@",\quad ", values)));
        if (decimals.Count > 0) pods.Add(Pod.Math("Numerical values", string.Join(@",\quad ", decimals)));
        if (approximate)
            pods.Add(Pod.Note("Approximations", "Values written with \u2248 are roots without a closed form here; they are computed with a guaranteed error bound."));
        if (showSteps) steps.AddRange(captured.Steps.Select(ToView));
    }

    private QueryResult Recurrence(string input, Intent intent)
    {
        var term = ParseTerm(intent.Operands[0]);
        string index = intent.Variable!, bound = intent.Lower!;
        var names = term.GetVariables();
        if (!names.Contains(index) || !names.Contains(bound) || index == bound)
            throw new InputException($"The summand needs the summation index {index} and the letter {bound}, for example: recurrence binom(n,k)^2 (or ... over j in m).");
        SumRecurrence? found;
        Derivation steps;
        try
        {
            var captured = Steps.Capture(() => FiniteSums.Telescope(term, Expression.Variable(index), Expression.Variable(bound)));
            found = captured.Value;
            steps = captured.Steps;
        }
        catch (ArgumentException ex)
        {
            throw new InputException($"No recurrence here. {ex.Message.TrimEnd('.')}.");
        }
        if (found is null)
            throw new InputException("AxiomSharp found no recurrence of order 3 or less. The summand must be a product of polynomials, powers and "
                + $"factorials or binomial coefficients that vanishes outside a finite range of {index}.");

        var n = Expression.Variable(bound);
        var parts = new List<string>();
        for (int j = 0; j <= found.Order; j++)
        {
            var c = found.Coefficients[j].ToExpression(n).Simplify();
            if (c.IsZero) continue;
            string shifted = j == 0 ? $"S({bound})" : $"S({bound} + {j})";
            parts.Add($@"\left({c.ToLatex()}\right) {shifted}");
        }
        string sum = $@"S({bound}) = \sum_{{{index}}} {ExpressionDisplay.Operand(term)}";
        var pods = new List<Pod>
        {
            Pod.Math("Sum", sum),
            Pod.Math($"Recurrence of order {found.Order}", string.Join(" + ", parts) + " = 0"),
            Pod.Math("Valid for", $@"{bound} \ge {found.ValidFrom}"),
            Pod.Math("Certificate", $"R({bound}, {index}) = {found.Certificate.ToLatex()}"),
            Pod.Note("Method", $"Creative telescoping: the sum runs over all integers {index}, with 1/m! = 0 for negative m."),
        };
        AddSteps(pods, steps);
        return WithFactorialSigns(Card(input, intent, sum, pods));
    }

    private const int MaxDimensions = 6, BoxPoints = 512;

    private QueryResult BoxIntegral(string input, Intent intent)
    {
        var f = _parser.Parse(intent.Operands[0]);
        int dimensions = (intent.Operands.Count - 1) / 3;
        if (dimensions > MaxDimensions) throw new InputException($"A box integral has at most {MaxDimensions} variables.");
        var names = Enumerable.Range(0, dimensions).Select(i => intent.Operands[1 + 3 * i]).ToList();
        var letters = f.GetVariables().Order().ToList();
        if (names.All(n => n.Length == 0))
        {
            // sides without names belong to the letters of the integrand in alphabetical order, padded with x, y, z
            if (letters.Count > dimensions) throw new InputException("The box needs one side for each variable of the integrand.");
            names = letters.Concat(new[] { "x", "y", "z", "u", "v", "w" }.Except(letters)).Take(dimensions).Order().ToList();
        }
        if (names.Distinct().Count() != names.Count || letters.Except(names).Any())
            throw new InputException("Give one range for each variable of the integrand, for example: integrate x y over x in [0,1], y in [0,2].");

        Rational Limit(string text) => _parser.Parse(text).Simplify() is ConstantExpression c
            ? c.Value : throw new InputException("The limits of a box are rational numbers.");
        var lower = Enumerable.Range(0, dimensions).Select(i => Limit(intent.Operands[2 + 3 * i])).ToArray();
        var upper = Enumerable.Range(0, dimensions).Select(i => Limit(intent.Operands[3 + 3 * i])).ToArray();
        var variables = names.Select(Expression.Variable).ToArray();
        string Tex(Rational r) => Expression.Constant(r).ToLatex();
        string head = string.Concat(Enumerable.Range(0, dimensions).Select(i => $@"\int_{{{Tex(lower[i])}}}^{{{Tex(upper[i])}}} "))
            + ExpressionDisplay.Operand(f) + string.Concat(names.AsEnumerable().Reverse().Select(n => $@"\,d{n}"));

        var estimate = AxiomSharp.NumericalAnalysis.NumericalIntegration.QuasiMonteCarloIntegration(f, variables, lower, upper, BoxPoints);
        double middle = estimate.Value.ToDouble(), error = estimate.Error.ToDouble();

        var pods = new List<Pod>();
        Derivation? steps = null;
        try
        {
            var captured = Steps.Capture(() =>
            {
                var g = f;
                for (int i = dimensions - 1; i >= 0; i--)
                    g = Integration.Integrate(g, variables[i], Expression.Constant(lower[i]), Expression.Constant(upper[i])).Simplify();
                return g;
            });
            var value = captured.Value;
            // shown only when it agrees with the estimate: iterated antiderivatives can go wrong across special functions
            if (TryDouble(value) is { } exact && Math.Abs(exact - middle) <= 20 * error + 0.01 * Math.Abs(middle) + 1e-9)
            {
                pods.Add(Pod.Math("Exact value (iterated integral)", $"{head} = {value.ToLatex()}"));
                AddNumeric(pods, value);
                steps = captured.Steps;
            }
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or InvalidOperationException or ArithmeticException) { /* numerical value only */ }

        pods.Add(Pod.Math("Quasi-Monte Carlo estimate",
            $@"I \approx {Format(middle)},\quad \text{{standard error}} \approx {Format(error)}"));
        pods.Add(Pod.Note("Method", $"{estimate.FunctionEvaluations} evaluations at randomly shifted Halton points (fixed seed)."));
        if (steps is not null) AddSteps(pods, steps);
        return Card(input, intent, head, pods);
    }
}
