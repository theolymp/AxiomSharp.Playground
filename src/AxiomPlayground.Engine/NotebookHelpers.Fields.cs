using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Finance;
using AxiomSharp.Units.Core;

namespace AxiomPlayground.Engine;

public static partial class NotebookHelpers
{
    /// <summary>
    /// A field to type a number into, with minus and plus buttons: <c>var n = Number("people", 2, 60, 23);</c>. It takes as
    /// many decimals as its arguments have (a field with a unit at least two) unless <paramref name="decimals"/> says
    /// otherwise; <c>v.Exact(n)</c> is the typed value as an exact fraction in the base unit, so a field with unit % gives
    /// 3/10 for 30.
    /// </summary>
    public static PanelControl Number(string name, decimal min, decimal max, decimal start, string? unit = null, int? decimals = null,
        decimal step = 0)
    {
        if (!(min < max && start >= min && start <= max))
            throw new PlainMessageException($"The number field {name} needs a start value between its ends.");
        if (step < 0) throw new PlainMessageException($"The number field {name} needs a step that is not negative.");
        int needed = Math.Max(Math.Max(NumberEntry.Places(min), NumberEntry.Places(max)), Math.Max(NumberEntry.Places(start), NumberEntry.Places(step)));
        int places = decimals ?? (unit is null ? needed : Math.Max(needed, 2));
        if (places is < 0 or > 12 || places < needed)
            throw new PlainMessageException($"The number field {name} needs between {needed} and 12 decimals.");
        return Field("number", name, min, max, start, unit, places, step);
    }

    /// <summary>
    /// A number field for a quantity, in the unit of its start value: <c>Number("drop", 1.Meters(), 100.Meters(), 20.Meters())</c>.
    /// The limits may be given in other units of the same dimension.
    /// </summary>
    public static PanelControl Number(string name, Quantity min, Quantity max, Quantity start, int? decimals = null)
    {
        ArgumentNullException.ThrowIfNull(min);
        ArgumentNullException.ThrowIfNull(max);
        ArgumentNullException.ThrowIfNull(start);
        var unit = start.Unit;
        if (min.Unit.Dimensions != unit.Dimensions || max.Unit.Dimensions != unit.Dimensions)
            throw new PlainMessageException($"The limits of {name} need the dimension of its start value, {unit.Symbol}.");
        Rational low = min.ConvertTo(unit).Value, high = max.ConvertTo(unit).Value;
        if (!(low < high && start.Value >= low && start.Value <= high))
            throw new PlainMessageException($"The number field {name} needs a start value between its ends.");
        int needed = NumberEntry.Places(start.Value);
        int places = decimals ?? Math.Max(needed <= 12 ? needed : 12, 2);
        if (places is < 0 or > 12 || places < needed)
            throw new PlainMessageException($"The number field {name} needs between {needed} and 12 decimals.");
        return Field("number", name, low, high, start.Value, unit.Symbol, places, Rational.Zero);
    }

    /// <summary>
    /// A field for an amount of money: <c>var price = Amount("price", 30_000.Euros());</c>. It takes the decimals of the
    /// currency, starts at zero unless <paramref name="min"/> says otherwise and has no upper end without
    /// <paramref name="max"/>. <c>v.Money(price)</c> reads it.
    /// </summary>
    public static PanelControl Amount(string name, Money start, Money? min = null, Money? max = null, Money? step = null)
    {
        ArgumentNullException.ThrowIfNull(start);
        var currency = start.Currency;
        foreach (var other in new[] { min, max, step })
            if (other is not null && other.Currency != currency)
                throw new PlainMessageException($"The limits of {name} must be amounts in {currency.Code} like its start value.");
        if (new[] { start, min, max, step }.Any(m => m is not null && (!m.IsExact || NumberEntry.Places(m.Value) > currency.Decimals)))
            throw new PlainMessageException($"{name} takes exact amounts with at most {currency.Decimals} decimals ({currency.Code}).");
        var low = min?.Value ?? Rational.Zero;
        if (!(start.Value >= low && (max is null || start.Value <= max.Value)))
            throw new PlainMessageException($"The amount {name} needs a start value between its ends.");
        if (step is not null && step.Value <= Rational.Zero) throw new PlainMessageException($"The amount {name} needs a positive step.");
        return Field("amount", name, low, max?.Value, start.Value, currency.Code, currency.Decimals, step?.Value ?? Rational.Zero);
    }

    /// <summary>A knob with exact limits that shows and keeps so many decimals: <c>Knob("q", 0.1m, 10m, 0.7m, 1)</c>.</summary>
    public static PanelControl Knob(string name, decimal min, decimal max, decimal start, int decimals, string? unit = null, bool log = false)
        => Decimal("knob", name, min, max, start, decimals, unit, log);

    /// <summary>A slider with exact limits and so many decimals: <c>Slider("p", 0m, 1m, 0.25m, 2)</c>.</summary>
    public static PanelControl Slider(string name, decimal min, decimal max, decimal start, int decimals, string? unit = null, bool log = false)
        => Decimal("slider", name, min, max, start, decimals, unit, log);

    private static PanelControl Decimal(string kind, string name, decimal min, decimal max, decimal start, int decimals, string? unit, bool log)
    {
        if (decimals is < 0 or > 9 || new[] { min, max, start }.Any(v => NumberEntry.Places(v) > decimals))
            throw new PlainMessageException($"The {kind} {name} needs 0 to 9 decimals, enough for its ends and start value.");
        var unitStep = 1m;
        for (int i = 0; i < decimals; i++) unitStep /= 10;
        var range = Range(kind, name, (double)min, (double)max, (double)start, unit, log, (double)unitStep);
        return range with { Decimals = decimals };
    }

    private static PanelControl Field(string kind, string name, Rational min, Rational? max, Rational start, string? unit, int decimals,
        Rational step)
    {
        if (step.IsZero)
        {
            // a hundredth of the size of the start value, and never finer than the decimals allow
            var least = new Rational(1, System.Numerics.BigInteger.Pow(10, decimals));
            var size = Rational.One;
            if (!start.IsZero)
            {
                var magnitude = Rational.Abs(start);
                while (size * 10 <= magnitude) size *= 10;
                while (size > magnitude) size /= 10;
                size /= 100;
            }
            step = size < least ? least : size;
        }
        var control = new PanelControl(kind, name, start.ToDouble(), start.ToDouble(), min.ToDouble(), max?.ToDouble() ?? double.MaxValue,
            false, unit, null, step.ToDouble())
        {
            Decimals = decimals,
            Exact = start.ToString(),
            First = start.ToString(),
            Low = min.ToString(),
            High = max?.ToString(),
            Increment = step.ToString(),
        };
        return Set(control);
    }
}
