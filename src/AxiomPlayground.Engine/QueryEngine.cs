using System.Globalization;
using AxiomSharp.Calculus;
using AxiomSharp.Combinatorics;
using AxiomSharp.LinearAlgebra;
using AxiomSharp.NumericalAnalysis;
using AxiomSharp.Statistics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomPlayground.Engine;

/// <summary>A request the formula line cannot serve; the message is shown to the user as it is.</summary>
internal sealed class InputException(string message) : Exception(message);

/// <summary>Runs a formula-line query: detects the intent, parses, calls AxiomSharp and assembles result pods.</summary>
public sealed partial class QueryEngine(IFormulaParser? parser = null)
{
    private readonly IFormulaParser _parser = parser ?? FormulaParsers.Default;

    public QueryResult Run(string input)
    {
        input ??= "";
        if (string.IsNullOrWhiteSpace(input))
            return new QueryResult(input, null, null, [], "Type a formula or a request, for example: integrate x^2 sin x");
        var intent = IntentDetector.Detect(input);
        try
        {
            return Execute(input, intent);
        }
        catch (InputException ex)
        {
            return new QueryResult(input, intent, null, [], ex.Message);
        }
        catch (FormulaSyntaxException ex)
        {
            return new QueryResult(input, intent, null, [], $"Could not read the formula: {ex.Message}");
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return new QueryResult(input, intent, null, [], $"AxiomSharp could not do this: {ex.Message}");
        }
    }

    /// <summary>
    /// Cooperative variant of <see cref="Run"/>: yields to the host before and after the computation (UI repaint, Stop
    /// click), honours <paramref name="budget"/> before it starts, and reports a budget that ran out meanwhile instead of
    /// the result. The computation itself runs on the calling thread and cannot be interrupted.
    /// </summary>
    public async Task<QueryResult> RunAsync(string input, RunBudget budget, Func<string, QueryResult>? run = null)
    {
        await Task.Delay(1);
        if (budget.Stopped is { } early) return new QueryResult(input, null, null, [], early);
        var result = (run ?? Run)(input);
        await Task.Delay(1);
        return budget.Stopped is { } late && !result.IsError ? new QueryResult(input, result.Intent, null, [], late) : result;
    }

    private QueryResult Execute(string input, Intent intent) => intent.Kind switch
    {
        IntentKind.Differentiate => Differentiate(input, intent),
        IntentKind.Integrate => Integrate(input, intent),
        IntentKind.Solve => Solve(input, intent),
        IntentKind.System => EquationSystem(input, intent),
        IntentKind.Plot => Plot(input, intent),
        IntentKind.Factor => Factor(input, intent),
        IntentKind.Expand => Transform(input, intent, "Expanded form", e => HasTrig(e) ? e.TrigExpand() : e.Expand().Simplify()),
        IntentKind.Simplify => Transform(input, intent, "Simplified form", e => HasTrig(e) ? e.TrigSimplify() : e.Simplify()),
        IntentKind.Limit => Limit(input, intent),
        IntentKind.Matrix => MatrixQuery(input, intent),
        IntentKind.Statistics => Describe(input, intent),
        IntentKind.Series => Series(input, intent),
        IntentKind.Reduce => Transform(input, intent, "Sum of multiple angles", e => e.TrigReduce()),
        IntentKind.Ode => Ode(input, intent),
        IntentKind.Sum => Sum(input, intent),
        IntentKind.Product => Product(input, intent),
        IntentKind.MatrixArithmetic => MatrixArithmeticQuery(input, intent),
        IntentKind.Bode => BodeQuery(input, intent),
        IntentKind.StepResponse => StepQuery(input, intent),
        IntentKind.SlopeField => SlopeFieldQuery(input, intent),
        IntentKind.Phase => PhaseQuery(input, intent),
        IntentKind.Karnaugh => KarnaughQuery(input, intent),
        IntentKind.Graph => GraphQuery(input, intent),
        IntentKind.Surface or IntentKind.Contour => HeightQuery(input, intent),
        IntentKind.VectorField => VectorFieldQuery(input, intent),
        IntentKind.Recurrence => Recurrence(input, intent),
        IntentKind.BoxIntegral => BoxIntegral(input, intent),
        IntentKind.Unsupported => new QueryResult(input, intent, null, [], intent.Operands[0]),
        _ => Evaluate(input, intent),
    };

    // ---- operations ------------------------------------------------------------------------------------------

    private QueryResult Limit(string input, Intent intent)
    {
        var f = _parser.Parse(intent.Operands[0]);
        var v = ChooseVariable(f, intent.Variable);
        string point = intent.Upper ?? "0";
        // a trailing + or - asks for a one-sided limit: x -> 0+ from the right, x -> 0- from the left
        var direction = LimitDirection.Both;
        int sign = InfinitySign(point);
        if (sign == 0 && point.Length > 1 && point[^1] is '+' or '-')
        {
            direction = point[^1] == '+' ? LimitDirection.Right : LimitDirection.Left;
            point = point[..^1].Trim();
        }
        string pointTex = sign > 0 ? @"\infty" : sign < 0 ? @"-\infty" : _parser.Parse(point).ToLatex()
            + (direction == LimitDirection.Right ? "^{+}" : direction == LimitDirection.Left ? "^{-}" : "");
        string head = $@"\lim_{{{v.Name} \to {pointTex}}} {f.ToLatex()}";
        var solution = Steps.Capture(() =>
        {
            if (sign != 0) return Limits.LimitAtInfinity(f, v, sign);
            return _parser.Parse(point).Simplify() is ConstantExpression c
                ? Limits.Limit(f, v, c.Value, direction)
                : throw new ArgumentException("The limit point must be a rational number or infinity.");
        });
        var r = solution.Value;
        var pods = new List<Pod>();
        if (!r.Exists) pods.Add(Pod.Note("Limit", "The limit does not exist" + (direction == LimitDirection.Both ? " (the one-sided limits may differ: try x -> a+ or x -> a-)." : ".")));
        else if (r.Infinity != 0) pods.Add(Pod.Math("Limit", $@"{head} = {(r.Infinity > 0 ? @"\infty" : @"-\infty")}"));
        else
        {
            var value = r.Symbolic ?? Expression.Constant(r.Value!.Value);
            // IsExact speaks of the decimal value; an irrational limit such as e has its exact term in Symbolic
            bool exact = r.IsExact || (r.Symbolic is not null && Exactness.Of(r.Symbolic) != Precision.Rounded);
            pods.Add(Pod.Math("Limit", $"{head} {(exact ? "=" : @"\approx")} {value.ToLatex()}"));
            AddNumeric(pods, value);
        }
        if (r.Method != LimitMethod.None) pods.Add(Pod.Note("Method", r.Description));
        AddSteps(pods, solution.Steps);
        return Card(input, intent, head, pods);
    }

    private Matrix ParseMatrix(string text)
    {
        var inner = text.Trim()[1..^1];
        var rows = new List<Expression[]>();
        int depth = 0, start = -1;
        for (int i = 0; i < inner.Length; i++)
        {
            char ch = inner[i];
            if (ch == '[' && depth++ == 0) start = i + 1;
            else if (ch == ']' && --depth == 0) rows.Add(SplitTop(inner[start..i]).Select(s => _parser.Parse(s).Simplify()).ToArray());
            else if (ch == '(') depth++;
            else if (ch == ')') depth--;
        }
        if (rows.Count == 0 || rows.Any(r => r.Length != rows[0].Length))
            throw new InputException("Every row of the matrix needs the same number of entries.");
        return new Matrix(rows.ToArray());
    }

