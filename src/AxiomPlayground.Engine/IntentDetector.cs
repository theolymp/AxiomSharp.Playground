using System.Text.RegularExpressions;

namespace AxiomPlayground.Engine;

/// <summary>What the user wants done with the formula.</summary>
public enum IntentKind { Evaluate, Simplify, Expand, Factor, Differentiate, Integrate, Solve, Plot, Reduce, Limit, Series, Matrix, Statistics, Ode, System, Sum, Product, MatrixArithmetic, Bode, StepResponse, SlopeField, Phase, Karnaugh, Graph, Surface, Contour, VectorField, Recurrence, BoxIntegral, Unsupported }

/// <summary>
/// A detected request. <see cref="Operands"/> are formula texts (several only for plots);
/// <see cref="Variable"/> is null when the engine should choose one; <see cref="Lower"/> and <see cref="Upper"/>
/// are formula texts for a definite integral, a sum, a product or a plot range. An <see cref="IntentKind.Unsupported"/>
/// request carries the message for the user as its only operand.
/// </summary>
public sealed record Intent(
    IntentKind Kind,
    IReadOnlyList<string> Operands,
    string? Variable = null,
    string? Lower = null,
    string? Upper = null);

/// <summary>
/// Small rule-based intent detector: a leading keyword phrase picks the operation, trailing phrases
/// (<c>from a to b</c>, <c>with respect to y</c>, <c>dx</c>) refine it, and anything else is simplified and evaluated.
/// A bare equation (<c>x^2 = 4</c>) is solved.
/// </summary>
public static class IntentDetector
{
    internal static readonly (Regex Pattern, IntentKind Kind)[] Leading =
    [
        (Rx(@"^(?:please\s+)?(?:integrate|integral\s+of|the\s+integral\s+of|antiderivative\s+of|∫)\s*"), IntentKind.Integrate),
        (Rx(@"^(?:please\s+)?(?:derivative\s+of|the\s+derivative\s+of|differentiate|derive|diff)\s+"), IntentKind.Differentiate),
        (Rx(@"^(?:please\s+)?(?:solve|find\s+the\s+roots\s+of|roots\s+of|zeros\s+of|find\s+the\s+zeros\s+of)\s+"), IntentKind.Solve),
        (Rx(@"^(?:please\s+)?(?:plot|graph|draw|sketch)\s+"), IntentKind.Plot),
        (Rx(@"^(?:please\s+)?(?:factor|factorize|factorise|factorization\s+of|factorisation\s+of)\s+"), IntentKind.Factor),
        (Rx(@"^(?:please\s+)?expand\s+"), IntentKind.Expand),
        (Rx(@"^(?:please\s+)?simplify\s+"), IntentKind.Simplify),
        (Rx(@"^(?:please\s+)?(?:reduce|linearize|linearise)\s+"), IntentKind.Reduce),
        (Rx(@"^(?:please\s+)?(?:the\s+)?(?:statistics|stats|describe|data|mean|average|median|mode|variance|standard\s+deviation)\s+(?:of\s+)?(?=[\[{(]?\s*[-+]?[\d.])"), IntentKind.Statistics),
        (Rx(@"^(?:please\s+)?(?:the\s+)?(?:limit|lim)(?:\s+(?:of\s+)?|(?=_))"), IntentKind.Limit),
        (Rx(@"^(?:please\s+)?(?:the\s+)?(?:taylor\s+(?:series|expansion|polynomial)|maclaurin\s+series|series(?:\s+expansion)?)\s+(?:of\s+)?"), IntentKind.Series),
        (Rx(@"^(?:please\s+)?(?:evaluate|calculate|compute|eval|what\s+is)\s+"), IntentKind.Evaluate),
    ];

