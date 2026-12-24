using System.Globalization;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomPlayground.Engine;

/// <summary>
/// Matrix arithmetic of the formula line: +, -, *, juxtaposition, division by a number, whole-number powers, ^T,
/// parentheses, and det, inverse, transpose, trace, rank and rref. A function written without parentheses applies to the
/// following factor with its powers, so <c>det A^2</c> is det(A^2) and <c>det(A)^2</c> is the square of det(A).
/// Every operation is the library's; this class only reads the expression and checks the shapes.
/// </summary>
internal sealed class MatrixArithmetic(IFormulaParser parser, Func<string, Matrix> literal)
{
    private const int MaxExponent = 64, MaxSize = 8;

    private string _text = "";
    private int _at, _depth;

    /// <summary>True when a matrix with letters in it was inverted.</summary>
    public bool SymbolicInverse { get; private set; }

    /// <summary>A value (a <see cref="Matrix"/> or a scalar expression) and the LaTeX of what was written.</summary>
    private readonly record struct Node(Expression Value, string Latex);

    public (Expression Value, string Latex) Evaluate(string text)
    {
        if (text.Contains('='))
            throw new InputException("Equations with matrices are not supported; for A x = b write inverse(A) * b.");
        _text = text.Trim();
        _at = 0;
        var result = Sum();
        Skip();
        if (_at < _text.Length) throw new InputException($"Could not read the matrix expression at '{_text[_at..]}'.");
        return (result.Value, result.Latex);
    }

    private void Skip()
    {
        while (_at < _text.Length && char.IsWhiteSpace(_text[_at])) _at++;
    }

    private char Peek()
    {
        Skip();
        return _at < _text.Length ? _text[_at] : '\0';
    }

    private bool Eat(char c)
    {
        if (Peek() != c) return false;
        _at++;
        return true;
    }

    private Node Sum()
    {
        if (++_depth > 50) throw new InputException("The matrix expression is nested too deeply.");
        var left = Product();
        while (Peek() is '+' or '-')
        {
            char op = _text[_at++];
            left = Add(left, Product(), op == '-');
        }
        _depth--;
        return left;
    }

    private Node Product()
    {
        var left = Signed();
        while (true)
        {
            char c = Peek();
            if (c is '*' or '·' or '×') { _at++; left = Multiply(left, Signed(), @" \cdot "); }
            else if (c == '/') { _at++; left = Divide(left, Signed()); }
            else if (char.IsLetterOrDigit(c) || c is '(' or '[') left = Multiply(left, Signed(), @"\, ");
            else return left;
        }
    }

    private Node Signed()
    {
        if (Eat('+')) return Signed();
        if (!Eat('-')) return Power();
        var operand = Signed();
        var value = operand.Value is Matrix m ? Simplified(m.ScalarMultiply(Number(-1))) : (-operand.Value).Simplify();
        return new Node(value, "-" + operand.Latex);
    }

    private Node Power()
    {
        var result = Primary();
        while (Eat('^'))
        {
            bool braced = Eat('{');
            if (result.Value is Matrix && Peek() is 'T' or 't')
            {
                _at++;
                result = Apply("transpose", result) with { Latex = result.Latex + "^{T}" };
            }
            else
            {
                var exponent = Eat('-') ? Negate(Primary()) : Primary();
                result = Raise(result, exponent);
            }
            if (braced && !Eat('}')) throw new InputException("A '{' is not closed.");
        }
        return result;
    }

    private static Node Negate(Node n) => n.Value is Matrix
        ? throw new InputException("A matrix cannot be an exponent.")
        : new Node((-n.Value).Simplify(), "-" + n.Latex);

    private Node Primary()
    {
        char c = Peek();
        if (c == '(')
        {
            _at++;
            var inner = Sum();
            if (!Eat(')')) throw new InputException("A '(' is not closed.");
            return new Node(inner.Value, $@"\left({inner.Latex}\right)");
        }
        if (c == '[')
        {
            var m = literal(Balanced('[', ']'));
            if (m.Rows > MaxSize || m.Columns > MaxSize)
                throw new InputException($"Matrix arithmetic in the formula line goes up to {MaxSize} x {MaxSize}.");
            return new Node(m, QueryEngine.MatrixLatex(m));
        }
        int start = _at;
        if (char.IsDigit(c))
        {
            while (_at < _text.Length && (char.IsDigit(_text[_at]) || _text[_at] == '.')) _at++;
            return Scalar(_text[start.._at]);
        }
        if (char.IsLetter(c))
        {
            while (_at < _text.Length && char.IsLetter(_text[_at])) _at++;
            return Word(_text[start.._at]);
        }
        throw new InputException(c == '\0' ? "The matrix expression ends too early." : $"Could not read the matrix expression at '{_text[_at..]}'.");
    }

    private Node Word(string word)
    {
        string lower = word.ToLowerInvariant();
        if (lower is "the" or "of") return Primary();
        string? function = lower switch
        {
            "det" or "determinant" => "det",
            "inv" or "inverse" or "invert" => "inverse",
            "transpose" => "transpose",
            "trace" or "tr" => "trace",
            "rank" => "rank",
            "rref" => "rref",
            _ => null,
        };
        if (function is not null)
        {
            while (Peek() is 'o' && _text.AsSpan(_at).StartsWith("of")) _at += 2;
            return Apply(function, Peek() == '(' ? Primary() : Signed());
        }
        if (Peek() == '(' && lower.Length > 1)
        {
            var argument = Balanced('(', ')');
            if (argument.Contains('[')) throw new InputException($"'{word}' of a matrix is not supported here.");
            return Scalar(word + argument);
        }
        if (word.Length == 1 || lower is "pi" or "alpha" or "beta" or "gamma" or "delta" or "lambda" or "mu" or "theta") return Scalar(word);
        throw new InputException($"'{word}' is not supported in matrix arithmetic. Use + - * / ^, det, inverse, transpose, trace, rank or rref.");
    }

