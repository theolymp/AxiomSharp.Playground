using System.Text.RegularExpressions;
using AxiomSharp.Logic;

namespace AxiomPlayground.Engine;

/// <summary>
/// Reads Boolean formulas in symbol, word and engineering notation. Loosest binding first: <c>&lt;-&gt;</c>, <c>-&gt;</c>,
/// or (<c>+ | || or nor</c>), xor, and (<c>* · &amp; &amp;&amp; and nand</c>), prefix not, postfix <c>'</c>.
/// A formula containing <c>+</c>, <c>*</c>, <c>·</c> or <c>'</c> is in engineering notation: there, letters written
/// next to each other are a product (<c>ab'</c>). Names with digits or underscores stay whole.
/// </summary>
public static class BooleanNotation
{
    private static readonly Regex Token = new(
        @"\G\s*(<->|<=>|->|=>|\|\||&&|[\p{L}_][\p{L}\p{Nd}_]*|\S)", RegexOptions.CultureInvariant);

    private static readonly string[] Keywords = ["and", "or", "not", "xor", "nand", "nor", "true", "false"];

    /// <summary>Parses <paramref name="text"/>; throws <see cref="FormatException"/> on a syntax error.</summary>
    public static BooleanExpression Parse(string text)
    {
        bool engineering = text.AsSpan().IndexOfAny("+*·'’′") >= 0;
        List<string> tokens = [];
        for (var m = Token.Match(text); m.Success; m = m.NextMatch())
        {
            var t = m.Groups[1].Value;
            if (engineering && t.Length > 1 && t.All(char.IsLetter) && !Keywords.Contains(t, StringComparer.OrdinalIgnoreCase))
                tokens.AddRange(t.Select(c => c.ToString()));
            else tokens.Add(t);
        }
        var reader = new Reader(tokens, engineering, text);
        var result = reader.Iff();
        return reader.AtEnd ? result : throw reader.Error();
    }

    private sealed class Reader(List<string> tokens, bool engineering, string text)
    {
        private int _pos;
        public bool AtEnd => _pos == tokens.Count;
        private string Next => AtEnd ? "" : tokens[_pos];

        public FormatException Error()
            => new(AtEnd ? $"unexpected end of input in \"{text}\"" : $"unexpected '{Next}' in \"{text}\"");

        private bool Eat(params string[] any)
        {
            if (!any.Contains(Next, StringComparer.OrdinalIgnoreCase)) return false;
            _pos++;
            return true;
        }

        public BooleanExpression Iff()
        {
            var left = Implies();
            while (Eat("<->", "<=>", "↔", "⇔")) left = left.Iff(Implies());
            return left;
        }

        private BooleanExpression Implies()
        {
            var left = Or();
            return Eat("->", "=>", "→", "⇒") ? left.Implies(Implies()) : left;
        }

        private BooleanExpression Or()
        {
            var left = Xor();
            while (true)
            {
                if (Eat("+", "||", "|", "∨", "or")) left |= Xor();
                else if (Eat("nor")) left = !(left | Xor());
                else return left;
            }
        }

        private BooleanExpression Xor()
        {
            var left = And();
            while (Eat("^", "⊕", "xor")) left ^= And();
            return left;
        }

        private BooleanExpression And()
        {
            var left = Not();
            while (true)
            {
                if (Eat("*", "·", "&&", "&", "∧", "and")) left &= Not();
                else if (Eat("nand")) left = !(left & Not());
                else if (engineering && StartsFactor()) left &= Not();
                else return left;
            }
        }

        private bool StartsFactor()
            => Next is "(" or "!" or "~" or "¬" or "⊤" or "⊥" || IsName(Next)
               && (!Keywords.Contains(Next, StringComparer.OrdinalIgnoreCase) || Next.ToLowerInvariant() is "not" or "true" or "false");

        private static bool IsName(string t) => t.Length > 0 && (char.IsLetter(t[0]) || t[0] == '_');

        private BooleanExpression Not()
        {
            if (Eat("!", "~", "¬", "not")) return !Not();
            var atom = Atom();
            while (Eat("'", "’", "′")) atom = !atom;
            return atom;
        }

        private BooleanExpression Atom()
        {
            if (Eat("("))
            {
                var inner = Iff();
                return Eat(")") ? inner : throw Error();
            }
            if (Eat("⊤", "true")) return BooleanExpression.True;
            if (Eat("⊥", "false")) return BooleanExpression.False;
            var name = Next;
            if (!IsName(name) || Keywords.Contains(name, StringComparer.OrdinalIgnoreCase)) throw Error();
            _pos++;
            return BooleanExpression.Variable(name);
        }
    }
}
