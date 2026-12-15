using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomPlayground.Engine;

/// <summary>
/// Temporary minimal parser for plain math text. Grammar (highest binding first):
/// atoms (numbers, variables, <c>pi</c>, <c>e</c>, parentheses, function calls), <c>^</c> (right associative),
/// unary minus, implicit and explicit multiplication/division (left associative), addition and subtraction.
/// Function arguments without parentheses are the next power term (<c>sin x^2</c> is sin(x^2)), extended by a
/// leading number (<c>sin 2x</c> is sin(2x)).
/// </summary>
public sealed class SimpleFormulaParser : IFormulaParser
{
    private static readonly string[] Functions =
    [
        "asin", "acos", "atan", "arcsin", "arccos", "arctan", "sinh", "cosh", "tanh",
        "sin", "cos", "tan", "exp", "ln", "log", "sqrt", "abs", "floor", "ceil", "sign",
    ];

    private static readonly HashSet<string> GreekNames = new(StringComparer.Ordinal)
    {
        "alpha", "beta", "gamma", "delta", "epsilon", "theta", "lambda", "mu", "sigma", "omega", "phi", "psi", "rho", "tau",
    };

    private enum Kind { Number, Word, Op, End }

    private readonly record struct Token(Kind Kind, string Text, int Position);