    private string Balanced(char open, char close)
    {
        int start = _at, depth = 0;
        for (; _at < _text.Length; _at++)
        {
            if (_text[_at] == open) depth++;
            else if (_text[_at] == close && --depth == 0) return _text[start..++_at];
        }
        throw new InputException($"A '{open}' is not closed.");
    }

    private Node Scalar(string text)
    {
        var e = parser.Parse(text).Simplify();
        return new Node(e, e.ToLatex());
    }

    private static Expression Number(int n) => Expression.Constant(new Rational(n));

    private static Matrix Simplified(Matrix m) => new(Enumerable.Range(0, m.Rows)
        .Select(i => Enumerable.Range(0, m.Columns).Select(j => m[i, j].Simplify()).ToArray()).ToArray());

    private static string Size(Matrix m) => $"{m.Rows} x {m.Columns}";

    private static Node Add(Node a, Node b, bool subtract)
    {
        string latex = a.Latex + (subtract ? " - " : " + ") + b.Latex;
        if (a.Value is Matrix x && b.Value is Matrix y)
        {
            if (x.Rows != y.Rows || x.Columns != y.Columns)
                throw new InputException($"Matrices of a sum or difference need the same size, not {Size(x)} and {Size(y)}.");
            return new Node(Simplified(subtract ? x - y : x + y), latex);
        }
        if (a.Value is Matrix || b.Value is Matrix)
            throw new InputException("A matrix and a number cannot be added; for a multiple of the identity write it as a matrix.");
        return new Node((subtract ? a.Value - b.Value : a.Value + b.Value).Simplify(), latex);
    }

    private static Node Multiply(Node a, Node b, string dot)
    {
        string latex = a.Latex + dot + b.Latex;
        switch (a.Value, b.Value)
        {
            case (Matrix x, Matrix y):
                if (x.Columns != y.Rows)
                    throw new InputException($"A product needs as many columns on the left as rows on the right, not {Size(x)} times {Size(y)}.");
                return new Node(Simplified(x * y), latex);
            case (Matrix x, var s): return new Node(Simplified(x.ScalarMultiply(s)), latex);
            case (var s, Matrix y): return new Node(Simplified(y.ScalarMultiply(s)), latex);
            default: return new Node((a.Value * b.Value).Simplify(), latex);
        }
    }

    private static Node Divide(Node a, Node b)
    {
        if (b.Value is Matrix)
            throw new InputException("There is no division by a matrix; multiply by its inverse, on the side you mean: A * inverse(B).");
        if (b.Value.IsZero) throw new InputException("Division by 0.");
        string latex = $@"\frac{{{a.Latex}}}{{{b.Latex}}}";
        return new Node(a.Value is Matrix m
            ? Simplified(m.ScalarMultiply((Number(1) / b.Value).Simplify()))
            : (a.Value / b.Value).Simplify(), latex);
    }

    private Node Raise(Node a, Node exponent)
    {
        if (exponent.Value is Matrix) throw new InputException("A matrix cannot be an exponent.");
        string latex = $"{a.Latex}^{{{exponent.Latex}}}";
        if (a.Value is not Matrix m) return new Node(Expression.Pow(a.Value, exponent.Value).Simplify(), latex);
        if (exponent.Value is not ConstantExpression { Value: var r } || r.Denominator != 1 || Rational.Abs(r) > MaxExponent)
            throw new InputException($"The power of a matrix is a whole number between -{MaxExponent} and {MaxExponent}.");
        if (!m.IsSquare) throw new InputException($"Only a square matrix has powers; this one is {Size(m)}.");
        int n = (int)r.Numerator;
        if (n < 0) CheckInvertible(m);
        return new Node(Simplified(m.Pow(n)), latex);
    }

    private void CheckInvertible(Matrix m)
    {
        if (!m.IsSquare) throw new InputException($"Only a square matrix has an inverse; this one is {Size(m)}.");
        if (m.Determinant.Expand().Simplify().IsZero)
            throw new InputException("The matrix is singular (determinant 0), so it has no inverse.");
        SymbolicInverse |= !m.GetVariables().IsEmpty;
    }

    private Node Apply(string function, Node argument)
    {
        if (argument.Value is not Matrix m) throw new InputException($"{function} needs a matrix.");
        if (function is "det" or "trace" && !m.IsSquare)
            throw new InputException($"{(function == "det" ? "The determinant" : "The trace")} needs a square matrix; this one is {Size(m)}.");
        string inner = argument.Latex.StartsWith(@"\left(", StringComparison.Ordinal) || argument.Latex.StartsWith(@"\begin", StringComparison.Ordinal)
            ? argument.Latex : $@"\left({argument.Latex}\right)";
        switch (function)
        {
            case "det": return new Node(m.Determinant.Simplify(), @"\det " + inner);
            case "trace": return new Node(m.Trace.Simplify(), @"\operatorname{tr} " + inner);
            case "rank": return new Node(m.Rank, @"\operatorname{rank} " + inner);
            case "rref": return new Node(Simplified(m.Rref()), @"\operatorname{rref} " + inner);
            case "transpose": return new Node(Simplified(m.Transpose()), inner + "^{T}");
            default:
                CheckInvertible(m);
                return new Node(Simplified(m.Inverse), inner + "^{-1}");
        }
    }
}