    // sum of a_n: "sum 1/n^2 from n = 1 to infinity", "sum k^2 for k from 1 to 10", "sum_{n=0}^{infinity} 1/2^n"
    private static readonly Regex SumWord = Rx(@"^(?:please\s+)?(?:(?:evaluate|calculate|compute|what\s+is)\s+)?(?:the\s+)?(?:infinite\s+)?(?:(?:sum|summation|series\s+sum)(?:\s+(?:of|over)\s+(?:the\s+series\s+)?|\s+|(?=_))|sum\s+of\s+the\s+series\s+|[∑Σ]\s*)");
    private static readonly Regex ProductWord = Rx(@"^(?:please\s+)?(?:(?:evaluate|calculate|compute|what\s+is)\s+)?(?:the\s+)?(?:infinite\s+)?(?:(?:product|prod)(?:\s+(?:of|over)\s+|\s+|(?=_))|[∏Π]\s*)");
    // sum(term, k, lo, hi) and product(term, k, lo, hi)
    private static readonly Regex RangeCall = Rx(@"^(sum|product|prod)\s*\((.*)\)$");
    // analyses of a computed matrix: "eigenvalues of [[..]] * [[..]]"
    private static readonly Regex MatrixAnalysis = Rx(@"^(?:(?:please|the|find|compute|calculate|what\s+are|what\s+is)\s+)*(eigenvalues?|eigen|characteristic\s+polynomial)\b\s*(?:of\s+)?");
    // "recurrence binom(n,k)^2", "recurrence of the sum of binom(n,k)^3 over k in n"
    private static readonly Regex RecurrenceWord = Rx(@"^(?:please\s+)?(?:(?:find|the|a)\s+)*recurrence(?:\s+relation)?(?:\s+(?:of|for))?(?:\s+the)?(?:\s+sum(?:\s+(?:of|over))?(?=[\s_]))?(?:_[a-z])?\s+");
    private static readonly Regex RecurrenceBound = Rx(@"\s+(?:in|as\s+a\s+function\s+of)\s+([a-z])$");
    private static readonly Regex RecurrenceIndex = Rx(@"\s+(?:over|summed\s+over)\s+([a-z])$");
    // "integrate x y over [0,1] x [0,2]", "integrate x y over x in [0,1], y in [0,2]", "integrate x y for x from 0 to 1, y from 0 to 2"
    private static readonly Regex BoxSides = Rx(@"^(?:please\s+)?(?:integrate|integral\s+of|the\s+integral\s+of)\s+(?<f>.+?)\s+(?:over|on)\s+(?:the\s+box\s+)?(?<box>\[[^\[\]]*\](?:\s*(?:x|×|\*)\s*\[[^\[\]]*\])+)$");
    private static readonly Regex BoxNamed = Rx(@"^(?:please\s+)?(?:integrate|integral\s+of|the\s+integral\s+of)\s+(?<f>.+?)\s+(?:over|on|for)\s+(?<ranges>[a-z]\s+(?:in|from|=)\s*.+)$");
    private static readonly Regex NamedRange = Rx(@"^([a-z])\s*(?:(?:in|=)\s*\[\s*([^,\]]+?)\s*,\s*([^,\]]+?)\s*\]|from\s+(.+?)\s+to\s+(.+?))$");
    private static readonly Regex Side2 = Rx(@"\[\s*([^,\]]+?)\s*,\s*([^,\]]+?)\s*\]");
    private static readonly Regex RangeSeparator = Rx(@"\s*(?:,|;|\band\b)\s*(?=[a-z]\s*(?:in\b|from\b|=))");
    private static readonly Regex Politeness = Rx(@"^(?:(?:please|compute|calculate|evaluate|simplify|find|what\s+is)\s+)+");
    private static readonly Regex SumIndexFirst = Rx(@"^_\s*[\{\(]\s*([a-z])\s*=\s*([^\}\)]+?)\s*[\}\)]\s*\^\s*(?:\{([^\}]+)\}|\(([^\)]+)\)|([^\s\{\(]+))\s*(.+)$");
    private static readonly Regex SumRange = Rx(@"(?:\s*,)?\s+(?:(?:for|with|where)\s+)?(?:(?<v>[a-z])\s+)?from\s+(?:(?<v2>[a-z])\s*=\s*)?(?<lo>.+?)\s+to\s+(?<hi>.+)$");
    private static readonly Regex SumDots = Rx(@"(?:\s*,)?\s+(?:(?:for|with|where)\s+)?(?<v>[a-z])\s*=\s*(?<lo>[^=,]+?)\s*(?:\.\.+|…|\s+to\s+)\s*(?<hi>.+)$");
    // limit written "lim x->0 f", "limit as x -> 0 of f", "lim_{x->0} f" or "limit of f at 0"
    private static readonly Regex LimitPointFirst = Rx(@"^(?:_\s*[\{\(]\s*|as\s+)?([a-z])\s*(?:->|→|approaches\s|tends\s+to\s)\s*([^\s\}\)]+(?:\s+from\s+the\s+(?:left|right))?)\s*[\}\)]?\s+(?:of\s+)?(.+)$");
    private static readonly Regex LimitAt = Rx(@"\s+(?:at|near)\s+(?:([a-z])\s*=\s*)?([^=]+)$");
    private static readonly Regex Side = Rx(@"\s*(?:from\s+the\s+)?\b(left|right)(?:\s+side)?$");
    // words that may introduce an ODE and its conditions
    private static readonly Regex OdeIntro = Rx(@"^(?:(?:please\s+)?(?:solve\s+)?(?:the\s+)?(?:differential\s+equation|initial\s+value\s+problem|boundary\s+value\s+problem|ode|ivp|bvp)\s*:?\s+)");
    private static readonly Regex OdeGiven = Rx(@"\s*[,;]?\s+(?:with|where|given|subject\s+to|and)\s+(?:(?:the\s+)?(?:initial|boundary)\s+(?:value|condition)s?\s*:?\s+)?(?=y'*\s*\()|\s*;\s*|\s*[,;]\s*(?:initial|boundary)\s+(?:value|condition)s?\s*:?\s+");
    private static readonly Regex Leibniz = Rx(@"\bd(?:\^?(\d))?\s*y\s*/\s*d\s*[xt](?:\^?\1)?(?![a-z])");
    // words allowed in front of a matrix literal
    private static readonly Regex MatrixWords = Rx(@"^(?:(?:please|compute|calculate|find|what\s+is|show|the|of|a|matrix|det|determinant|inv|inverse|invert|eigen|eigenvalues|eigenvalue|rank|transpose|rref|row|reduce|reduced|echelon|form|characteristic|polynomial)\b\s*|[\(:=]\s*|a\s*=\s*)*$");