    public Expression Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var parser = new Run(Tokenize(text));
        if (parser.Peek.Kind == Kind.End) throw new FormulaSyntaxException("The formula is empty.", 0);
        var result = parser.ParseSum();
        if (parser.Peek.Kind != Kind.End)
            throw new FormulaSyntaxException($"Unexpected '{parser.Peek.Text}'.", parser.Peek.Position);
        return result;
    }

    private static List<Token> Tokenize(string s)
    {
        var tokens = new List<Token>();
        int i = 0;
        while (i < s.Length)
        {
            char c = s[i];
            if (char.IsWhiteSpace(c)) { i++; continue; }
            if (char.IsAsciiDigit(c) || (c == '.' && i + 1 < s.Length && char.IsAsciiDigit(s[i + 1])))
            {
                int start = i;
                while (i < s.Length && char.IsAsciiDigit(s[i])) i++;
                if (i < s.Length && s[i] == '.')
                {
                    i++;
                    while (i < s.Length && char.IsAsciiDigit(s[i])) i++;
                }
                tokens.Add(new Token(Kind.Number, s[start..i], start));
            }
            else if (char.IsAsciiLetter(c) || c == 'π')
            {
                int start = i;
                if (c == 'π') i++;
                else while (i < s.Length && char.IsAsciiLetter(s[i])) i++;
                SplitWord(s[start..i], start, tokens);
            }
            else if (c == '*' && i + 1 < s.Length && s[i + 1] == '*') { tokens.Add(new Token(Kind.Op, "^", i)); i += 2; }
            else if (c is '×' or '·') { tokens.Add(new Token(Kind.Op, "*", i)); i++; }
            else if (c == '÷') { tokens.Add(new Token(Kind.Op, "/", i)); i++; }
            else if (c == '−') { tokens.Add(new Token(Kind.Op, "-", i)); i++; }
            else if (c == '√') { tokens.Add(new Token(Kind.Word, "sqrt", i)); i++; }
            else if ("+-*/^(),[]{}".Contains(c))
            {
                string op = c switch { '[' or '{' => "(", ']' or '}' => ")", _ => c.ToString() };
                tokens.Add(new Token(Kind.Op, op, i));
                i++;
            }
            else throw new FormulaSyntaxException($"Unexpected character '{c}'.", i);
        }
        tokens.Add(new Token(Kind.End, "", s.Length));
        return tokens;
    }

    /// <summary>Splits a run of letters into known names (longest match first) and single-letter variables.</summary>
    private static void SplitWord(string word, int start, List<Token> tokens)
    {
        if (GreekNames.Contains(word) || word == "π")
        {
            tokens.Add(new Token(Kind.Word, word == "π" ? "pi" : word, start));
            return;
        }
        int i = 0;
        while (i < word.Length)
        {
            string? hit = null;
            foreach (var name in Functions)
                if (name.Length > (hit?.Length ?? 0) && string.CompareOrdinal(word, i, name, 0, name.Length) == 0) hit = name;
            if (hit is null && string.CompareOrdinal(word, i, "pi", 0, 2) == 0) hit = "pi";
            hit ??= word[i].ToString();
            tokens.Add(new Token(Kind.Word, hit, start + i));
            i += hit.Length;
        }
    }

    private sealed class Run(List<Token> tokens)
    {
        private int _pos;

        public Token Peek => tokens[_pos];
        private Token Next() => tokens[_pos++];
        private bool IsOp(string op) => Peek.Kind == Kind.Op && Peek.Text == op;

        public Expression ParseSum()
        {
            var left = ParseProduct();
            while (IsOp("+") || IsOp("-"))
            {
                bool plus = Next().Text == "+";
                var right = ParseProduct();
                left = plus ? left + right : left - right;
            }
            return left;
        }

        private bool StartsAtom() =>
            Peek.Kind is Kind.Number or Kind.Word || IsOp("(");

        private Expression ParseProduct()
        {
            var left = ParseUnary();
            while (true)
            {
                if (IsOp("*")) { Next(); left *= ParseUnary(); }
                else if (IsOp("/")) { Next(); left /= ParseUnary(); }
                else if (StartsAtom()) left *= ParseUnary();
                else return left;
            }
        }

        private Expression ParseUnary()
        {
            if (IsOp("-")) { Next(); return -ParseUnary(); }
            if (IsOp("+")) { Next(); return ParseUnary(); }
            return ParsePower();
        }

        private Expression ParsePower()
        {
            var b = ParseAtom();
            if (!IsOp("^")) return b;
            Next();
            var exponent = ParseExponent();
            // e^x is the exponential function, which differentiates and integrates without a logarithm of e
            return b is FunctionExpression { FunctionName: "e" } ? Expression.Exp(exponent) : Expression.Pow(b, exponent);
        }

        private Expression ParseExponent()
        {
            if (IsOp("-")) { Next(); return -ParseExponent(); }
            if (IsOp("+")) { Next(); return ParseExponent(); }
            return ParsePower();
        }

        private Expression ParseAtom()
        {
            var t = Next();
            switch (t.Kind)
            {
                case Kind.Number:
                    return Expression.Constant(ParseNumber(t.Text));
                case Kind.Op when t.Text == "(":
                    var inner = ParseSum();
                    Expect(")");
                    return inner;
                case Kind.Word:
                    if (t.Text == "pi") return Expression.Pi;
                    if (t.Text == "e") return Expression.E;
                    if (Array.IndexOf(Functions, t.Text) >= 0) return ParseFunction(t);
                    return Expression.Variable(t.Text);
                case Kind.End:
                    throw new FormulaSyntaxException("The formula ends unexpectedly.", t.Position);
                default:
                    throw new FormulaSyntaxException($"Unexpected '{t.Text}'.", t.Position);
            }
        }

        private Expression ParseFunction(Token name)
        {
            // sin^2 x  =  (sin x)^2
            Expression? power = null;
            if (IsOp("^")) { Next(); power = ParseExponent(); }
            Expression argument;
            if (IsOp("("))
            {
                Next();
                argument = ParseSum();
                Expect(")");
            }
            else
            {
                if (!StartsAtom() && !IsOp("-"))
                    throw new FormulaSyntaxException($"'{name.Text}' needs an argument.", Peek.Position);
                argument = IsOp("-") ? ParseUnarySignedPower() : ParsePower();
                // sin 2x: a leading number absorbs directly following variables or parentheses (not functions)
                while (argument is ConstantExpression && (Peek.Kind == Kind.Word && !IsFunctionName(Peek.Text) || IsOp("(")))
                    argument *= ParsePower();
            }
            var call = Build(name.Text, argument);
            return power is null ? call : Expression.Pow(call, power);
        }

        private Expression ParseUnarySignedPower()
        {
            Next();
            return -ParsePower();
        }

        private static bool IsFunctionName(string text) => Array.IndexOf(Functions, text) >= 0 || text is "pi" or "e";

        private static Expression Build(string name, Expression a) => name switch
        {
            "sqrt" => Expression.Sqrt(a),
            "log" => Expression.Log(a),
            "arcsin" => Expression.Asin(a),
            "arccos" => Expression.Acos(a),
            "arctan" => Expression.Atan(a),
            _ => Expression.Function(name, a),
        };

        private void Expect(string op)
        {
            if (!IsOp(op)) throw new FormulaSyntaxException($"Expected '{op}'.", Peek.Position);
            Next();
        }

        private static Rational ParseNumber(string text)
        {
            int dot = text.IndexOf('.');
            if (dot < 0) return new Rational(BigInteger.Parse(text), BigInteger.One);
            string digits = text.Remove(dot, 1);
            if (digits.Length == 0) digits = "0";
            return new Rational(BigInteger.Parse(digits), BigInteger.Pow(10, text.Length - dot - 1));
        }
    }
}
