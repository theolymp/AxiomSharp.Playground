namespace AxiomPlayground.Engine;

/// <summary>
/// Completion, signature help and symbol information for the formula line, from <see cref="CommandCatalog"/>. Pure code
/// without the compiler, so the page answers itself, also while the engine is busy.
/// </summary>
public static class FormulaAssist
{
    private static readonly string[] Constants = ["pi", "e", "infinity"];

    private static bool IsWord(char c) => char.IsLetterOrDigit(c);

    private static (int Start, int End) WordAt(string text, int position)
    {
        int start = position, end = position;
        while (start > 0 && IsWord(text[start - 1])) start--;
        while (end < text.Length && IsWord(text[end])) end++;
        return (start, end);
    }

    // the command whose keyword starts the line (the longest keyword wins), and where the keyword ends
    private static (CommandInfo Command, int End)? CommandAt(string text)
    {
        int offset = text.Length - text.TrimStart().Length;
        if (text.AsSpan(offset).StartsWith("please ", StringComparison.OrdinalIgnoreCase)) offset += "please ".Length;
        var found = CommandCatalog.All
            .SelectMany(c => c.Keywords.Select(k => (Command: c, Keyword: k)))
            .Where(p => text.AsSpan(offset).StartsWith(p.Keyword, StringComparison.OrdinalIgnoreCase)
                && (offset + p.Keyword.Length == text.Length || !IsWord(text[offset + p.Keyword.Length])))
            .OrderByDescending(p => p.Keyword.Length)
            .ToList();
        if (found.Count == 0) return null;
        var (command, keyword) = found[0];
        // a keyword shared by several commands: the one the detector would pick for the whole line
        var kind = IntentDetector.Detect(text).Kind;
        var detected = found.FirstOrDefault(p => p.Keyword.Length == keyword.Length && p.Command.Kind == kind).Command;
        return (detected ?? command, offset + keyword.Length);
    }

    public static Completion Complete(string text, int position)
    {
        position = Math.Clamp(position, 0, text.Length);
        int from = WordAt(text, position).Start;
        if (from < position && char.IsDigit(text[from])) return new Completion(from, []);
        var items = new List<CompletionItem>();
        var before = text[..from].Trim();
        if (before.Length == 0 || before.Equals("please", StringComparison.OrdinalIgnoreCase))
            items.AddRange(CommandCatalog.All.GroupBy(c => c.Keywords[0])
                .Select(g => new CompletionItem(g.Key, "command", g.First().Syntax, 0, null, g.First().Description, g.Count())));
        else if (CommandAt(text[..from]) is var (command, _))
            items.AddRange(command.Parameters.Where(p => p.Keyword is { Length: > 1 })
                .Select(p => new CompletionItem(p.Keyword!, "keyword", p.Label, 0, null, p.Description)));
        items.AddRange(CommandCatalog.Functions.Select(f => new CompletionItem(f.Name, "function", f.Signature, 1, null, f.Description)));
        items.AddRange(Constants.Select(c => new CompletionItem(c, "constant", "", 2)));
        return new Completion(from, items);
    }

    public static SignatureHelp? Signatures(string text, int position)
    {
        position = Math.Clamp(position, 0, text.Length);
        if (CallAt(text, position) is var (function, argument))
        {
            var parameters = function.Parameters.Select(p => new ParameterHelp(p.Label, p.Label)).ToList();
            return new SignatureHelp([new SignatureItem(function.Signature, parameters, argument < parameters.Count ? argument : -1,
                new DocEntry(function.Description))], 0);
        }
        if (CommandAt(text) is not var (command, end) || position <= end) return null;
        var typed = text[end..position];
        // the last introducing word before the cursor names the part being typed
        int active = 0, last = -1;
        for (int i = 1; i < command.Parameters.Count; i++)
        {
            if (command.Parameters[i].Keyword is not { } keyword) continue;
            int at = LastOutsideBrackets(typed, keyword);
            if (at > last) (active, last) = (i, at);
        }
        var parts = command.Parameters.Select(p => new ParameterHelp(p.Label, p.Label)).ToList();
        var doc = new DocEntry(command.Description, command.Parameters.Select(p => new DocItem(p.Label, p.Description)).ToList(),
            Returns: command.Result, Remarks: "Example: " + command.Example);
        return new SignatureHelp([new SignatureItem(command.Syntax, parts, active, doc)], 0);
    }

    private static int LastOutsideBrackets(string text, string keyword)
    {
        int depth = 0, found = -1;
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] is '(' or '[' or '{') depth++;
            else if (text[i] is ')' or ']' or '}') depth--;
            if (depth != 0 || string.Compare(text, i, keyword, 0, keyword.Length, StringComparison.OrdinalIgnoreCase) != 0) continue;
            // a word keyword stands on its own
            if (IsWord(keyword[0]) && (i > 0 && IsWord(text[i - 1]) || i + keyword.Length < text.Length && IsWord(text[i + keyword.Length]))) continue;
            found = i;
        }
        return found;
    }

    // the innermost unclosed call of a known function, with the number of the argument at the cursor
    private static (CommandCatalog.FunctionInfo Function, int Argument)? CallAt(string text, int position)
    {
        int depth = 0, commas = 0;
        for (int i = position - 1; i >= 0; i--)
        {
            char c = text[i];
            if (c is ')' or ']') depth++;
            else if (c is '(' or '[')
            {
                if (depth > 0) { depth--; continue; }
                var name = text[WordAt(text, i).Start..i];
                if (c == '(' && CommandCatalog.Functions.FirstOrDefault(f => f.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) is { } function)
                    return (function, commas);
                commas = 0;
            }
            else if (c == ',' && depth == 0) commas++;
        }
        return null;
    }

    public static SymbolDetails? Describe(string text, int position)
    {
        position = Math.Clamp(position, 0, text.Length);
        var (start, end) = WordAt(text, position);
        var word = text[start..end];
        if (CommandCatalog.Functions.FirstOrDefault(f => f.Name.Equals(word, StringComparison.OrdinalIgnoreCase)) is { } function)
            return new SymbolDetails(function.Name, "function", function.Signature, new DocEntry(function.Description, Remarks: "Example: " + function.Example), 1, start, end);
        if (CommandAt(text) is var (command, keywordEnd) && position <= keywordEnd)
        {
            var doc = new DocEntry(command.Description, command.Parameters.Select(p => new DocItem(p.Label, p.Description)).ToList(),
                Returns: command.Result, Remarks: "Example: " + command.Example);
            return new SymbolDetails(command.Name, "command", command.Syntax, doc, 1, text.Length - text.TrimStart().Length, keywordEnd);
        }
        return null;
    }
}
