using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Core;

namespace AxiomPlayground.Engine;

/// <summary>Whether a typed text gives a value.</summary>
public enum EntryStatus
{
    /// <summary>Not a value: the message says why. The zero value never means success.</summary>
    Invalid,

    /// <summary>The number is not finished yet, such as <c>-</c> or <c>1.</c>.</summary>
    Unfinished,

    /// <summary>A value inside the limits.</summary>
    Valid,
}

/// <summary>What a typed text means: the exact value in the unit of the control and the unit it was typed in.</summary>
public readonly record struct Entry(EntryStatus Status, Rational Value, string? Unit, string? Message);

/// <summary>What a number field shows. <see cref="State"/> is what the engine gets and a link carries.</summary>
public sealed record FieldView(string Text, string? Unit, IReadOnlyList<string> Units, bool AtMin, bool AtMax, string Range,
    string? Error, string State);

/// <summary>
/// The text of number fields, knob and slider readouts: reading it exactly (point or comma, grouping, units), stepping,
/// changing the unit and writing it. No binary floating-point number is involved.
/// </summary>
public static partial class NumberEntry
{
    private const int MaxLength = 40, OtherUnitDecimals = 12;

    // the symbols a field offers beside its own, filtered by dimension
    private static readonly string[] Offered =
    [
        "mm", "cm", "m", "km", "in", "ft", "mi", "g", "kg", "t", "lb", "ms", "s", "min", "h", "d", "Hz", "kHz", "MHz", "GHz",
        "mV", "V", "kV", "mA", "A", "mW", "W", "kW", "MW", "J", "kJ", "MJ", "kWh", "Pa", "kPa", "MPa", "bar", "psi",
        "°C", "K", "°F", "m/s", "km/h", "mL", "L", "m^3", "Ω", "kΩ", "MΩ", "pF", "nF", "µF", "µH", "mH", "H", "N", "kN",
        "deg", "gon", "arcmin",
    ];

    [GeneratedRegex(@"^(?<sign>[+\-−]?)\s*(?<digits>[\d.,'\s  ]*)(?<exp>[eE][+\-]?\d+)?(?<unit>.*)$", RegexOptions.Singleline)]
    private static partial Regex Parts();

