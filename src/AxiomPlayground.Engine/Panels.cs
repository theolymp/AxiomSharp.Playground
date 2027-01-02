using System.Globalization;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Core;

namespace AxiomPlayground.Engine;

/// <summary>
/// A control of a cell: a knob, a slider, a switch, a choice, a number field or an amount of money. <see cref="Value"/> is
/// what it shows now; number fields and amounts keep it exactly in <see cref="Exact"/>.
/// </summary>
public sealed record PanelControl(string Kind, string Name, double Value, double Start, double Min, double Max, bool Log,
    string? Unit, IReadOnlyList<string>? Options, double Step)
{
    /// <summary>The decimals a value may have; null where any are taken.</summary>
    public int? Decimals { get; init; }

    /// <summary>The value of a number field as a fraction in <see cref="Unit"/>, such as <c>1/10</c>.</summary>
    public string? Exact { get; init; }

    /// <summary>The start value of a number field as a fraction.</summary>
    public string? First { get; init; }

    /// <summary>The lower end of a number field as a fraction.</summary>
    public string? Low { get; init; }

    /// <summary>The upper end of a number field as a fraction; null without one.</summary>
    public string? High { get; init; }

    /// <summary>One step of a number field as a fraction.</summary>
    public string? Increment { get; init; }

    /// <summary>The unit a number field is shown in when it is not <see cref="Unit"/>.</summary>
    public string? ShownUnit { get; init; }

    /// <summary>Whether the control is a field with an exact value.</summary>
    public bool IsField => Kind is "number" or "amount";

    internal Rational ExactValue => Exact is null ? Decimal : Rational.Parse(Exact);
    internal Rational? Lowest => IsField ? Low is null ? null : Rational.Parse(Low) : Decimals10(Min);
    internal Rational? Highest => IsField ? High is null ? null : Rational.Parse(High) : Decimals10(Max);
    internal Rational StepSize => Increment is null ? Decimals10(Step) : Rational.Parse(Increment);

    private static Rational Decimals10(double value) => (Rational)Math.Round((decimal)value, 12);

    /// <summary>What the engine gets and a link carries of a number field: the fraction, and the unit it is shown in.</summary>
    public string State => ShownUnit is null ? Exact! : $"{Exact}@{ShownUnit}";

    /// <summary>The number field at another value.</summary>
    public PanelControl With(Rational value) => this with { Exact = value.ToString(), Value = value.ToDouble() };

    /// <summary>The number field in a state a page or a link sent; what is not a value inside the limits leaves it as it is.</summary>
    public PanelControl Restore(string? state)
    {
        if (!IsField || state is null) return this;
        int at = state.IndexOf('@');
        if (!Rational.TryParse(at < 0 ? state : state[..at], out var value) || value < Lowest || (Highest is { } high && value > high)
            || (Kind == "amount" && NumberEntry.Places(value) > Decimals)) return this;
        var restored = With(value);
        return at < 0 ? restored with { ShownUnit = null } : NumberEntry.ShowIn(restored, state[(at + 1)..]);
    }
    /// <summary>
    /// The value the control can take next to <paramref name="value"/>: inside the range, three significant digits on a
    /// logarithmic scale, a multiple of <see cref="Step"/> otherwise. The start value stays as it was written.
    /// </summary>
    public double Snap(double value)
    {
        if (IsField) return Value;
        if (!double.IsFinite(value) || value == Start) return Start;
        value = Math.Clamp(value, Min, Max);
        if (value == Min || value == Max) return value;
        double step = Log ? Math.Pow(10, Math.Floor(Math.Log10(Math.Abs(value))) - 2) : Step;
        if (Log && Decimals is { } places) value = Math.Round(value, places);
        return Math.Clamp(Math.Round((double)Math.Round((decimal)(value / step)) * step, 10), Min, Max);
    }

    // null for no unit and for labels that are no unit of measurement, such as dB
    internal PhysicalUnit? KnownUnit => PhysicalUnit.TryParse(Unit, out var unit) ? unit : null;

    // the decimal the control shows
    internal Rational Decimal
    {
        get
        {
            const long scale = 1_000_000_000;
            return new Rational((System.Numerics.BigInteger)Math.Round((decimal)Value * scale), scale);
        }
    }

    internal double BaseValue => KnownUnit is not { } unit ? IsField ? ExactValue.ToDouble() : Value
        : unit.PiPower == 0 ? new Quantity(ExactValue, unit).SIValueIn(null).ToDouble()
        : ExactValue.ToDouble() * unit.Factor.ToDouble() * Math.Pow(Math.PI, unit.PiPower);

    /// <summary>The control with another value.</summary>
    public PanelControl At(double value) => this with { Value = Snap(value) };

    /// <inheritdoc/>
    public override string ToString() => Kind switch
    {
        "switch" => $"{Name}: {(Value != 0 ? "on" : "off")}",
        "choice" => $"{Name}: {Options![(int)Value]}",
        "number" or "amount" => $"{Name} = {NumberEntry.Write(this, ExactValue)}{(Unit is null ? "" : " " + Unit)}",
        _ => $"{Name} = {Value.ToString("G6", CultureInfo.InvariantCulture)}{(Unit is null ? "" : " " + Unit)}",
    };
}