    // limit f as x -> a (also: x to a, x approaches a, x → a); the point goes to Upper
    private static readonly Regex LimitPoint = Rx(@"\s+(?:as|when|for)\s+([a-z])\s*(?:->|→|to|approaches|tends\s+to)\s*(.+)$");
    // series of f at x = a to order n (order may also come first)
    private static readonly Regex SeriesOrder = Rx(@"\s+(?:to|up\s+to|of)?\s*(?:order|degree)\s+(\d+)$");
    private static readonly Regex SeriesPoint = Rx(@"\s+(?:at|around|about|near)\s+(?:([a-z])\s*=\s*)?(.+)$");
    private static readonly Regex OdeDerivative = Rx(@"(?<![a-z_])y'");
    private static readonly Regex DerivativeOperator = Rx(@"^d\s*/\s*d\s*([a-z])\s*(?:of\s+)?");
    private static readonly Regex FromTo = Rx(@"\s+(?:from|between)\s+(.+?)\s+(?:to|and)\s+(.+)$");
    private static readonly Regex Bracket = Rx(@"\s+(?:for\s+)?[a-z]\s+in\s+[\[\(]\s*(.+?)\s*,\s*(.+?)\s*[\]\)]$");
    private static readonly Regex WithRespect = Rx(@"\s+(?:with\s+respect\s+to|wrt|w\.r\.t\.?|for|in)\s+([a-z])$");
    private static readonly Regex TrailingDx = Rx(@"(?:^|[\s)\]])d\s*([a-z])$");

