namespace AxiomPlayground.Engine;

/// <summary>
/// Work that the first completion and the first cell run would otherwise pay for: reading the metadata references,
/// binding their symbols and compiling the code on these paths. The engine worker runs it in the background, one step at
/// a time, so that a request from the page waits for at most the step in progress. Nothing of it reaches a session.
/// </summary>
public static class WarmUp
{
    private const string Cell = "var f = x * x * Sin(x);\n";

    // no documentation: its files are loaded by steps of the worker script
    private static readonly LanguageService Language = new(new DocIndex());

    private static readonly Action[] Steps =
    [
        () => NotebookRunner.References(),
        // the usings and the first binding of a call, then the members of a value, then every name in scope
        () => Language.Signatures(Cell + "Sin(", Cell.Length + 4),
        () => Language.Complete(Cell + "f.", Cell.Length + 2),
        // Ctrl+Space: the long list, whose signatures are then cached
        () => Language.Complete(Cell, Cell.Length),
        () => new NotebookRunner().Run(Cell + "f.Differentiate(x)"),
    ];

    /// <summary>Runs step <paramref name="step"/> (from 0); false when there is no such step.</summary>
    public static bool Run(int step)
    {
        if (step < 0 || step >= Steps.Length) return false;
        Steps[step]();
        return true;
    }
}