/// <summary>The values of the controls while a live result is computed.</summary>
public sealed class ControlValues
{
    private readonly LiveCell _cell;

    internal ControlValues(LiveCell cell) => _cell = cell;

    // a control that is read through its variable joins the panel, whether the list names it or not
    private PanelControl Find(PanelControl control) => _cell.Join(control);

    private PanelControl Find(string name) => _cell.Named(name);

    /// <summary>
    /// The value of a control as a number in the base unit: <c>v[time]</c> of a knob that shows 300 ms is 0.3, 2 kHz are
    /// 2000, 30 % are 0.3 and 45 deg are π/4. Without a unit, or with a label such as dB, it is the number the control shows.
    /// </summary>
    public double this[PanelControl control] => Find(control).BaseValue;

    /// <summary>The value of the control with this name, in the base unit.</summary>
    public double this[string name] => Find(name).BaseValue;

    /// <summary>The number the control shows, in the unit it shows: 300 for 300 ms.</summary>
    public double Shown(PanelControl control) => Find(control).Value;

    /// <summary>The value in the base unit as an exact fraction: 3/10 for 300 ms.</summary>
    public Rational Exact(PanelControl control)
    {
        var found = Find(control);
        if (found.KnownUnit is not { } unit) return found.ExactValue;
        if (unit.PiPower != 0)
            throw new PlainMessageException($"{found.Unit} contains π in the base unit, so {found.Name} has no exact fraction: read v[...] or v.Quantity(...).");
        return new Quantity(found.ExactValue, unit).SIValueIn(null);
    }

    /// <summary>The amount of money of a field made by <c>Amount</c>, exactly.</summary>
    public AxiomSharp.Finance.Money Money(PanelControl control)
    {
        var found = Find(control);
        return found.Kind == "amount"
            ? new AxiomSharp.Finance.Currency(found.Unit!, found.Decimals!.Value).Amount(found.ExactValue)
            : throw new PlainMessageException($"{found.Name} is not an amount of money: make it with Amount(...).");
    }

    /// <summary>The value with its unit, for calculations that keep the units: <c>v.Quantity(time).In("s")</c>.</summary>
    public Quantity Quantity(PanelControl control)
    {
        var found = Find(control);
        return found.KnownUnit is { } unit
            ? new Quantity(found.ExactValue, unit)
            : throw new PlainMessageException($"{found.Name} has no unit that can be converted: give it one, for example unit: \"ms\".");
    }

    /// <summary>The number the control shows, rounded to a whole number.</summary>
    public int Whole(PanelControl control) => (int)Math.Round(Find(control).Value);

    /// <summary>Whether a switch is on.</summary>
    public bool On(PanelControl control) => Find(control).Value != 0;

    /// <summary>The chosen text of a choice.</summary>
    public string Option(PanelControl control)
    {
        var found = Find(control);
        return found.Options?[(int)found.Value] ?? throw new PlainMessageException($"{control.Name} is not a choice.");
    }

    /// <summary>The value chosen in a <c>Choice&lt;T&gt;</c> of an enumeration.</summary>
    public T Chosen<T>(PanelControl control) where T : struct, Enum
    {
        var found = Find(control);
        return found.Options is { } options && options.Count == Enum.GetValues<T>().Length
            ? Enum.GetValues<T>()[(int)found.Value]
            : throw new PlainMessageException($"{control.Name} is not a choice of {typeof(T).Name}.");
    }
}