    /// <summary>The units of the same dimension that convert exactly, the unit of the control first; empty without a choice.</summary>
    public static IReadOnlyList<string> UnitsOf(PanelControl control)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.Kind == "amount" || control.KnownUnit is not { } own) return [];
        var others = Offered.Where(s => s != control.Unit && PhysicalUnit.TryParse(s, out var u) && Converts(own, u)
            && !(u.Factor == own.Factor && u.Offset == own.Offset)).ToList();
        return others.Count == 0 ? [] : [control.Unit!, .. others];
    }

    // plain numbers (%, rad) are not offered in one another: 30 % and 0.3 rad would only look alike
    private static bool Converts(PhysicalUnit from, PhysicalUnit to)
        => from.Dimensions == to.Dimensions && from.PiPower == to.PiPower && (!from.Dimensions.IsDimensionless || from.PiPower != 0);

    private static Rational Convert(Rational value, PhysicalUnit from, PhysicalUnit to) => new Quantity(value, from).ConvertTo(to).Value;

    /// <summary>
    /// The value of <paramref name="text"/> for <paramref name="control"/>, in the control's unit;
    /// <paramref name="shown"/> is the unit a number without one is meant in (the control's unit when null).
    /// </summary>
    public static Entry Read(PanelControl control, string? text, string? shown = null)
    {
        ArgumentNullException.ThrowIfNull(control);
        var trimmed = (text ?? "").Trim().TrimStart('≈').Trim();
        if (trimmed.Length == 0) return Unfinished("Type a number.");
        if (trimmed.Length > MaxLength) return Invalid("That is too long for a number.");
        var parts = Parts().Match(trimmed);
        var digits = parts.Groups["digits"].Value.Trim();
        var unit = parts.Groups["unit"].Value.Trim();
        var exponent = parts.Groups["exp"].Value;
        if (digits.Length == 0)
            return unit.Length == 0 ? Unfinished("Finish the number.") : Invalid($"\"{trimmed}\" does not start with a number.");
        if (digits[^1] is '.' or ',' && unit.Length == 0 && exponent.Length == 0) return Unfinished("Finish the number.");
        if (unit is "e" or "e+" or "e-" or "E") return Unfinished("Finish the number.");
        // three digits behind the only separator of an amount are thousands: 1.234 EUR has no other reading
        bool thousands = control is { Kind: "amount", Decimals: < 3 };
        if (Number(digits, thousands, out var number) is { } problem) return Invalid(problem);
        if (exponent.Length > 0)
        {
            if (!int.TryParse(exponent.AsSpan(1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int e) || Math.Abs(e) > 15)
                return Invalid("The power of ten is too large.");
            var ten = (Rational)BigInteger.Pow(10, Math.Abs(e));
            number = e < 0 ? number / ten : number * ten;
        }
        if (parts.Groups["sign"].Value is "-" or "−") number = -number;

        string? typed = null;
        if (unit == "k" && control.Unit != "k") number *= 1000;
        else if (unit.Length > 0 && unit != control.Unit)
        {
            if (control.Kind == "amount")
            {
                if (Symbol(unit) != control.Unit) return Invalid($"This field takes {control.Unit}; another currency needs an exchange rate.");
            }
            else if (control.KnownUnit is not { } own)
                return Invalid(control.Unit is null ? "This field takes a number without a unit." : $"This field takes {control.Unit} only.");
            else if (!PhysicalUnit.TryParse(unit, out var other))
                return Invalid($"\"{unit}\" is not a unit this field knows.");
            else if (other.Dimensions != own.Dimensions || (own.Dimensions.IsDimensionless && other.PiPower != own.PiPower))
                return Invalid($"{unit} does not fit: this field takes {control.Unit}{Others(control)}.");
            else if (other.PiPower != own.PiPower)
                return Invalid($"{unit} and {control.Unit} differ by a factor with π, which has no exact value here.");
            else typed = unit;
        }
        else if (unit.Length == 0 && shown is not null && shown != control.Unit) typed = shown;

        if (typed is null && control.Decimals is { } most && Places(number) > most)
            return Invalid(most == 0
                ? "This field takes whole numbers."
                : $"At most {most} decimals{(control.Kind == "amount" ? $" for {control.Unit}" : "")}.");
        if (Places(number) > (typed is null && control.Decimals is { } d ? d : OtherUnitDecimals))
            return Invalid($"At most {OtherUnitDecimals} decimals.");
        var value = typed is null ? number : Convert(number, PhysicalUnit.Parse(typed), control.KnownUnit!);
        if ((control.Lowest is { } low && value < low) || (control.Highest is { } high && value > high))
            return Invalid($"Allowed: {Range(control, typed ?? control.Unit)}.");
        return new(EntryStatus.Valid, value, typed ?? control.Unit, null);
    }

    private static string Others(PanelControl control)
        => UnitsOf(control) is { Count: > 1 } units ? $" ({string.Join(", ", units.Skip(1).Take(5))})" : "";

    private static string Symbol(string unit) => unit switch { "€" => "EUR", "$" => "USD", "£" => "GBP", _ => unit.ToUpperInvariant() };

    // the digits with their separators; null when they are a number
    private static string? Number(string digits, bool thousands, out Rational value)
    {
        value = Rational.Zero;
        var spaced = digits.Replace(' ', ' ').Replace(' ', ' ').Replace('\'', ' ');
        int points = spaced.AsSpan().Count('.'), commas = spaced.AsSpan().Count(',');
        char? mark = null;
        if (points > 0 && commas > 0) mark = spaced.LastIndexOf('.') > spaced.LastIndexOf(',') ? '.' : ',';
        else if (thousands && points + commas == 1 && Groups(spaced, spaced.IndexOfAny(['.', ',']))) mark = null;
        else if (points == 1) mark = '.';
        else if (commas == 1)
        {
            mark = ',';
            int at = spaced.IndexOf(',');
            var before = spaced[..at];
            if (Groups(spaced, at))
                return $"\"{digits}\" is ambiguous: write {before}{spaced[(at + 1)..]} for the large number or {before}.{spaced[(at + 1)..]} for the small one.";
        }
        string whole = spaced, fraction = "";
        if (mark is { } m)
        {
            if (spaced.AsSpan().Count(m) > 1) return $"\"{digits}\" has two decimal separators.";
            (whole, fraction) = (spaced[..spaced.IndexOf(m)], spaced[(spaced.IndexOf(m) + 1)..]);
            if (!fraction.All(char.IsAsciiDigit)) return $"\"{digits}\" is not a number.";
        }
        var groups = whole.Split([' ', '.', ','], StringSplitOptions.None);
        bool grouped = groups.Length > 1;
        if (grouped && (groups[0].Length is < 1 or > 3 || groups.Skip(1).Any(g => g.Length != 3)
            || whole.Where(c => !char.IsAsciiDigit(c)).Distinct().Count() > 1))
            return $"\"{digits}\" is not a number: digits are grouped in threes.";
        var all = string.Concat(groups) + fraction;
        if (all.Length == 0 || !all.All(char.IsAsciiDigit)) return $"\"{digits}\" is not a number.";
        value = new Rational(BigInteger.Parse(all, CultureInfo.InvariantCulture), BigInteger.Pow(10, fraction.Length));
        return null;
    }

    // one to three digits, the separator and three more: 1,234
    private static bool Groups(string digits, int at)
        => digits.Length - at == 4 && at is >= 1 and <= 3 && digits[0] != '0' && !digits.AsSpan(0, at).ContainsAnyExceptInRange('0', '9');

    // the decimals a value needs; int.MaxValue when it has no finite decimal form
    internal static int Places(Rational value)
    {
        var rest = value.Denominator;
        int twos = 0, fives = 0;
        while (rest.IsEven) (rest, twos) = (rest / 2, twos + 1);
        while (rest % 5 == 0) (rest, fives) = (rest / 5, fives + 1);
        return rest.IsOne ? Math.Max(twos, fives) : int.MaxValue;
    }

    // the value with exactly so many decimals (rounded to even when it has more), digits grouped on request
    internal static string Fixed(Rational value, int decimals, bool group)
    {
        var scaled = (Rational.Abs(value) * (Rational)BigInteger.Pow(10, decimals));
        var units = Rational.Round(scaled, MidpointRounding.ToEven).Numerator;
        var text = units.ToString(CultureInfo.InvariantCulture).PadLeft(decimals + 1, '0');
        var whole = text[..^decimals];
        if (group)
            for (int i = whole.Length - 3; i > 0; i -= 3) whole = whole.Insert(i, " ");
        var sign = value < Rational.Zero && !units.IsZero ? "-" : "";
        return decimals == 0 ? sign + whole : $"{sign}{whole}.{text[^decimals..]}";
    }

    /// <summary>A value of the control (in its unit) as text in the unit <paramref name="shown"/>; ≈ marks a cut value.</summary>
    public static string Write(PanelControl control, Rational value, string? shown = null)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (shown is not null && shown != control.Unit && control.KnownUnit is { } own)
            value = Convert(value, own, PhysicalUnit.Parse(shown));
        if (control.Kind == "amount" && control.Decimals is { } money)
            return (Places(value) > money ? "≈" : "") + Fixed(value, money, true);
        int places = Places(value);
        if (places <= OtherUnitDecimals) return Fixed(value, places, false);
        // six digits after the leading ones of a value without a short decimal form
        int decimals = 6;
        for (var small = Rational.Abs(value); small < Rational.One && decimals < 18 && !value.IsZero; small *= 10) decimals++;
        var text = Fixed(value, decimals, false);
        return "≈" + text.TrimEnd('0').TrimEnd('.');
    }

    /// <summary>The limits in the unit <paramref name="shown"/>, as a message names them.</summary>
    public static string Range(PanelControl control, string? shown = null)
    {
        ArgumentNullException.ThrowIfNull(control);
        var unit = shown ?? control.Unit;
        var suffix = unit is null ? "" : " " + unit;
        return (control.Lowest, control.Highest) switch
        {
            ({ } a, { } b) => $"{Write(control, a, shown)} to {Write(control, b, shown)}{suffix}",
            ({ } a, null) => $"at least {Write(control, a, shown)}{suffix}",
            (null, { } b) => $"at most {Write(control, b, shown)}{suffix}",
            _ => "any number" + suffix,
        };
    }

    /// <summary>What the field of <paramref name="control"/> shows at its value.</summary>
    public static FieldView View(PanelControl control, string? error = null)
    {
        ArgumentNullException.ThrowIfNull(control);
        var value = control.ExactValue;
        var shown = control.ShownUnit ?? control.Unit;
        return new(Write(control, value, shown), shown, UnitsOf(control),
            control.Lowest is { } low && value <= low, control.Highest is { } high && value >= high,
            Range(control, shown), error, control.State);
    }

    /// <summary>
    /// The control after so many steps (10 with Shift, a tenth with Alt where the decimals allow it), stopping at the limits.
    /// </summary>
    public static PanelControl Step(PanelControl control, int direction, int tenths = 10)
    {
        ArgumentNullException.ThrowIfNull(control);
        var step = control.StepSize;
        var size = step * new Rational(tenths, 10);
        if (control.Decimals is { } d && Places(size) > d) size = step;
        var value = control.ExactValue + size * direction;
        if (control.Lowest is { } low && value < low) value = low;
        if (control.Highest is { } high && value > high) value = high;
        return control.With(value);
    }

    /// <summary>The control shown in another of its units; the quantity stays what it is.</summary>
    public static PanelControl ShowIn(PanelControl control, string unit)
    {
        ArgumentNullException.ThrowIfNull(control);
        return UnitsOf(control).Contains(unit) ? control with { ShownUnit = unit == control.Unit ? null : unit } : control;
    }

    private static Entry Invalid(string message) => new(EntryStatus.Invalid, Rational.Zero, null, message);

    private static Entry Unfinished(string message) => new(EntryStatus.Unfinished, Rational.Zero, null, message);
}