    /// <summary>Detects the request in <paramref name="input"/>; never throws, never returns null.</summary>
    public static Intent Detect(string input)
    {
        string text = (input ?? "").Trim().TrimEnd('?', '.').Trim();
        text = text.Replace('−', '-');
        if (VisualCommands.Detect(text) is { } visual) return visual;
        if (RecurrenceWord.Match(text) is { Success: true } rw) return DetectRecurrence(text[rw.Length..].Trim());
        if (DetectBox(text) is { } box) return box;
        if (RangeCall.Match(text) is { Success: true } call && SplitTopLevel(call.Groups[2].Value, ',') is [var term, var index, var first, var last])
            return new Intent(call.Groups[1].Value.StartsWith("s", StringComparison.OrdinalIgnoreCase) ? IntentKind.Sum : IntentKind.Product,
                [term], index.ToLowerInvariant(), first, last);
        if (SumWord.Match(text) is { Success: true } sw) return DetectRange(IntentKind.Sum, text[sw.Length..].Trim());
        if (ProductWord.Match(text) is { Success: true } pw && !text.Contains("[[", StringComparison.Ordinal))
            return DetectRange(IntentKind.Product, text[pw.Length..].Trim());
        string lower = text.ToLowerInvariant();

        IntentKind? kind = null;
        string? variable = null;
        string body = text;

        var d = DerivativeOperator.Match(lower);
        if (d.Success)
        {
            kind = IntentKind.Differentiate;
            variable = d.Groups[1].Value;
            body = text[d.Length..];
        }
        else
        {
            foreach (var (pattern, k) in Leading)
            {
                var m = pattern.Match(lower);
                if (!m.Success) continue;
                kind = k;
                body = text[m.Length..];
                break;
            }
        }

        // a matrix literal [[a, b], [c, d]] anywhere: the leading word (det, inverse, eigenvalues, ...) is only a hint
        int open = text.IndexOf("[[", StringComparison.Ordinal);
        if (open >= 0) return DetectMatrix(text, open);
        // dy/dx is y', d^2y/dx^2 is y''
        if (Leibniz.IsMatch(body))
            body = Leibniz.Replace(body, m => "y" + new string('\'', m.Groups[1].Success ? Math.Clamp(m.Groups[1].Value[0] - '0', 1, 4) : 1));
        if (OdeDerivative.IsMatch(body))
        {
            var intro = OdeIntro.Match(body);
            if (intro.Success) { body = body[intro.Length..]; if (kind is IntentKind.Evaluate) kind = null; }
            body = OdeGiven.Replace(body, ", ");
        }
        // y' or y'' in an equation (with or without "solve"): an ordinary differential equation; conditions follow after commas
        if ((kind is null or IntentKind.Solve) && OdeDerivative.IsMatch(body))
            return new Intent(IntentKind.Ode, [body.Trim()]);
        // several equations separated by commas or semicolons (solve x + y = 3, x - y = 1): a system
        if (kind is null or IntentKind.Solve)
        {
            var eqs = SplitTopLevel(body.Replace(';', ','), ',');
            if (eqs.Count >= 2 && eqs.All(IsEquation)) return new Intent(IntentKind.System, eqs);
        }
        string? lo = null, hi = null;
        if (kind == IntentKind.Limit) return DetectLimit(body.Trim());
        if (kind == IntentKind.Statistics) return new Intent(kind.Value, [body.Trim()]);
        if (kind == IntentKind.Series)
        {
            if (SeriesOrder.Match(body) is { Success: true } so) { lo = so.Groups[1].Value; body = body[..so.Index]; }
            if (SeriesPoint.Match(body) is { Success: true } sp)
            {
                if (sp.Groups[1].Success) variable = sp.Groups[1].Value.ToLowerInvariant();
                hi = sp.Groups[2].Value.Trim();
                body = body[..sp.Index];
            }
            if (SeriesOrder.Match(body) is { Success: true } so2) { lo = so2.Groups[1].Value; body = body[..so2.Index]; }
            return new Intent(kind.Value, [body.Trim()], variable, lo, hi ?? "0");
        }
        var range = FromTo.Match(body);
        if (!range.Success) range = Bracket.Match(body);
        if (range.Success && kind is IntentKind.Integrate or IntentKind.Plot or null)
        {
            lo = range.Groups[1].Value.Trim();
            hi = range.Groups[2].Value.Trim();
            body = body[..range.Index];
            kind ??= IntentKind.Plot;
        }

        var wrt = WithRespect.Match(body);
        if (wrt.Success && kind is not null && kind != IntentKind.Evaluate)
        {
            variable = wrt.Groups[1].Value.ToLowerInvariant();
            body = body[..wrt.Index];
        }

        if (kind == IntentKind.Integrate)
        {
            var dx = TrailingDx.Match(body);
            if (dx.Success)
            {
                variable ??= dx.Groups[1].Value.ToLowerInvariant();
                body = body[..dx.Index];
            }
        }

        body = body.Trim();
        if (kind is null)
        {
            // no keyword: an equation is solved, anything else is simplified and evaluated
            kind = IsEquation(body) ? IntentKind.Solve : IntentKind.Evaluate;
        }

        var operands = kind == IntentKind.Plot ? SplitTopLevel(body, ',') : [body];
        if (kind != IntentKind.Integrate && kind != IntentKind.Plot) { lo = hi = null; }
        return new Intent(kind.Value, operands, variable, lo, hi);
    }

