using System.Text.RegularExpressions;

namespace AxiomPlayground.Engine;

/// <summary>What the user wants done with the formula.</summary>
public enum IntentKind { Evaluate, Simplify, Expand, Factor, Differentiate, Integrate, Solve, Plot, Reduce, Limit, Series, Matrix, Statistics, Ode, System }

/// <summary>
/// A detected request. <see cref="Operands"/> are formula texts (several only for plots);
/// <see cref="Variable"/> is null when the engine should choose one; <see cref="Lower"/> and <see cref="Upper"/>
/// are formula texts for a definite integral or a plot range.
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
    private static readonly (Regex Pattern, IntentKind Kind)[] Leading =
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
        (Rx(@"^(?:please\s+)?(?:the\s+)?(?:limit|lim)\s+(?:of\s+)?"), IntentKind.Limit),
        (Rx(@"^(?:please\s+)?(?:the\s+)?(?:taylor\s+(?:series|expansion|polynomial)|maclaurin\s+series|series(?:\s+expansion)?)\s+(?:of\s+)?"), IntentKind.Series),
        (Rx(@"^(?:please\s+)?(?:evaluate|calculate|compute|eval|what\s+is)\s+"), IntentKind.Evaluate),
    ];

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
        if (open >= 0 && text.LastIndexOf("]]", StringComparison.Ordinal) is var close and > 0 && close > open)
            return new Intent(IntentKind.Matrix, [text[open..(close + 2)]], null, null, lower[..open].Trim());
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
        if (kind == IntentKind.Limit && LimitPoint.Match(body) is { Success: true } lp)
        {
            variable = lp.Groups[1].Value.ToLowerInvariant();
            hi = lp.Groups[2].Value.Trim();
            body = body[..lp.Index];
            return new Intent(kind.Value, [body.Trim()], variable, null, hi);
        }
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
