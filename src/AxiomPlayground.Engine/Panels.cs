using System.Globalization;
using AxiomSharp.Core.NumberSystems;

namespace AxiomPlayground.Engine;

/// <summary>A control of a cell: a knob, a slider, a switch or a choice. <see cref="Value"/> is what it shows now.</summary>
public sealed record PanelControl(string Kind, string Name, double Value, double Start, double Min, double Max, bool Log,
    string? Unit, IReadOnlyList<string>? Options, double Step)
{
    /// <summary>
    /// The value the control can take next to <paramref name="value"/>: inside the range, three significant digits on a
    /// logarithmic scale, a multiple of <see cref="Step"/> otherwise. The start value stays as it was written.
    /// </summary>
    public double Snap(double value)
    {
        if (!double.IsFinite(value) || value == Start) return Start;
        value = Math.Clamp(value, Min, Max);
        if (value == Min || value == Max) return value;
        double step = Log ? Math.Pow(10, Math.Floor(Math.Log10(Math.Abs(value))) - 2) : Step;
        return Math.Clamp(Math.Round((double)Math.Round((decimal)(value / step)) * step, 10), Min, Max);
    }

    /// <summary>The control with another value.</summary>
    public PanelControl At(double value) => this with { Value = Snap(value) };

    /// <inheritdoc/>
    public override string ToString() => Kind switch
    {
        "switch" => $"{Name}: {(Value != 0 ? "on" : "off")}",
        "choice" => $"{Name}: {Options![(int)Value]}",
        _ => $"{Name} = {Value.ToString("G6", CultureInfo.InvariantCulture)}{(Unit is null ? "" : " " + Unit)}",
    };
}

/// <summary>The values of the controls while a live result is computed.</summary>
public sealed class ControlValues
{
    private readonly IReadOnlyList<PanelControl> _controls;

    internal ControlValues(IReadOnlyList<PanelControl> controls) => _controls = controls;

    private PanelControl Find(string name) => _controls.FirstOrDefault(c => c.Name == name)
        ?? throw new PlainMessageException($"There is no control named {name} here.");

    /// <summary>The value of a control as a number: <c>v[gain]</c>.</summary>
    public double this[PanelControl control] => Find(control.Name).Value;

    /// <summary>The value of the control with this name.</summary>
    public double this[string name] => Find(name).Value;

    /// <summary>The value as an exact fraction of the decimal the control shows.</summary>
    public Rational Exact(PanelControl control)
    {
        var value = (decimal)Find(control.Name).Value;
        const long scale = 1_000_000_000;
        return new Rational((System.Numerics.BigInteger)Math.Round(value * scale), scale);
    }

    /// <summary>The value rounded to a whole number.</summary>
    public int Whole(PanelControl control) => (int)Math.Round(Find(control.Name).Value);

    /// <summary>Whether a switch is on.</summary>
    public bool On(PanelControl control) => Find(control.Name).Value != 0;

    /// <summary>The chosen text of a choice.</summary>
    public string Option(PanelControl control)
    {
        var found = Find(control.Name);
        return found.Options?[(int)found.Value] ?? throw new PlainMessageException($"{control.Name} is not a choice.");
    }
}

/// <summary>What one evaluation of a live cell shows.</summary>
public sealed record LiveOutput(string? Latex, string? Text, string Console, Picture? Picture, string? Error, double ElapsedMs,
    RackChain? Chain = null);

/// <summary>The controls of a cell and the result at their values, as the page shows them.</summary>
public sealed record PanelView(IReadOnlyList<PanelControl> Controls, LiveOutput Output, RackSource? Source = null);

/// <summary>A cell value that is computed again while its controls move. It stays in the engine.</summary>
public sealed class LiveCell
{
    private readonly Func<ControlValues, object?> _compute;
    private readonly IReadOnlyDictionary<string, object?> _scope = NotebookHelpers.Scope;

    internal LiveCell(IReadOnlyList<PanelControl> controls, Func<ControlValues, object?> compute)
    {
        ArgumentNullException.ThrowIfNull(controls);
        ArgumentNullException.ThrowIfNull(compute);
        if (controls.Count is 0 or > 16) throw new PlainMessageException("A panel takes one to sixteen controls.");
        if (controls.Select(c => c.Name).Distinct().Count() != controls.Count)
            throw new PlainMessageException("Every control of a panel needs a name of its own.");
        var states = NotebookHelpers.ControlStates;
        Controls = [.. controls.Select(c => states?.TryGetValue(c.Name, out var v) == true ? c.At(v) : c)];
        _compute = compute;
    }

    public IReadOnlyList<PanelControl> Controls { get; private set; }

    /// <summary>The sound of a rack; its computation yields the stages.</summary>
    internal RackSource? Source { get; init; }

    /// <summary>The panel with the result at the current values.</summary>
    internal Picture Show()
    {
        var output = Evaluate(null);
        return new(output.Picture?.Svg ?? "", Panel: new PanelView(Controls, output, Source));
    }

    /// <summary>
    /// The result at <paramref name="values"/> (by control name; missing ones keep their value). An exception of the cell
    /// is part of the result: the controls stay usable.
    /// </summary>
    public LiveOutput Evaluate(IReadOnlyDictionary<string, double>? values)
    {
        if (values is not null) Controls = [.. Controls.Select(c => values.TryGetValue(c.Name, out var v) ? c.At(v) : c)];
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var writer = new StringWriter();
        var previous = Console.Out;
        string? latex = null, text = null, error = null;
        Picture? picture = null;
        RackChain? chain = null;
        try
        {
            Console.SetOut(writer);
            NotebookHelpers.Scope = _scope;
            var value = _compute(new ControlValues(Controls));
            if (value is LiveCell) throw new PlainMessageException("Live cannot be nested.");
            if (Source is not null)
            {
                chain = RackStage.Chain((RackStage[])value!, Source.SampleRate);
                value = RackStage.Picture(chain, Source.SampleRate);
            }
            (latex, text) = NotebookRunner.Describe(value);
            // a picture of a live result is replaced as a whole: the interactive layer of the page would start over each time
            picture = NotebookRunner.Draw(value) is { } drawn ? drawn with { Live = null } : null;
            NotebookHelpers.CheckBudget();
        }
        catch (OperationCanceledException) { error = NotebookHelpers.Budget?.Stopped ?? "The cell was cancelled."; }
        catch (Exception ex) when (ex is not OutOfMemoryException) { error = NotebookRunner.Message(ex); }
        finally { Console.SetOut(previous); }
        return new LiveOutput(latex, picture is null ? text : null, writer.ToString(), picture, error, clock.Elapsed.TotalMilliseconds, chain);
    }
}

/// <summary>Runs one piece of work at a time and always only the newest request: what arrives meanwhile replaces what waits.</summary>
public sealed class LatestOnly<T>(Func<T, Task> work)
{
    private T? _waiting;
    private bool _has, _running;

    public async Task PostAsync(T value)
    {
        _waiting = value;
        _has = true;
        if (_running) return;
        _running = true;
        try
        {
            while (_has)
            {
                var next = _waiting!;
                _has = false;
                await work(next);
            }
        }
        finally { _running = false; }
    }
}