    private static Intent DetectRecurrence(string body)
    {
        string index = "k", bound = "n";
        for (int pass = 0; pass < 2; pass++)
        {
            if (RecurrenceBound.Match(body) is { Success: true } b) { bound = b.Groups[1].Value.ToLowerInvariant(); body = body[..b.Index]; }
            if (RecurrenceIndex.Match(body) is { Success: true } i) { index = i.Groups[1].Value.ToLowerInvariant(); body = body[..i.Index]; }
        }
        return body.Length == 0
            ? Unsupported("A recurrence needs the summand of a sum over k, for example: recurrence binom(n,k)^2.")
            : new Intent(IntentKind.Recurrence, [body], index, bound);
    }

    // operands: the integrand, then variable, lower and upper for each side; an empty variable is chosen by the engine
    private static Intent? DetectBox(string text)
    {
        if (BoxSides.Match(text) is { Success: true } sides)
        {
            var operands = new List<string> { sides.Groups["f"].Value };
            foreach (Match side in Side2.Matches(sides.Groups["box"].Value)) operands.AddRange(["", side.Groups[1].Value, side.Groups[2].Value]);
            return new Intent(IntentKind.BoxIntegral, operands);
        }
        if (BoxNamed.Match(text) is { Success: true } named)
        {
            var operands = new List<string> { named.Groups["f"].Value };
            foreach (var part in RangeSeparator.Split(named.Groups["ranges"].Value))
            {
                if (NamedRange.Match(part.Trim()) is not { Success: true } r) return null;
                int lo = r.Groups[2].Success ? 2 : 4;
                operands.AddRange([r.Groups[1].Value.ToLowerInvariant(), r.Groups[lo].Value, r.Groups[lo + 1].Value]);
            }
            // a single range is an ordinary definite integral
            return operands.Count > 4 ? new Intent(IntentKind.BoxIntegral, operands) : null;
        }
        return null;
    }

    private static Intent Unsupported(string message) => new(IntentKind.Unsupported, [message]);

    private static Intent DetectRange(IntentKind kind, string body)
    {
        string? variable = null, lo = null, hi = null;
        if (SumIndexFirst.Match(body) is { Success: true } first)
        {
            variable = first.Groups[1].Value;
            lo = first.Groups[2].Value;
            hi = first.Groups[3].Success ? first.Groups[3].Value : first.Groups[4].Success ? first.Groups[4].Value : first.Groups[5].Value;
            body = first.Groups[6].Value;
        }
        else if (SumRange.Match(body) is { Success: true } range)
        {
            variable = range.Groups["v2"].Success ? range.Groups["v2"].Value : range.Groups["v"].Success ? range.Groups["v"].Value : null;
            lo = range.Groups["lo"].Value;
            hi = range.Groups["hi"].Value;
            body = body[..range.Index];
        }
        else if (SumDots.Match(body) is { Success: true } dots)
        {
            variable = dots.Groups["v"].Value;
            lo = dots.Groups["lo"].Value;
            hi = dots.Groups["hi"].Value;
            body = body[..dots.Index];
        }
        if (lo is null || body.Trim().Length == 0)
            return Unsupported(kind == IntentKind.Sum
                ? "A sum needs a term and a range, for example: sum 1/n^2 from n = 1 to infinity, or sum k^2 from k = 1 to n."
                : "A product needs a factor and a range, for example: product (1 + 1/k) from k = 1 to 10.");
        return new Intent(kind, [body.Trim()], variable?.ToLowerInvariant(), lo.Trim(), hi!.Trim());
    }