    // splits at commas that are not inside parentheses
    private static IEnumerable<string> SplitTop(string s)
    {
        int depth = 0, start = 0;
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] == '(') depth++;
            else if (s[i] == ')') depth--;
            else if (s[i] == ',' && depth == 0) { yield return s[start..i]; start = i + 1; }
        }
        yield return s[start..];
    }

    internal static string MatrixLatex(Matrix m)
    {
        var rows = Enumerable.Range(0, m.Rows).Select(i => string.Join(" & ", Enumerable.Range(0, m.Columns).Select(j => m[i, j].Simplify().ToLatex())));
        return @"\begin{pmatrix} " + string.Join(@" \\ ", rows) + @" \end{pmatrix}";
    }

    private QueryResult MatrixArithmeticQuery(string input, Intent intent)
    {
        var evaluator = new MatrixArithmetic(_parser, ParseMatrix);
        var captured = Steps.Capture(() => evaluator.Evaluate(intent.Operands[0]));
        var (value, head) = captured.Value;
        if (intent.Upper is not null)
        {
            if (value is not Matrix computed) throw new InputException("Eigenvalues and the characteristic polynomial need a matrix.");
            return AnalyseMatrix(input, intent, computed, head);
        }
        var pods = new List<Pod>();
        if (value is Matrix m) pods.Add(Pod.Math("Result", $"{head} = {MatrixLatex(m)}"));
        else
        {
            pods.Add(Pod.Math("Result", $"{head} = {value.ToLatex()}"));
            AddNumeric(pods, value);
        }
        if (evaluator.SymbolicInverse) pods.Add(Pod.Note("Condition", "Valid where the determinant of every inverted matrix is not 0."));
        AddSteps(pods, captured.Steps);
        return Card(input, intent, head, pods);
    }

    private QueryResult MatrixQuery(string input, Intent intent)
    {
        var m = ParseMatrix(intent.Operands[0]);
        return AnalyseMatrix(input, intent, m, MatrixLatex(m));
    }

    private QueryResult AnalyseMatrix(string input, Intent intent, Matrix m, string head)
    {
        string a = MatrixLatex(m);
        string hint = intent.Upper ?? "";
        var pods = new List<Pod> { Pod.Math("Matrix", head == a ? $@"A = {a}" : $@"A = {head} = {a}") };
        var steps = new List<StepView>();
        if (m.Rows == m.Columns)
        {
            var det = Steps.Capture(() => m.Determinant);
            var d = det.Value.Simplify();
            pods.Add(Pod.Math("Determinant", $@"\det A = {d.ToLatex()}"));
            if (hint.Contains("det", StringComparison.Ordinal)) steps.AddRange(det.Steps.Select(ToView));
            if (!d.IsZero)
            {
                var inv = Steps.Capture(() => m.Inverse);
                pods.Add(Pod.Math("Inverse", $@"A^{{-1}} = {MatrixLatex(inv.Value)}"));
                if (hint.Contains("inv", StringComparison.Ordinal)) steps.AddRange(inv.Steps.Select(ToView));
            }
            else pods.Add(Pod.Note("Inverse", "The matrix is singular (determinant 0), so it has no inverse."));
            var lambda = Expression.Variable("lambda");
            var p = Decompositions.CharacteristicPolynomial(m, "lambda").Expand().Simplify();
            pods.Add(Pod.Math("Characteristic polynomial", $@"\det(A - \lambda I) = {p.ToLatex()}"));
            if (RationalEntries(m) is { } exact) AddRationalEigenvalues(pods, steps, exact, hint.Contains("eigen", StringComparison.Ordinal));
            else
            {
                var eig = Steps.Capture(() => new EquationSolver().Solve(p, lambda));
                if (!eig.Value.Solutions.IsEmpty)
                    pods.Add(Pod.Math("Eigenvalues", string.Join(@",\quad ", eig.Value.Solutions.Select(s => $@"\lambda = {s.ToLatex()}"))));
                else pods.Add(Pod.Note("Eigenvalues", "The solver found no closed form for the roots of the characteristic polynomial."));
                if (hint.Contains("eigen", StringComparison.Ordinal)) steps.AddRange(eig.Steps.Select(ToView));
            }
        }
        else if (hint.Contains("det", StringComparison.Ordinal) || hint.Contains("inv", StringComparison.Ordinal)
            || hint.Contains("eigen", StringComparison.Ordinal) || hint.Contains("characteristic", StringComparison.Ordinal))
            pods.Add(Pod.Note("Not defined", $"Determinant, inverse and eigenvalues need a square matrix; this one is {m.Rows} x {m.Columns}."));
        pods.Add(Pod.Math("Rank", $@"\operatorname{{rank}} A = {m.Rank.ToLatex()}"));
        pods.Add(Pod.Math("Reduced row echelon form", MatrixLatex(m.Rref())));
        pods.Add(Pod.Math("Transpose", $@"A^{{T}} = {MatrixLatex(m.Transpose())}"));
        if (steps.Count > 0) pods.Add(Pod.Worked("Worked steps", steps));
        return Card(input, intent, head, pods);
    }

    private QueryResult Describe(string input, Intent intent)
    {
        var text = intent.Operands[0].Trim().Trim('[', ']', '{', '}', '(', ')');
        var data = text.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .SelectMany(part => part.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Select(s => _parser.Parse(s).Simplify() is ConstantExpression c ? c.Value : throw new ArgumentException($"'{s}' is not a number."))
            .ToList();
        if (data.Count < 2) throw new ArgumentException("Give at least two numbers, separated by commas.");
        string Tex(Rational r) => Expression.Constant(r).ToLatex();
        string Root(Rational v) => _parser.Parse($"sqrt({v})").Simplify().ToLatex();
        var sv = DescriptiveStatistics.Variance(data);
        var pv = DescriptiveStatistics.Variance(data, sample: false);
        var mode = DescriptiveStatistics.Mode(data);
        var mean = DescriptiveStatistics.Mean(data);
        var pods = new List<Pod>
        {
            Pod.Math("Data", $@"n = {data.Count},\quad \min = {Tex(data.Min())},\quad \max = {Tex(data.Max())},\quad \Sigma = {Tex(data.Aggregate(Rational.Zero, (s, x) => s + x))}"),
            Pod.Math("Mean", $@"\bar x = {Tex(mean)}" + (mean.Denominator != 1 ? $@" \approx {Format(mean.ToDouble())}" : "")),
            Pod.Math("Median and quartiles", $@"Q_1 = {Tex(DescriptiveStatistics.FirstQuartile(data))},\quad \tilde x = {Tex(DescriptiveStatistics.Median(data))},\quad Q_3 = {Tex(DescriptiveStatistics.ThirdQuartile(data))}"),
            Pod.Math("Variance", $@"s^2 = {Tex(sv)}\ \text{{(sample)}},\quad \sigma^2 = {Tex(pv)}\ \text{{(population)}}"),
            Pod.Math("Standard deviation", $@"s = {Root(sv)} \approx {Format(Math.Sqrt(sv.ToDouble()))},\quad \sigma = {Root(pv)} \approx {Format(Math.Sqrt(pv.ToDouble()))}"),
        };
        if (mode.Count < data.Distinct().Count())
            pods.Add(Pod.Math(mode.Count == 1 ? "Mode" : "Modes", string.Join(@",\ ", mode.Select(Tex))));
        return Card(input, intent, $@"\{{{string.Join(", ", data.Select(Tex))}\}}", pods);
    }

    private QueryResult Series(string input, Intent intent)
    {
        var f = _parser.Parse(intent.Operands[0]);
        var v = ChooseVariable(f, intent.Variable);
        var a = _parser.Parse(intent.Upper ?? "0").Simplify();
        int order = intent.Lower is { } o && int.TryParse(o, out var n) ? Math.Clamp(n, 0, 20) : 5;
        var solution = Steps.Capture(() => DifferentialCalculus.TaylorSeries(f, v, a, order));
        var poly = solution.Value;
        string around = a is ConstantExpression { Value.IsZero: true } ? "" : $" around {v.Name} = ${a.ToLatex()}$";
        var pods = new List<Pod>
        {
            Pod.Math($"Taylor polynomial of order {order}", $@"{f.ToLatex()} = {poly.ToLatex()} + O\left(({(a is ConstantExpression { Value.IsZero: true } ? v.Name : $"{v.Name} - {a.ToLatex()}")})^{{{order + 1}}}\right)"),
        };
        if (around.Length > 0) pods.Add(Pod.Note("Expansion point", $"Expanded{around}."));
        AddSteps(pods, solution.Steps);
        return Card(input, intent, $@"\text{{series of }} {f.ToLatex()}", pods);
    }

    private const int MaxTerms = 10000, MaxSymbolicTerms = 200;

    private QueryResult Sum(string input, Intent intent)
    {
        string text = intent.Operands[0];
        if (text.Contains("..", StringComparison.Ordinal) || text.Contains('…'))
            throw new InputException("Give the general term, not dots: sum k from k = 1 to 100.");
        var term = ParseTerm(text);
        var names = term.GetVariables();
        string name = intent.Variable ?? new[] { "n", "k", "i", "j", "m" }.FirstOrDefault(names.Contains)
            ?? (names.Count == 1 ? names.First() : names.IsEmpty ? "n" : throw new InputException("Say which variable is summed, for example: sum ... from k = 1 to 10."));
        var v = Expression.Variable(name);
        int from = IntegerBound(intent.Lower!);
        string Head(string upper) => $@"\sum_{{{name}={from}}}^{{{upper}}} {ExpressionDisplay.Operand(term)}";

        if (InfinitySign(intent.Upper!) == 0 && SymbolicBound(intent.Upper!, name) is { } last)
            return ClosedFormSum(input, intent, term, name, from, last, Head(last.ToLatex()));

        if (InfinitySign(intent.Upper!) > 0)
        {
            if (names.Any(n => n != name)) throw new InputException("An infinite sum may only contain the summation variable.");
            string head = Head(@"\infty");
            try { TermAt(term, name, from); }
            catch (DivideByZeroException) { throw new InputException($"The term is not defined at {name} = {from}; start the sum later."); }
            var test = SeriesAnalysis.Test(term, v, from);
            var pods = new List<Pod>();
            if (test.Convergence == Convergence.Divergent)
                pods.Add(Pod.Note("Series", $"The series diverges ({test.Description})."));
            else
            {
                var solution = Steps.Capture(() => SeriesAnalysis.Sum(term, v, from));
                if (solution.Value is { } value)
                {
                    pods.Add(Pod.Math("Sum of the series", $"{head} = {value.ToLatex()}"));
                    AddNumeric(pods, value);
                }
                else pods.Add(Pod.Note("Sum of the series", test.Convergence == Convergence.Convergent
                    ? "The series converges, but no closed form is known for its sum."
                    : "No closed form is known, and convergence could not be decided."));
                if (test.Convergence == Convergence.Convergent)
                    pods.Add(Pod.Note("Convergence", $"{(test.Absolute ? "Absolutely convergent" : "Convergent")} ({test.Description})."));
                AddSteps(pods, solution.Steps);
            }
            return WithFactorialSigns(Card(input, intent, head, pods));
        }

        int to = IntegerBound(intent.Upper!);
        string finite = Head(to.ToString(CultureInfo.InvariantCulture));
        long count = Math.Max(0L, (long)to - from + 1);
        bool symbolic = names.Any(n => n != name);
        if (count > (symbolic ? MaxSymbolicTerms : MaxTerms))
            throw new InputException($"The formula line adds at most {(symbolic ? MaxSymbolicTerms : MaxTerms)} terms{(symbolic ? " with other letters in them" : "")}.");
        Rational numbers = Rational.Zero;
        Expression rest = Expression.Constant(Rational.Zero);
        for (int i = 0; i < count; i++)
        {
            int k = from + i;
            Expression t;
            try { t = TermAt(term, name, k); }
            catch (DivideByZeroException) { throw new InputException($"The term is not defined at {name} = {k}."); }
            if (t is ConstantExpression c) numbers += c.Value;
            else rest = (rest + t).Simplify();
        }
        var total = rest is ConstantExpression { Value.IsZero: true } ? Expression.Constant(numbers) : (rest + Expression.Constant(numbers)).Simplify();
        var result = new List<Pod> { Pod.Math("Sum", $"{finite} = {total.ToLatex()}") };
        AddNumeric(result, total);
        result.Add(Pod.Note("Method", $"Added exactly, term by term ({count} {(count == 1 ? "term" : "terms")})."));
        return WithFactorialSigns(Card(input, intent, finite, result));
    }

    /// <summary>An upper bound such as n or n - 1 (a letter other than the index plus a whole number), or null for a number.</summary>
    private Expression? SymbolicBound(string text, string index)
    {
        var bound = _parser.Parse(text).Simplify();
        var letters = bound.GetVariables();
        if (letters.IsEmpty) return null;
        if (letters.Count != 1 || letters.Contains(index)
            || (bound - Expression.Variable(letters.First())).Expand().Simplify() is not ConstantExpression { Value.Denominator: var d } || d != 1)
            throw new InputException("A symbolic upper bound is a letter other than the summation variable, possibly plus a whole number: n or n - 1.");
        return bound;
    }

    private const int MaxOffset = 1000;

    private const string CoveredSums = "Closed forms exist here for polynomials in the summation variable, powers such as 2^k or x^k "
        + "and their products with polynomials, telescoping sums such as 1/(k(k+1)) or k k!, and sines and cosines such as sin(a k) or k cos(k).";

    // stands for the upper bound while the library computes, so that the same letter in the term stays a parameter
    private const string UpperName = "q_upper";

    private QueryResult ClosedFormSum(string input, Intent intent, Expression term, string name, int from, Expression last, string head)
    {
        if (Math.Abs((long)from) > MaxOffset)
            throw new InputException($"With a symbolic upper bound the sum starts between -{MaxOffset} and {MaxOffset}.");
        // factorials that hold the index and the bound, as in binom(n, k): a definite sum, where the bound is part of the term
        var boundName = last.GetVariables().First();
        bool definite = HasMixedFactorial(term, name, boundName);
        if (definite && last is not VariableExpression)
            throw new InputException($"A sum of binomial coefficients in {boundName} runs up to {boundName} itself, for example: sum binom(n,k) from k = 0 to n.");
        var upper = definite ? (VariableExpression)last : Expression.Variable(UpperName);
        bool parameters = term.GetVariables().Any(n => n != name && !(definite && n == boundName));
        ClosedSum? sum;
        Derivation steps;
        try
        {
            var captured = Steps.Capture(() => FiniteSums.ClosedForm(term, Expression.Variable(name), from, upper));
            sum = captured.Value;
            steps = captured.Steps;
        }
        catch (ArgumentException ex)
        {
            throw new InputException($"There is no closed form here. {ex.Message}.");
        }
        if (sum is null)
        {
            if (definite) throw new InputException($"AxiomSharp has no closed form for this sum. A recurrence may exist: try recurrence {intent.Operands[0]}.");
            if (parameters) throw NoClosedForm();
            return ZTransformSum(input, intent, term, name, from, last, head);
        }
        CheckAgainstTerms(sum, term, name, from, definite ? boundName : null);

        var bound = boundName;
        Expression AtBound(Expression value)
        {
            if (definite) return value;
            var moved = value.Substitute(UpperName, last);
            return last is VariableExpression ? moved : moved.Simplify();
        }
        var total = AtBound(sum.Value);
        var pods = new List<Pod> { Pod.Math("Closed form", $"{head} = {(parameters || definite ? total.ToLatex() : Factored(total, bound))}") };

        // a base without letters, such as sqrt(2), never equals 1
        var cases = sum.Exceptions.Where(c => c.Bases.All(b => !b.GetVariables().IsEmpty)).ToList();
        var bases = cases.SelectMany(c => c.Bases).Distinct().ToList();
        var offset = (last - Expression.Variable(bound)).Simplify();
        var lowest = (Expression.Constant(new Rational(sum.ValidFrom)) - offset).Simplify();
        var conditions = new List<string> { $@"{bound} \ge {lowest.ToLatex()}" };
        conditions.AddRange(bases.Select(b => $@"{b.ToLatex()} \ne 1"));
        var denominators = new List<Expression>();
        Denominators(total, denominators);
        conditions.AddRange(denominators.Distinct()
            .Where(d => d is not FunctionExpression { FunctionName: "factorial" })
            .Where(d => !bases.Any(b => d.Equals((b - 1).Simplify()) || d.Equals(b - 1)))
            .Select(d => $@"{d.ToLatex()} \ne 0"));
        pods.Add(Pod.Math("Valid for", string.Join(@",\quad ", conditions)));

        foreach (var c in cases)
        {
            var when = c.Bases.Select(b => $"{b.ToLatex()} = 1").Concat(bases.Except(c.Bases).Select(b => $@"{b.ToLatex()} \ne 1"));
            pods.Add(Pod.Math("Special case", $@"{string.Join(@",\ ", when)}:\quad {head} = {AtBound(c.Value).ToLatex()}"));
        }
        foreach (var c in sum.AngleCases)
        {
            var when = c.Frequencies.Select(f => $@"{f.ToLatex()} \in 2\pi\mathbb{{Z}}");
            pods.Add(Pod.Math("Special case", $@"{string.Join(@",\ ", when)}:\quad {head} = {AtBound(c.Value).ToLatex()}"));
        }
        if (parameters)
            pods.Add(Pod.Note("Parameters", $"Letters other than {name} are parameters. The formula holds for values at which every term is defined."));
        pods.Add(Pod.Note("Method", "Exact summation by AxiomSharp: Faulhaber's formula, geometric and trigonometric summation, Gosper's algorithm, binomial identities or creative telescoping."));
        AddSteps(pods, steps);
        return WithFactorialSigns(Card(input, intent, head, pods));
    }

    private static bool HasMixedFactorial(Expression e, string index, string bound)
        => (e is FunctionExpression { FunctionName: "factorial" } f && f.Argument.GetVariables() is var v && v.Contains(index) && v.Contains(bound))
            || e.GetChildren().Any(c => HasMixedFactorial(c, index, bound));

    private static InputException NoClosedForm() => new($"AxiomSharp has no closed form for this sum with a symbolic upper bound. {CoveredSums}");

    // without parameters the closed form is shown only if it agrees with adding the terms one by one
    private static void CheckAgainstTerms(ClosedSum sum, Expression term, string name, int from, string? bound)
    {
        if (term.GetVariables().Any(n => n != name && n != bound) || sum.ValidFrom > 500) return;
        var direct = Rational.Zero;
        // starts at the empty sum (from - 1) or later, where the library says the formula begins
        for (int m = from - 1; m < sum.ValidFrom + 8; m++)
        {
            if (bound is not null)
            {
                // a definite sum: the terms depend on the upper bound, so each one is added afresh
                if (m < sum.ValidFrom) continue;
                direct = Rational.Zero;
                var at = term.Substitute(bound, Expression.Constant(new Rational(m)));
                for (int k = from; k <= m; k++)
                {
                    if (TermAt(at, name, k) is not ConstantExpression t) return;
                    direct += t.Value;
                }
            }
            else if (m >= from)
            {
                if (TermAt(term, name, m) is not ConstantExpression next) return;
                direct += next.Value;
            }
            if (m >= sum.ValidFrom && TermAt(sum.Value, bound ?? UpperName, m) is ConstantExpression c && c.Value != direct)
                throw new InputException("The closed form AxiomSharp returned did not agree with adding the terms, so it is not shown.");
        }
    }

    // the denominators and bases of negative powers that contain letters: the formula needs them to be non-zero
    private static void Denominators(Expression e, List<Expression> found)
    {
        var d = e switch
        {
            DivideExpression q => q.Right,
            PowerExpression { Exponent: ConstantExpression { Value.Numerator.Sign: < 0 } } p => p.Base,
            _ => null,
        };
        while (d is PowerExpression power && power.Exponent.GetVariables().IsEmpty) d = power.Base;
        if (d is not null && !d.GetVariables().IsEmpty && d.GetVariables().All(n => n.Length == 1)) found.Add(d);
        foreach (var child in e.GetChildren()) Denominators(child, found);
    }

    // a polynomial reads best factored: n(n + 1)/2
    private static string Factored(Expression total, string variable)
    {
        try
        {
            var factored = PolynomialRoots.Factor(total, variable);
            if (factored.IsComplete) return FactoredLatex(factored, variable);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or FormatException) { /* not a polynomial */ }
        return total.ToLatex();
    }

    // Terms FiniteSums does not cover, such as sin(pi k/2). S(m) = a(0) + ... + a(m) solves S(m+1) - S(m) = a(m+1),
    // S(0) = a(0); the library solves this by the Z-transform and checks the solution against the recurrence.
    // A start other than 0 subtracts (or adds) the terms in between.
    private QueryResult ZTransformSum(string input, Intent intent, Expression term, string name, int from, Expression last, string head)
    {
        var v = Expression.Variable(name);
        Rational Value(int k)
        {
            try { return TermAt(term, name, k) is ConstantExpression c ? c.Value : throw NoClosedForm(); }
            catch (DivideByZeroException) { throw NoClosedForm(); }
        }
        var first = Value(0);
        Rational skipped = Rational.Zero;
        for (int k = 0; k < from; k++) skipped += Value(k);
        for (int k = from; k < 0; k++) skipped -= Value(k);

        ZSolution solution;
        Derivation steps;
        try
        {
            var captured = Steps.Capture(() => Transforms.ZTransform.SolveDifferenceEquation(
                [-Rational.One, Rational.One], term.Substitute(name, v + 1).Expand().Simplify(), [first], v,
                Expression.Variable(name == "z" ? "w" : "z")));
            solution = captured.Value;
            steps = captured.Steps;
        }
        catch (Exception ex) when (ex is NotSupportedException or ArgumentException or DivideByZeroException)
        {
            throw NoClosedForm();
        }
        if (!solution.Verified)
            throw new InputException("The closed form AxiomSharp returned did not pass its check, so it is not shown.");

        var total = (solution.Solution - Expression.Constant(skipped)).Expand().Simplify();
        // shown only if it also agrees with adding the terms one by one
        var direct = Rational.Zero;
        int start = Math.Max(from, 0);
        for (int k = from; k < start; k++) direct += Value(k);
        for (int m = start; m < start + 8; m++)
        {
            direct += Value(m);
            if (total.Substitute(name, Expression.Constant(new Rational(m))).Simplify() is not ConstantExpression c || c.Value != direct)
                throw new InputException("The closed form AxiomSharp returned did not agree with adding the terms, so it is not shown.");
        }
        var bound = last.GetVariables().First();
        total = total.Substitute(name, last).Expand().Simplify();
        string result = Factored(total, bound);

        var pods = new List<Pod>
        {
            Pod.Math("Closed form", $"{head} = {result}"),
            Pod.Note("Method", $"The partial sums S({name}) satisfy S({name} + 1) - S({name}) = a({name} + 1); "
                + "solved with the Z-transform and checked against this recurrence."),
        };
        var lowest = (Expression.Constant(new Rational(Math.Max(from, 0))) - (last - Expression.Variable(bound))).Simplify();
        pods.Add(Pod.Math("Valid for", $@"{bound} \ge {lowest.ToLatex()}"));
        AddSteps(pods, steps);
        return Card(input, intent, head, pods);
    }

    private const int MaxFactors = 1000, MaxSymbolicFactors = 30, MaxProductBits = 20000;

    private QueryResult Product(string input, Intent intent)
    {
        // gamma values in results are evaluated by AdvancedFunctions
        AxiomSharp.AdvancedFunctions.SpecialFunctionRegistration.EnsureRegistered();
        string text = intent.Operands[0];
        if (text.Contains("..", StringComparison.Ordinal) || text.Contains('…'))
            throw new InputException("Give the general factor, not dots: product k from k = 1 to 10.");
        var factor = ParseTerm(text);
        var names = factor.GetVariables();
        string name = intent.Variable ?? new[] { "n", "k", "i", "j", "m" }.FirstOrDefault(names.Contains)
            ?? (names.Count == 1 ? names.First() : names.IsEmpty ? "n" : throw new InputException("Say which variable runs, for example: product ... from k = 1 to 10."));
        int infinity = InfinitySign(intent.Upper!);
        if (infinity < 0) throw new InputException("A product runs upwards: give a whole number, a letter such as n or infinity as the upper bound.");
        int from = IntegerBound(intent.Lower!);
        string shown = ExpressionDisplay.Operand(factor);
        if (factor is AddExpression or SubtractExpression) shown = $@"\left({shown}\right)";
        string Head(string upper) => $@"\prod_{{{name}={from}}}^{{{upper}}} {shown}";
        if (infinity > 0) return InfiniteProductCard(input, intent, factor, name, from, Head(@"\infty"));
        if (SymbolicBound(intent.Upper!, name) is { } last)
            return ClosedFormProduct(input, intent, factor, name, from, last, Head(last.ToLatex()));
        int to = IntegerBound(intent.Upper!);
        long count = Math.Max(0L, (long)to - from + 1);
        bool symbolic = names.Any(n => n != name);
        if (count > (symbolic ? MaxSymbolicFactors : MaxFactors))
            throw new InputException($"The formula line multiplies at most {(symbolic ? MaxSymbolicFactors : MaxFactors)} factors{(symbolic ? " with other letters in them" : "")}.");
        Rational numbers = Rational.One;
        Expression? rest = null;
        for (int i = 0; i < count; i++)
        {
            int k = from + i;
            Expression t;
            try { t = TermAt(factor, name, k); }
            catch (DivideByZeroException) { throw new InputException($"The factor is not defined at {name} = {k}."); }
            if (t is ConstantExpression c) numbers *= c.Value;
            else rest = rest is null ? t : (rest * t).Simplify();
            if (numbers.Numerator.GetBitLength() + numbers.Denominator.GetBitLength() > MaxProductBits)
                throw new InputException("The product has too many digits to show; use a smaller range.");
        }
        var total = rest is null || numbers.IsZero ? Expression.Constant(numbers)
            : numbers == Rational.One ? rest : (Expression.Constant(numbers) * rest).Simplify();
        string head = Head(to.ToString(CultureInfo.InvariantCulture));
        var pods = new List<Pod> { Pod.Math("Product", $"{head} = {total.ToLatex()}") };
        AddNumeric(pods, total);
        pods.Add(Pod.Note("Method", $"Multiplied exactly, factor by factor ({count} {(count == 1 ? "factor" : "factors")})."));
        return WithFactorialSigns(Card(input, intent, head, pods));
    }

    private const string CoveredProducts = "Closed forms exist here for factors that are a rational function of the index "
        + "such as k, 1 - 1/k^2 or (2k - 1)/(2k), times constants and powers such as 2^k.";

    // the factor as written comes first, so that a pole is not cancelled away; unreduced constants such as k + 1/2 need Simplify
    private static T? OrSimplified<T>(Expression factor, Func<Expression, T?> evaluate) where T : class
        => evaluate(factor) ?? evaluate(factor.Simplify());

    private QueryResult ClosedFormProduct(string input, Intent intent, Expression factor, string name, int from, Expression last, string head)
    {
        if (Math.Abs((long)from) > MaxOffset)
            throw new InputException($"With a symbolic upper bound the product starts between -{MaxOffset} and {MaxOffset}.");
        bool parameters = factor.GetVariables().Any(n => n != name);
        ClosedProduct? product;
        Derivation steps;
        try
        {
            var captured = Steps.Capture(() => OrSimplified(factor, f => FiniteProducts.ClosedForm(f, Expression.Variable(name), from, Expression.Variable(UpperName))));
            product = captured.Value;
            steps = captured.Steps;
        }
        catch (ArgumentException ex)
        {
            throw new InputException($"There is no closed form here. {ex.Message.TrimEnd('.')}.");
        }
        if (product is null)
            throw new InputException($"AxiomSharp has no closed form for this product with a symbolic upper bound. {CoveredProducts}");
        CheckAgainstFactors(product, factor, name, from);

        var bound = last.GetVariables().First();
        var total = product.Value.Substitute(UpperName, last);
        if (last is not VariableExpression) total = total.Simplify();
        var pods = new List<Pod> { Pod.Math("Closed form", $"{head} = {total.ToLatex()}") };

        var offset = (last - Expression.Variable(bound)).Simplify();
        var lowest = (Expression.Constant(new Rational(product.ValidFrom)) - offset).Simplify();
        var conditions = new List<string> { $@"{bound} \ge {lowest.ToLatex()}" };
        var denominators = new List<Expression>();
        Denominators(total, denominators);
        // factorials and gamma values are never 0
        conditions.AddRange(denominators.Distinct()
            .Where(d => d is not FunctionExpression && d.GetVariables().Any(n => n != bound))
            .Select(d => $@"{d.ToLatex()} \ne 0"));
        pods.Add(Pod.Math("Valid for", string.Join(@",\quad ", conditions)));
        if (product.ValidFrom > from - 1)
            pods.Add(Pod.Note("Zero factor", $"The factor is 0 at {name} = {product.ValidFrom}, so every product that reaches it is 0."));
        if (parameters)
            pods.Add(Pod.Note("Parameters", $"Letters other than {name} are parameters. The formula holds for values at which every factor is defined and no negative power of 0 occurs."));
        pods.Add(Pod.Note("Method", "Exact multiplication by AxiomSharp: gamma quotients, factorials and Faulhaber's formula for powers."));
        AddSteps(pods, steps);
        return WithFactorialSigns(Card(input, intent, head, pods));
    }

    // without parameters the closed form is compared with the factors multiplied one by one, where it can be computed exactly
    private static void CheckAgainstFactors(ClosedProduct product, Expression factor, string name, int from)
    {
        if (factor.GetVariables().Any(n => n != name) || product.ValidFrom > 500) return;
        var direct = Rational.One;
        for (int m = from - 1; m < product.ValidFrom + 6; m++)
        {
            if (m >= from)
            {
                if (TermAt(factor, name, m) is not ConstantExpression next) return;
                direct *= next.Value;
            }
            if (m >= product.ValidFrom && TermAt(product.Value, UpperName, m) is ConstantExpression c && c.Value != direct)
                throw new InputException("The closed form AxiomSharp returned did not agree with multiplying the factors, so it is not shown.");
        }
    }

    private QueryResult InfiniteProductCard(string input, Intent intent, Expression factor, string name, int from, string head)
    {
        if (factor.GetVariables().Any(n => n != name)) throw new InputException("An infinite product may only contain the product variable.");
        InfiniteProduct? product;
        Derivation steps;
        try
        {
            var captured = Steps.Capture(() => OrSimplified(factor, f => InfiniteProducts.Evaluate(f, Expression.Variable(name), from)));
            product = captured.Value;
            steps = captured.Steps;
        }
        catch (ArgumentException ex)
        {
            throw new InputException($"The product cannot be evaluated. {ex.Message.TrimEnd('.')}.");
        }
        if (product is null)
            throw new InputException($"AxiomSharp decides infinite products only for factors that are a rational function of {name} with rational coefficients, such as 1 - 1/{name}^2.");

        var pods = new List<Pod>();
        var behaviour = product.Behaviour switch
        {
            ProductBehaviour.Converges => "The product converges: the partial products tend to a limit other than 0.",
            ProductBehaviour.ZeroFactor => "A factor is 0, so all partial products from there on are 0.",
            ProductBehaviour.DivergesToZero => "No factor is 0, but the partial products tend to 0: the product diverges to 0.",
            ProductBehaviour.DivergesToInfinity => "The product diverges: the modulus of the partial products grows without bound.",
            _ => "The product diverges: the partial products alternate in sign and have no limit.",
        };
        if (product.Value is { } value)
        {
            pods.Add(Pod.Math("Value of the product", $"{head} = {value.ToLatex()}"));
            AddNumeric(pods, value);
        }
        else if (product.Behaviour == ProductBehaviour.Converges)
            pods.Add(Pod.Note("Value of the product", "The product converges, but no exact value is available: it needs rational zeros and poles."));
        pods.Add(Pod.Note("Convergence", behaviour));
        AddSteps(pods, steps);
        return WithFactorialSigns(Card(input, intent, head, pods));
    }

    // the parser does not know factorials or binomial coefficients: n!, factorial(...) and binom(n, k) (also binomial, C)
    // are read as placeholders and put back afterwards, a binomial coefficient as n!/(k! (n-k)!)
    private static readonly System.Text.RegularExpressions.Regex Factorials = new(@"\b([a-z]|\d+)!");
    private static readonly System.Text.RegularExpressions.Regex Calls = new(@"\b(factorial|binomial|binom|C)\s*\(");

    private Expression ParseTerm(string text)
    {
        var arguments = new List<string>();
        string Placeholder(string argument)
        {
            arguments.Add(argument);
            return $"q_{arguments.Count}";
        }
        while (Calls.Match(text) is { Success: true } call)
        {
            int depth = 1, end = call.Index + call.Length;
            for (; end < text.Length && depth > 0; end++) depth += text[end] == '(' ? 1 : text[end] == ')' ? -1 : 0;
            if (depth != 0) break;
            var parts = SplitTop(text[(call.Index + call.Length)..(end - 1)]).ToList();
            string replacement;
            if (call.Groups[1].Value == "factorial" && parts.Count == 1) replacement = Placeholder(parts[0]);
            else if (call.Groups[1].Value != "factorial" && parts.Count == 2)
                replacement = $"({Placeholder(parts[0])}/({Placeholder(parts[1])}*{Placeholder($"({parts[0]})-({parts[1]})")}))";
            else throw new InputException("Write a binomial coefficient as binom(n, k) and a factorial as n! or factorial(n).");
            text = text[..call.Index] + replacement + text[end..];
        }
        var term = _parser.Parse(Factorials.Replace(text, m => Placeholder(m.Groups[1].Value)));
        for (int i = 0; i < arguments.Count; i++)
            term = term.Substitute($"q_{i + 1}", Expression.Function("factorial", _parser.Parse(arguments[i]).Simplify()));
        return term;
    }

    // the library typesets factorial as a named function; show it as n!
    private static QueryResult WithFactorialSigns(QueryResult r)
    {
        return r with
        {
            InterpretationLatex = Signs(r.InterpretationLatex),
            Pods = [.. r.Pods.Select(p => p.Kind == PodKind.Math ? p with { Latex = Signs(p.Latex), Typst = TypstSource.FromLatex(Signs(p.Latex)) } : p)],
        };
    }

    // \operatorname{factorial} of a letter, a number or a bracket (which may hold brackets itself) becomes n!, gamma becomes \Gamma
    private static string? Signs(string? latex)
    {
        if (latex is null) return null;
        latex = latex.Replace(@"\operatorname{gamma}", @"\Gamma", StringComparison.Ordinal);
        const string Name = @"\operatorname{factorial}";
        for (int at; (at = latex.LastIndexOf(Name, StringComparison.Ordinal)) >= 0;)
        {
            int start = at + Name.Length;
            while (start < latex.Length && latex[start] == ' ') start++;
            int end = start;
            if (string.CompareOrdinal(latex, start, @"\left(", 0, 6) == 0)
            {
                for (int depth = 0; end < latex.Length;)
                {
                    if (string.CompareOrdinal(latex, end, @"\left(", 0, 6) == 0) { depth++; end += 6; }
                    else if (string.CompareOrdinal(latex, end, @"\right)", 0, 7) == 0) { end += 7; if (--depth == 0) break; }
                    else end++;
                }
            }
            else
            {
                while (end < latex.Length && char.IsAsciiLetterOrDigit(latex[end])) end++;
            }
            if (end == start) break;
            latex = latex[..at] + latex[start..end] + "!" + latex[end..];
        }
        return latex;
    }

    private static Expression TermAt(Expression term, string name, int k)
        => FoldFactorials(term.Substitute(name, Expression.Constant(new Rational(k))).Simplify()).Simplify();

    // Simplify keeps factorial(5) as it is; the finite sum needs the number
    private static Expression FoldFactorials(Expression e)
    {
        if (e is FunctionExpression { FunctionName: "factorial" } f
            && f.Argument.Simplify() is ConstantExpression { Value: var n } && n.Denominator == 1 && n >= 0)
        {
            if (n > 1000) throw new InputException("Factorials in a finite sum go up to 1000!.");
            var product = System.Numerics.BigInteger.One;
            for (int i = 2; i <= (int)n.Numerator; i++) product *= i;
            return Expression.Constant(new Rational(product));
        }
        var children = e.GetChildren();
        return children.Count == 0 ? e : e.WithChildren([.. children.Select(FoldFactorials)]);
    }

    private int IntegerBound(string text)
        => InfinitySign(text) == 0 && _parser.Parse(text).Simplify() is ConstantExpression { Value: var r } && r.Denominator == 1
            && r.Numerator >= -1_000_000_000 && r.Numerator <= 1_000_000_000
            ? (int)r.Numerator
            : throw new InputException("The lower bound of a sum or product is a whole number; the upper one is a whole number, also a letter such as n or infinity.");

    private QueryResult Differentiate(string input, Intent intent)
    {
        var f = _parser.Parse(intent.Operands[0]);
        var v = ChooseVariable(f, intent.Variable);
        var solution = Steps.Capture(() => f.Differentiate(v));
        var result = solution.Value.Simplify();
        var pods = new List<Pod>
        {
            Pod.Math("Derivative", $@"\frac{{d}}{{d{v.Name}}}\left({ExpressionDisplay.Operand(f)}\right) = {result.ToLatex()}"),
        };
        pods.Add(Pod.ExpressionTree("Expression tree", ExprTree.Build(result)));
        AddSteps(pods, solution.Steps);
        return Card(input, intent, $@"\frac{{d}}{{d{v.Name}}}\left({ExpressionDisplay.Operand(f)}\right)", pods);
    }

    /// <summary>+1 for <c>infinity</c>, <c>inf</c>, <c>oo</c> or <c>∞</c> (optionally with a plus sign), -1 with a minus sign, 0 otherwise.</summary>
    internal static int InfinitySign(string bound)
    {
        var s = bound.Trim().Replace(" ", "");
        int sign = 1;
        if (s.StartsWith('-')) { sign = -1; s = s[1..]; }
        else if (s.StartsWith('+')) s = s[1..];
        return s.ToLowerInvariant() is "infinity" or "inf" or "oo" or "∞" ? sign : 0;
    }

    private QueryResult Improper(string input, Intent intent, Expression f, VariableExpression v)
    {
        Rational? Bound(string text, int side)
        {
            int sign = InfinitySign(text);
            if (sign == side) return null;
            if (sign != 0) throw new ArgumentException("An infinite bound must be -infinity below and infinity above.");
            return _parser.Parse(text).Simplify() is ConstantExpression c
                ? c.Value
                : throw new ArgumentException("With an infinite bound the other bound must be a rational number.");
        }
        var lower = Bound(intent.Lower!, -1);
        var upper = Bound(intent.Upper!, 1);
        static string Tex(Rational? b, int side) => b is { } r ? Expression.Constant(r).ToLatex() : side < 0 ? @"-\infty" : @"\infty";
        string head = $@"\int_{{{Tex(lower, -1)}}}^{{{Tex(upper, 1)}}} {f.ToLatex()}\,d{v.Name}";
        var solution = Steps.Capture(() => ImproperIntegrals.Evaluate(f, v, lower, upper));
        var r = solution.Value;
        var pods = new List<Pod>();
        if (!r.Converges) pods.Add(Pod.Note("Improper integral", $"The integral does not converge: {r.Reason}"));
        else if (r.Exact is { } exact)
        {
            var value = exact.Simplify();
            pods.Add(Pod.Math("Improper integral", $"{head} = {value.ToLatex()}"));
            AddNumeric(pods, value);
        }
        else if (r.Value is { } approx) pods.Add(Pod.Math("Improper integral", $@"{head} \approx {Format(approx.ToDouble())}"));
        AddSteps(pods, solution.Steps);
        return Card(input, intent, head, pods);
    }

    private QueryResult Integrate(string input, Intent intent)
    {
        var f = _parser.Parse(intent.Operands[0]);
        var v = ChooseVariable(f, intent.Variable);
        var pods = new List<Pod>();
        if (intent.Lower is not null && intent.Upper is not null
            && (InfinitySign(intent.Lower) != 0 || InfinitySign(intent.Upper) != 0))
            return Improper(input, intent, f, v);
        if (intent.Lower is not null && intent.Upper is not null)
        {
            var lo = _parser.Parse(intent.Lower);
            var hi = _parser.Parse(intent.Upper);
            var solution = Steps.Capture(() => Integration.Integrate(f, v, lo, hi));
            var value = solution.Value.Simplify();
            string head = $@"\int_{{{lo.ToLatex()}}}^{{{hi.ToLatex()}}} {ExpressionDisplay.Operand(f)}\,d{v.Name}";
            pods.Add(Pod.Math("Definite integral", $"{head} = {value.ToLatex()}"));
            AddNumeric(pods, value);
            AddSteps(pods, solution.Steps);
            return Card(input, intent, head, pods);
        }
        else
        {
            var solution = Steps.Capture(() => f.Integrate(v));
            var antiderivative = Tidy(solution.Value);
            string head = $@"\int {ExpressionDisplay.Operand(f)}\,d{v.Name}";
            if (antiderivative is MultiArgFunctionExpression { FunctionName: "integral" })
            {
                // no closed form came back: say whether the Risch algorithm proves that none exists
                var risch = RischIntegration.Integrate(f, v);
                pods.Add(risch.Outcome == RischOutcome.NotElementary
                    ? Pod.Note("Antiderivative", "Not elementary: the Risch algorithm proves that no function built from "
                        + "rational functions, roots, exponentials, logarithms and trigonometric functions has this derivative.")
                    : Pod.Note("Antiderivative", "No closed form found."));
                AddSteps(pods, solution.Steps);
                return Card(input, intent, head, pods);
            }
            pods.Add(Pod.Math("Antiderivative", $"{head} = {antiderivative.ToLatex()} + C"));
            pods.Add(Pod.ExpressionTree("Expression tree of the antiderivative", ExprTree.Build(antiderivative)));
            AddSteps(pods, solution.Steps);
            return Card(input, intent, head, pods);
        }
    }

    // y' -> y_1, y'' -> y_2, ...: names the parser keeps as one variable
    private static readonly System.Text.RegularExpressions.Regex Primes = new(@"(?<![A-Za-z_])y('+)");
    private static readonly System.Text.RegularExpressions.Regex OdeCondition = new(@"^y('*)\((.+)\)=(.+)$");

    // y(x), y'(t): the argument says nothing more than the name
    private static readonly System.Text.RegularExpressions.Regex ArgumentOfY = new(@"(?<=(?<![A-Za-z_])y'*)\(\s*[xt]\s*\)");

    private static string Unprime(string text) => Primes.Replace(text, m => "y_" + m.Groups[1].Length);

    private static string Reprime(string latex)
    {
        for (int k = 4; k >= 1; k--) latex = latex.Replace($"y_{{{k}}}", "y" + new string('\'', k));
        return latex;
    }

    private QueryResult Ode(string input, Intent intent)
    {
        // "y'' + y = 0, y(0) = 1, y'(0) = 0": the equation first, then conditions
        var parts = SplitTop(intent.Operands[0]).Select(p => p.Trim()).Where(p => p.Length > 0).ToList();
        if (!IntentDetector.IsEquation(parts[0]))
            throw new InputException("A differential equation needs one '=' sign, for example: y' = y, y(0) = 1.");
        var (l, r) = IntentDetector.SplitEquation(ArgumentOfY.Replace(parts[0], ""));
        var left = _parser.Parse(Unprime(l));
        var right = _parser.Parse(Unprime(r));
        var f = right.IsZero ? left : left - right;
        var names = f.GetVariables();
        int order = names.Where(n => n.StartsWith("y_", StringComparison.Ordinal))
            .Select(n => int.Parse(n[2..], CultureInfo.InvariantCulture)).DefaultIfEmpty(0).Max();
        if (order == 0) throw new ArgumentException("The equation contains no derivative y'.");
        // the independent variable: x, or the one other letter (t in y'' + y = sin t)
        var others = names.Where(n => n != "y" && !n.StartsWith("y_", StringComparison.Ordinal)).ToList();
        string free = others.Contains("x") || others.Count != 1 ? "x" : others[0];
        string equationLatex = Reprime($"{left.ToLatex()} = {right.ToLatex()}");

        DifferentialSolution general = Solver.Differential(order, (xv, ys) =>
        {
            var g = f.Substitute(free, xv).Substitute("y", ys[0]);
            for (int k = 1; k <= order; k++) g = g.Substitute($"y_{k}", ys[k]);
            return g;
        });
        string Rename(Expression e) => (free == "x" ? e : e.Substitute("x", Expression.Variable(free))).ToLatex();
        string Family(DifferentialSolution s) => s.Cases.Length > 0
            ? string.Join(@",\quad ", s.Cases.Select(Family))
            : s.Solutions.Length > 0 ? string.Join(@",\quad ", s.Solutions.Select(e => "y = " + Rename(e)))
            : s.Implicit is { } g ? Rename(g) + " = 0" : "";

        var pods = new List<Pod>();
        string family = Family(general);
        pods.Add(family.Length == 0
            ? Pod.Note("Solution", "No closed form found.")
            : Pod.Math(general.Constants.IsEmpty ? "Solution" : "General solution", family));

        var conditions = parts.Skip(1).Select(c => OdeCondition.Match(c.Replace(" ", "")))
            .Select(m => m.Success
                ? (Order: m.Groups[1].Length, At: _parser.Parse(m.Groups[2].Value), Value: _parser.Parse(m.Groups[3].Value))
                : throw new ArgumentException("Conditions look like y(0) = 1 or y'(0) = 0."))
            .ToList();
        if (conditions.Count > 0)
        {
            bool initial = conditions.Select(c => c.Order).Order().SequenceEqual(Enumerable.Range(0, order))
                && conditions.All(c => c.At.Equals(conditions[0].At));
            bool boundary = !initial && conditions.Count == order && conditions.All(c => c.Order == 0);
            if (!initial && !boundary)
                throw new ArgumentException($"Give y, y', ... at one point ({order} values) or y at {order} points.");
            var particular = initial
                ? general.At(conditions[0].At, [.. conditions.OrderBy(c => c.Order).Select(c => c.Value)])
                : general.Through([.. conditions.Select(c => (c.At, c.Value))]);
            string given = string.Join(@",\; ", conditions.Select(c => $"y{new string('\'', c.Order)}({c.At.ToLatex()}) = {c.Value.ToLatex()}"));
            pods.Add(particular.Solutions.Length == 1
                ? Pod.Math(initial ? "Solution of the initial value problem" : "Solution of the boundary value problem",
                    $@"y = {Rename(particular.Solutions[0])} \qquad ({given})")
                : Pod.Note("Solution with these conditions", "No closed form; the solution exists only numerically."));
            var points = conditions.Select(c => TryDouble(c.At)).ToList();
            if (particular.Solutions.Length == 1 && points.All(p => p is not null))
            {
                try
                {
                    // from the initial point over ten units, or across the boundary points
                    double x0 = points.Min()!.Value, x1 = initial ? x0 + 10 : points.Max()!.Value;
                    var curve = new Curve("y", DoubleEvaluator.Compile(particular.Solutions[0], "x"));
                    if (x1 > x0) pods.Add(Pod.Interactive($"Graph for {free} from {Format(x0)} to {Format(x1)}", SvgPlot.Render([curve], x0, x1, height: 300),
                        Live(particular.Solutions[0], "x", x0, x1)));
                }
                catch (Exception) { /* no graph for this solution */ }
            }
        }
        pods.Add(Pod.Note("Method", general.Description));
        AddSteps(pods, general.Steps);
        return Card(input, intent, equationLatex, pods);
    }

    private QueryResult Solve(string input, Intent intent)
    {
        var (l, r) = IntentDetector.SplitEquation(intent.Operands[0]);
        var left = _parser.Parse(l);
        var right = _parser.Parse(r);
        var zero = right.IsZero ? left : left - right;
        var v = ChooseVariable(zero, intent.Variable);
        string eq = $"{left.ToLatex()} = {right.ToLatex()}";
        var captured = Steps.Capture(() => new EquationSolver().Solve(zero, v));
        var result = captured.Value;
        var pods = new List<Pod>();
        if (result.Solutions.IsEmpty)
            pods.Add(Pod.Note("Solutions", "No solution found (the equation may have none, or this solver does not cover it yet)."));
        else
        {
            var parts = result.Solutions.Select(s => $"{v.Name} = {s.ToLatex()}");
            pods.Add(Pod.Math(result.Solutions.Length == 1 ? "Solution" : "Solutions", string.Join(@",\quad ", parts)));
            var numeric = result.Solutions.Select(s => TryDouble(s)).ToList();
            if (numeric.Any(n => n is not null) && result.Solutions.Any(s => s is not ConstantExpression c || c.Value.Denominator != 1))
                pods.Add(Pod.Math("Numerical values", string.Join(@",\quad ", result.Solutions.Zip(numeric)
                    .Where(p => p.Second is not null).Select(p => $@"{v.Name} \approx {Format(p.Second!.Value)}"))));
        }
        pods.Add(Pod.Note("Method", result.Description + (result.IsExact ? " (exact)" : " (numerical)")));
        // the solver reports its steps both as plain text and through Steps; prefer the typeset ones
        var steps = captured.Steps.Count > 0
            ? captured.Steps.Select(ToView).ToList()
            : result.TransformationSteps.Select(t => new StepView(0, t, null)).ToList();
        if (steps.Count > 0) pods.Add(Pod.Worked("Worked steps", steps));
        return Card(input, intent, eq, pods);
    }

    private QueryResult EquationSystem(string input, Intent intent)
    {
        var sides = intent.Operands.Select(o => IntentDetector.SplitEquation(o)).Select(p => (L: _parser.Parse(p.Left), R: _parser.Parse(p.Right))).ToArray();
        var zeros = sides.Select(p => p.R.IsZero ? p.L : p.L - p.R).ToArray();
        var names = zeros.SelectMany(e => e.GetVariables()).Distinct().Order().ToArray();
        if (names.Length != zeros.Length)
            throw new ArgumentException($"A system needs as many unknowns as equations ({zeros.Length} equations, {names.Length} unknowns).");
        string head = string.Join(@",\quad ", sides.Select(p => $"{p.L.ToLatex()} = {p.R.ToLatex()}"));
        var captured = Steps.Capture(() => new EquationSolver().SolveSystem(zeros, names));
        var result = captured.Value;
        var pods = new List<Pod>();
        if (result.Solutions.IsEmpty || result.Solutions.Length != names.Length)
            pods.Add(Pod.Note("Solution", "No unique solution found (the system may be singular, inconsistent or outside this solver)."));
        else
            pods.Add(Pod.Math("Solution", string.Join(@",\quad ", names.Zip(result.Solutions, (n, s) => $"{n} = {s.Simplify().ToLatex()}"))));
        pods.Add(Pod.Note("Method", result.Description));
        if (captured.Steps.Count > 0) pods.Add(Pod.Worked("Worked steps", captured.Steps.Select(ToView).ToList()));
        return Card(input, intent, head, pods);
    }

    private static LivePlot? Live(Expression f, string variable, double lo, double hi)
        => Postfix.Write(f, new Dictionary<string, string> { [variable] = "x" }) is { } program
            ? new LivePlot([new LiveCurve(f.ToString() ?? "", program)], variable, lo, hi, [])
            : null;

    private QueryResult Plot(string input, Intent intent)
    {
        var exprs = intent.Operands.Select(_parser.Parse).ToList();
        var all = exprs.SelectMany(e => e.GetVariables()).Distinct().Order().ToList();
        string v = intent.Variable ?? (all.Contains("x") ? "x" : all.FirstOrDefault() ?? "x");
        double lo = -10, hi = 10;
        if (intent.Lower is not null && intent.Upper is not null)
        {
            lo = _parser.Parse(intent.Lower).EvaluateDouble();
            hi = _parser.Parse(intent.Upper).EvaluateDouble();
        }
        else if (exprs.All(e => e.GetVariables().IsEmpty))
            throw new ArgumentException("There is nothing to plot: the formula has no variable.");
        else if (exprs.Any(e => e.ToString()!.Contains("sin") || e.ToString()!.Contains("cos")))
        {
            lo = -2 * Math.PI; hi = 2 * Math.PI;
        }
        // every other letter becomes a slider, starting at 1
        var letters = all.Where(n => n != v).ToList();
        if (letters.Count > 4) throw new InputException("A plot takes at most four letters besides the plot variable.");
        var fixedExprs = exprs.Select(e => letters.Aggregate(e, (f, n) => f.Substitute(n, Expression.Constant(Rational.One)))).ToList();
        var curves = exprs.Zip(fixedExprs, (e, f) => new Curve(e.ToString() ?? "", DoubleEvaluator.Compile(f, v))).ToList();
        var names = letters.Select((n, i) => (n, $"p{i}")).Append((v, "x")).ToDictionary(p => p.Item1, p => p.Item2);
        var programs = exprs.Select(e => new LiveCurve(e.ToString() ?? "", Postfix.Write(e, names)!)).ToList();
        var live = programs.All(p => p.Program is not null)
            ? new LivePlot(programs, v, lo, hi, letters.Select(n => new LiveParameter(n, 1)).ToList())
            : null;
        string svg = SvgPlot.Render(curves, lo, hi);
        string head = string.Join(@",\; ", exprs.Select(e => e.ToLatex()));
        var pods = new List<Pod> { Pod.Interactive($"Plot for {v} from {Format(lo)} to {Format(hi)}", svg, live) };
        return Card(input, intent, head, pods);
    }

    private QueryResult Factor(string input, Intent intent)
    {
        var f = _parser.Parse(intent.Operands[0]);
        var v = ChooseVariable(f, intent.Variable);
        var captured = Steps.Capture(() => PolynomialRoots.Factor(f, v.Name));
        var factored = captured.Value;
        var pods = new List<Pod> { Pod.Math("Factored form", $"{f.ToLatex()} = {FactoredLatex(factored, v.Name)}") };
        if (!factored.IsComplete) pods.Add(Pod.Note("Note", "A search limit was reached, so a listed factor may still be reducible."));
        AddSteps(pods, captured.Steps);
        return Card(input, intent, f.ToLatex(), pods);
    }

    private QueryResult Transform(string input, Intent intent, string title, Func<Expression, Expression> operation)
    {
        var f = _parser.Parse(intent.Operands[0]);
        var captured = Steps.Capture(() => operation(f));
        var same = captured.Value.ToLatex() == f.ToLatex();
        var pods = new List<Pod> { Pod.Math(title, same ? f.ToLatex() : $"{f.ToLatex()} = {captured.Value.ToLatex()}") };
        if (same) pods.Add(Pod.Note("Note", "The expression is already in this form."));
        AddNumeric(pods, captured.Value);
        pods.Add(Pod.ExpressionTree("Expression tree", ExprTree.Build(captured.Value)));
        AddSteps(pods, captured.Steps);
        return Card(input, intent, f.ToLatex(), pods);
    }

    private QueryResult Evaluate(string input, Intent intent)
    {
        var f = _parser.Parse(intent.Operands[0]);
        var captured = Steps.Capture(() => f.Simplify());
        var result = captured.Value;
        var pods = new List<Pod>();
        bool changed = !result.Equals(f);
        changed = changed && result.ToLatex() != f.ToLatex();
        pods.Add(Pod.Math(f.GetVariables().IsEmpty ? "Exact value" : "Simplified form", changed ? $"{f.ToLatex()} = {result.ToLatex()}" : result.ToLatex()));
        AddNumeric(pods, result);
        pods.Add(Pod.ExpressionTree("Expression tree", ExprTree.Build(result)));
        AddSteps(pods, captured.Steps);
        var vars = f.GetVariables();
        if (vars.Count == 1)
        {
            try
            {
                var curve = new Curve(f.ToString() ?? "", DoubleEvaluator.Compile(f, vars.First()));
                pods.Add(Pod.Interactive("Graph", SvgPlot.Render([curve], -10, 10, height: 300), Live(f, vars.First(), -10, 10)));
            }
            catch (Exception) { /* no graph for this expression */ }
        }
        return Card(input, intent, ExpressionDisplay.Show(f), pods);
    }

    // ---- helpers -----------------------------------------------------------------------------------------------

    /// <summary>Simplifies when that gives a shorter formula (integration results often contain "- -2 ..." leftovers).</summary>
    private static Expression Tidy(Expression e)
    {
        try
        {
            var simplified = e.Simplify();
            return simplified.ToLatex().Length < e.ToLatex().Length ? simplified : e;
        }
        catch (Exception) { return e; }
    }

    private static VariableExpression ChooseVariable(Expression e, string? requested)
    {
        if (requested is not null) return Expression.Variable(requested);
        var names = e.GetVariables();
        if (names.Contains("x") || names.IsEmpty) return Expression.Variable("x");
        return Expression.Variable(names.Order().First());
    }

    private static QueryResult Card(string input, Intent intent, string interpretation, List<Pod> pods)
        => new(input, intent, interpretation,
            [.. pods.Select(p => p.Kind == PodKind.Math ? p with { Typst = TypstSource.FromLatex(p.Latex) } : p)], null);

    private static void AddSteps(List<Pod> pods, Derivation steps)
    {
        if (steps.Count > 0) pods.Add(Pod.Worked("Worked steps", steps.Select(ToView).ToList()));
    }

    private static StepView ToView(DerivationStep s) => new(s.Depth, s.Description, s.Formula);

    private static void AddNumeric(List<Pod> pods, Expression value)
    {
        if (!value.GetVariables().IsEmpty) return;
        if (value is ConstantExpression c && c.Value.Denominator == 1) return;
        var d = TryDouble(value);
        if (d is not null) pods.Add(Pod.Math("Decimal approximation", $@"\approx {Format(d.Value)}"));
    }

    private static double? TryDouble(Expression e)
    {
        try
        {
            if (!e.GetVariables().IsEmpty) return null;
            double d = e.EvaluateDouble();
            return double.IsFinite(d) ? d : null;
        }
        catch (Exception) { return null; }
    }

    // LaTeX for a double: 1.5E+20 is written 1.5 \times 10^{20}
    private static bool HasTrig(Expression e) => e switch
    {
        FunctionExpression { FunctionName: "sin" or "cos" or "tan" or "cot" or "sec" or "csc" } => true,
        FunctionExpression f => HasTrig(f.Argument),
        BinaryExpression b => HasTrig(b.Left) || HasTrig(b.Right),
        NegateExpression n => HasTrig(n.Operand),
        _ => false,
    };

    public static string Format(double d)
    {
        var s = d.ToString("G10", CultureInfo.InvariantCulture);
        var e = s.IndexOf('E');
        if (e < 0) return s;
        var exponent = int.Parse(s[(e + 1)..], CultureInfo.InvariantCulture);
        var mantissa = s[..e];
        return mantissa is "1" ? $"10^{{{exponent}}}" : mantissa is "-1" ? $"-10^{{{exponent}}}" : $@"{mantissa} \times 10^{{{exponent}}}";
    }

    private static string FactoredLatex(Factored<Polynomial<Rational>, Rational> factored, string variable)
    {
        var parts = new List<string>();
        if (factored.Unit != Rational.One || factored.Factors.Count == 0) parts.Add(RationalLatex(factored.Unit));
        foreach (var (factor, m) in factored.Factors)
        {
            bool single = factor.ToLatex(variable).Length <= 1;
            string body = single ? factor.ToLatex(variable) : $@"\left({factor.ToLatex(variable)}\right)";
            parts.Add(m > 1 ? $"{body}^{{{m}}}" : body);
        }
        return string.Join(" ", parts);
    }

    private static string RationalLatex(Rational r)
        => r.Denominator == 1 ? r.Numerator.ToString() : $@"\frac{{{r.Numerator}}}{{{r.Denominator}}}";
}