/// <summary>What one evaluation of a live cell shows.</summary>
public sealed record LiveOutput(string? Latex, string? Text, string Console, Picture? Picture, string? Error, double ElapsedMs,
    RackChain? Chain = null, Precision Precision = Precision.None, IReadOnlyList<PanelControl>? Controls = null);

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
        if (controls.Count > MaxControls) throw new PlainMessageException(TooMany);
        if (controls.Select(c => c.Name).Distinct().Count() != controls.Count)
            throw new PlainMessageException("Every control of a panel needs a name of its own.");
        Controls = [.. controls.Select(NotebookHelpers.Set)];
        _compute = compute;
    }

    public IReadOnlyList<PanelControl> Controls { get; private set; }

    private const int MaxControls = 16;
    private const string TooMany = "A panel takes at most sixteen controls.";

    // what the page last sent, also for a control that only a later evaluation reads
    private readonly Dictionary<string, double> _moved = [];
    private readonly Dictionary<string, string> _typed = [];
    private bool _unknownName;

    internal PanelControl Join(PanelControl control)
    {
        if (Controls.FirstOrDefault(c => c.Name == control.Name) is { } found)
        {
            if ((found.Kind, found.Min, found.Max, found.Start, found.Log, found.Low, found.High, found.First)
                != (control.Kind, control.Min, control.Max, control.Start, control.Log, control.Low, control.High, control.First))
                throw new PlainMessageException($"Two different controls are named {control.Name}: every control of a panel needs a name of its own.");
            return found;
        }
        if (Controls.Count >= MaxControls) throw new PlainMessageException(TooMany);
        var joined = _typed.TryGetValue(control.Name, out var typed) ? control.Restore(typed)
            : _moved.TryGetValue(control.Name, out var value) ? control.At(value) : control;
        Controls = [.. Controls, joined];
        return joined;
    }

    internal PanelControl Named(string name)
    {
        if (Controls.FirstOrDefault(c => c.Name == name) is { } found) return found;
        _unknownName = true;
        throw new PlainMessageException($"There is no control named {name} here. Read the control through its variable, then it appears by itself:\n"
            + $"var f = Knob(\"{name}\", 0, 100, 50);\nLive(v => v[f])");
    }

    /// <summary>The sound of a rack; its computation yields the stages.</summary>
    internal RackSource? Source { get; init; }

    /// <summary>The samples a rack plays, per channel, at the rate of its source.</summary>
    internal double[][] Signal { get; init; } = [];

    /// <summary>The stages of a rack at the current control values.</summary>
    internal IReadOnlyList<RackPiece> Pieces { get; private set; } = [];

    /// <summary>The rack this one plays behind.</summary>
    internal LiveCell? Upstream { get; init; }

    /// <summary>The stages of the racks before this one and its own, at their current control values.</summary>
    internal IReadOnlyList<RackPiece> Chained => [.. Upstream?.Chained ?? [], .. Pieces];

    private bool _computed;

    // a rack that is chained before it was ever shown is computed once, so that its stages are known
    internal void EnsureComputed()
    {
        if (_computed) return;
        var scope = NotebookHelpers.Scope;
        var error = Evaluate(null).Error;
        NotebookHelpers.Scope = scope;
        if (error is not null) throw new PlainMessageException("The rack before this one does not work: " + error);
    }

    // what reaches this rack's own stages: the source, behind the racks before; a picture of waves needs its start only
    private double[][] Heard(IReadOnlyList<RackPiece> pieces)
        => Upstream is null || pieces.All(p => p.Linear) ? Signal
            : RackStage.Render(Upstream.Chained, [.. Signal.Select(c => c.Take(Source!.SampleRate / 2).ToArray())]);

    /// <summary>The panel with the result at the current values.</summary>
    internal Picture Show()
    {
        var output = Evaluate(null);
        // a rack that cannot be built, or a panel that asks for a control nobody gave it, shows the message only
        if (output.Error is not null && (Source is not null || _unknownName)) throw new PlainMessageException(output.Error);
        return new(output.Picture?.Svg ?? "", Panel: new PanelView(Controls, output, Source));
    }

    /// <summary>
    /// The result at <paramref name="values"/> (by control name; missing ones keep their value). An exception of the cell
    /// is part of the result: the controls stay usable.
    /// </summary>
    public LiveOutput Evaluate(IReadOnlyDictionary<string, double>? values, IReadOnlyDictionary<string, string>? texts = null)
    {
        foreach (var (name, state) in texts ?? new Dictionary<string, string>()) _typed[name] = state;
        if (texts is not null) Controls = [.. Controls.Select(c => texts.TryGetValue(c.Name, out var t) ? c.Restore(t) : c)];
        foreach (var (name, value) in values ?? new Dictionary<string, double>()) _moved[name] = value;
        if (values is not null) Controls = [.. Controls.Select(c => values.TryGetValue(c.Name, out var v) ? c.At(v) : c)];
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var writer = new StringWriter();
        var previous = Console.Out;
        string? latex = null, text = null, error = null;
        var precision = Precision.None;
        Picture? picture = null;
        RackChain? chain = null;
        try
        {
            Console.SetOut(writer);
            NotebookHelpers.Scope = _scope;
            var value = _compute(new ControlValues(this));
            if (value is LiveCell) throw new PlainMessageException("Live cannot be nested.");
            if (Source is not null)
            {
                var pieces = Pieces = RackStage.Compile((RackStage[])value!, Source.SampleRate);
                chain = RackStage.Chain(pieces);
                value = RackStage.Picture(pieces, Heard(pieces), Source.SampleRate);
                _computed = true;
            }
            (latex, text) = NotebookRunner.Describe(value);
            precision = Exactness.Of(value);
            // a picture of a live result is replaced as a whole: the interactive layer of the page would start over each time
            picture = NotebookRunner.Draw(value) is { } drawn ? drawn with { Live = null } : null;
            NotebookHelpers.CheckBudget();
        }
        catch (OperationCanceledException) { error = NotebookHelpers.Budget?.Stopped ?? "The cell was cancelled."; }
        catch (Exception ex) when (ex is not OutOfMemoryException) { error = NotebookRunner.Message(ex); }
        finally { Console.SetOut(previous); }
        return new LiveOutput(latex, picture is null ? text : null, writer.ToString(), picture, error, clock.Elapsed.TotalMilliseconds, chain,
            picture is null && error is null ? precision : Precision.None, Controls);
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