    private static Intent DetectLimit(string body)
    {
        string? variable = null, point = null;
        if (LimitPointFirst.Match(body) is { Success: true } first)
        {
            variable = first.Groups[1].Value;
            point = first.Groups[2].Value;
            body = first.Groups[3].Value;
        }
        else if (LimitPoint.Match(body) is { Success: true } last)
        {
            variable = last.Groups[1].Value;
            point = last.Groups[2].Value;
            body = body[..last.Index];
        }
        else if (LimitAt.Match(body) is { Success: true } at)
        {
            variable = at.Groups[1].Success ? at.Groups[1].Value : null;
            point = at.Groups[2].Value;
            body = body[..at.Index];
        }
        if (point is null)
            return Unsupported("A limit needs the point the variable tends to, for example: limit sin(x)/x as x -> 0.");
        if (Side.Match(point) is { Success: true } side)
            point = point[..side.Index].Trim() + (side.Groups[1].Value.Equals("left", StringComparison.OrdinalIgnoreCase) ? "-" : "+");
        return new Intent(IntentKind.Limit, [body.Trim()], variable?.ToLowerInvariant(), null, point.Trim());
    }

    // one matrix literal, optionally preceded by the operation (det, inverse, ...) and followed by ^-1, ^T or ")", is
    // analysed; everything else with a matrix in it is matrix arithmetic
    private static Intent DetectMatrix(string text, int open)
    {
        int depth = 0, end = -1, total = 0;
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == '[') { depth++; total++; }
            else if (text[i] == ']')
            {
                total--;
                if (--depth == 0 && end < 0 && i > open) end = i + 1;
            }
        }
        if (end < 0 || total != 0)
            return Unsupported("The brackets of the matrix do not match. Write it row by row, for example [[1, 2], [3, 4]].");
        string hint = text[..open].Trim().ToLowerInvariant();
        string rest = text[end..].Replace(" ", "").TrimStart(')').ToLowerInvariant();
        if (rest is "^-1" or "^(-1)") (hint, rest) = ("inverse", "");
        else if (rest is "^t") (hint, rest) = ("transpose", "");
        if (rest.Length == 0 && MatrixWords.IsMatch(hint))
            return new Intent(IntentKind.Matrix, [text[open..end]], null, null, hint);
        if (MatrixAnalysis.Match(text) is { Success: true } analysis)
            return new Intent(IntentKind.MatrixArithmetic, [text[analysis.Length..]], null, null, analysis.Groups[1].Value.ToLowerInvariant());
        return new Intent(IntentKind.MatrixArithmetic, [Politeness.Replace(text, "")]);
    }

    /// <summary>True if the text has a single top-level '=' (not part of &lt;=, &gt;=, ==).</summary>
    public static bool IsEquation(string text)
    {
        int depth = 0, count = 0;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c is '(' or '[' or '{') depth++;
            else if (c is ')' or ']' or '}') depth--;
            else if (c == '=' && depth == 0)
            {
                bool part = (i > 0 && text[i - 1] is '<' or '>' or '!' or '=') || (i + 1 < text.Length && text[i + 1] == '=');
                if (!part) count++;
            }
        }
        return count == 1;
    }

    /// <summary>Splits <c>lhs = rhs</c> at the top-level '='; the right side is "0" if there is none.</summary>
    public static (string Left, string Right) SplitEquation(string text)
    {
        int depth = 0;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c is '(' or '[' or '{') depth++;
            else if (c is ')' or ']' or '}') depth--;
            else if (c == '=' && depth == 0) return (text[..i].Trim(), text[(i + 1)..].Trim());
        }
        return (text.Trim(), "0");
    }

    private static List<string> SplitTopLevel(string text, char separator)
    {
        var parts = new List<string>();
        int depth = 0, start = 0;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c is '(' or '[' or '{') depth++;
            else if (c is ')' or ']' or '}') depth--;
            else if (c == separator && depth == 0)
            {
                parts.Add(text[start..i].Trim());
                start = i + 1;
            }
        }
        parts.Add(text[start..].Trim());
        parts.RemoveAll(p => p.Length == 0);
        return parts.Count == 0 ? [""] : parts;
    }

    private static Regex Rx(string pattern) => new(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
}
