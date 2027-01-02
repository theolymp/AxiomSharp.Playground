using AxiomPlayground.Engine;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Finance;
using AxiomSharp.Units.Core;
using Xunit;
using static AxiomPlayground.Engine.NotebookHelpers;

namespace AxiomPlayground.Tests;

public class NumberEntryTests
{
    private static readonly PanelControl Length = Number("length", -2000m, 2000m, 5m, unit: "m");
    private static readonly PanelControl Count = Number("people", 2m, 60m, 23m);

    [Theory]
    [InlineData("12", 12, 1)]
    [InlineData("12.5", 25, 2)]
    [InlineData("12,5", 25, 2)]
    [InlineData("0,25", 1, 4)]
    [InlineData("1.234,5", 2469, 2)] // both separators: the last one is the decimal one
    [InlineData("1,234.5", 2469, 2)]
    [InlineData("1 234,5", 2469, 2)]
    [InlineData("1'234", 1234, 1)]
    [InlineData("-3", -3, 1)]
    [InlineData("−3", -3, 1)]
    [InlineData("+3", 3, 1)]
    [InlineData("1e3", 1000, 1)]
    [InlineData("1,5k", 1500, 1)]
    [InlineData("1.5 km", 1500, 1)]
    [InlineData("250cm", 5, 2)]
    public void ATypedNumberIsReadExactly(string text, long numerator, long denominator)
    {
        var entry = NumberEntry.Read(Length, text);
        Assert.Equal((EntryStatus.Valid, null), (entry.Status, entry.Message));
        Assert.Equal(new Rational(numerator, denominator), entry.Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("-")]
    [InlineData("1.")]
    [InlineData("1,")]
    [InlineData("1e")]
    public void AnUnfinishedNumberIsNoValue(string text)
        => Assert.Equal(EntryStatus.Unfinished, NumberEntry.Read(Length, text).Status);

    [Theory]
    [InlineData("1,234", "ambiguous: write 1234 for the large number or 1.234")]
    [InlineData("1.23.4", "grouped in threes")]
    [InlineData("1,2,3", "grouped in threes")]
    [InlineData("12 34", "grouped in threes")]
    [InlineData("abc", "does not start with a number")]
    [InlineData("3000", "Allowed: -2000 to 2000 m")]
    [InlineData("3 km", "Allowed: -2 to 2 km")]
    [InlineData("1.234", "At most 2 decimals")]
    [InlineData("0,125", "At most 2 decimals")] // a leading zero cannot be a group of thousands, so this is an eighth
    [InlineData("5 s", "s does not fit: this field takes m")]
    [InlineData("5 parrots", "is not a unit")]
    public void WhatIsNoValueSaysWhy(string text, string message)
    {
        var entry = NumberEntry.Read(Length, text);
        Assert.Equal(EntryStatus.Invalid, entry.Status);
        Assert.Contains(message, entry.Message);
    }

    [Fact]
    public void ACountTakesWholeNumbersWithoutAUnit()
    {
        Assert.Contains("whole numbers", NumberEntry.Read(Count, "2.5").Message);
        Assert.Contains("without a unit", NumberEntry.Read(Count, "5 m").Message);
        Assert.Contains("Allowed: 2 to 60", NumberEntry.Read(Count, "61").Message);
        Assert.Equal(EntryStatus.Valid, NumberEntry.Read(Count, "60").Status);
    }

    [Fact]
    public void ChangingTheUnitKeepsTheQuantity()
    {
        var field = Number("d", 0m, 100m, 10m, unit: "m");
        var feet = NumberEntry.ShowIn(field, "ft");
        // 10 m / 0.3048 m = 32.80839895..., which has no finite decimal form
        Assert.Equal("≈32.808399", NumberEntry.View(feet).Text);
        Assert.Equal(10, feet.ExactValue);
        Assert.Equal("0 to ≈328.08399 ft", NumberEntry.View(feet).Range);
        Assert.Equal("1000", NumberEntry.View(NumberEntry.ShowIn(field, "cm")).Text);
        // a number typed while feet are shown means feet: 1 ft = 0.3048 m
        var typed = NumberEntry.Read(feet, "1", "ft");
        Assert.Equal((new Rational(3048, 10000), "ft"), (typed.Value, typed.Unit));
        Assert.Contains("km", NumberEntry.UnitsOf(field));
        Assert.DoesNotContain("s", NumberEntry.UnitsOf(field));
        Assert.Empty(NumberEntry.UnitsOf(Number("share", 0m, 100m, 30m, unit: "%")));
        Assert.Empty(NumberEntry.UnitsOf(Count));
    }

    [Fact]
    public void TemperaturesConvertWithTheirOffsets()
    {
        var field = Number("t", -50m, 150m, 100m, unit: "°C");
        Assert.Equal("212", NumberEntry.View(NumberEntry.ShowIn(field, "°F")).Text);
        Assert.Equal(new Rational(100), NumberEntry.Read(field, "212 °F").Value);
        // 32 °F are 273.15 K
        var fahrenheit = Number("f", 0m, 100m, 32m, unit: "°F");
        var v = Panel(fahrenheit);
        Assert.Equal(new Rational(27315, 100), v.Exact(fahrenheit));
        Assert.Equal(273.15, v[fahrenheit], 1e-12);
    }

    [Fact]
    public void AStepStopsAtTheLimitAndAltTakesATenthWhereTheDecimalsAllowIt()
    {
        var field = Number("x", 0m, 1m, 0.5m, decimals: 2, step: 0.1m);
        Assert.Equal(new Rational(6, 10), NumberEntry.Step(field, 1).ExactValue);
        Assert.Equal(new Rational(51, 100), NumberEntry.Step(field, 1, 1).ExactValue);
        Assert.Equal(new Rational(1), NumberEntry.Step(field, 1, 100).ExactValue);
        Assert.True(NumberEntry.View(NumberEntry.Step(field, 1, 100)).AtMax);
        // a count has no tenth
        Assert.Equal(24, NumberEntry.Step(Count, 1, 1).ExactValue);
    }

    [Theory]
    [InlineData("1.234", 1234)] // cents have two digits, so three digits are thousands
    [InlineData("1,234", 1234)]
    [InlineData("12.345 EUR", 12345)]
    public void ThreeDigitsBehindTheSeparatorOfAnAmountAreThousands(string text, int value)
    {
        var entry = NumberEntry.Read(Amount("price", 30_000.Euros(), 0.Euros(), 80_000.Euros()), text);
        Assert.Equal((EntryStatus.Valid, (Rational)value), (entry.Status, entry.Value));
    }

    [Theory]
    [InlineData("0.125")]
    [InlineData("1234.567")]
    public void AnAmountWithTooManyDecimalsIsRefused(string text)
        => Assert.Contains("At most 2 decimals", NumberEntry.Read(Amount("price", 30_000.Euros(), 0.Euros(), 80_000.Euros()), text).Message);

    [Theory]
    [InlineData("EUR", 2, "30 000.00", "0.05", "0.005")]
    [InlineData("JPY", 0, "30 000", "5", "0.5")]
    public void AnAmountTakesTheDecimalsOfItsCurrency(string code, int decimals, string shown, string fine, string tooFine)
    {
        var currency = new Currency(code, decimals);
        var price = Amount("price", currency.Amount(30_000L));
        Assert.Equal(shown, NumberEntry.View(price).Text);
        Assert.Equal(code, NumberEntry.View(price).Unit);
        Assert.Equal(EntryStatus.Valid, NumberEntry.Read(price, fine).Status);
        Assert.Equal(EntryStatus.Invalid, NumberEntry.Read(price, tooFine).Status);
        Assert.Equal(EntryStatus.Valid, NumberEntry.Read(price, shown + " " + code).Status);
        Assert.Equal(EntryStatus.Invalid, NumberEntry.Read(price, "5 CHF").Status);
        Assert.Contains("at least 0", NumberEntry.Read(price, "-1").Message);
        Assert.Equal(currency.Amount(30_000L), Panel(price).Money(price));
    }

    [Fact]
    public void ATypedTenthIsATenthInTheCell()
    {
        var x = Number("x", 0m, 1m, 0.5m);
        var moved = x.With(NumberEntry.Read(x, "0.1").Value);
        Assert.Equal("1/10", moved.State);
        var session = new PlaygroundSession();
        var run = session.RunCellAsync("a", "var x = Number(\"x\", 0m, 1m, 0.5m);\nLive(x, v => v.Exact(x) * 3)", ["a"],
            texts: new Dictionary<string, string> { ["x"] = moved.State }).Result;
        Assert.Empty(run.Errors);
        Assert.Equal("3/10", run.Picture!.Panel!.Output.Text);
        var next = session.Live("a", new Dictionary<string, double>(), texts: new Dictionary<string, string> { ["x"] = "1/3" })!;
        Assert.Equal("1", next.Text);
    }

    [Fact]
    public void AStateOutsideTheLimitsLeavesTheFieldAsItIs()
    {
        Assert.Equal(23, Count.Restore("99").ExactValue);
        Assert.Equal(23, Count.Restore("nonsense").ExactValue);
        Assert.Equal("10@ft", Number("d", 0m, 100m, 5m, unit: "m").Restore("10@ft").State);
        Assert.Equal("10", Number("d", 0m, 100m, 5m, unit: "m").Restore("10@s").State);
    }

    [Fact]
    public async Task MoneyPercentagesAndQuantitiesWorkInACell()
    {
        const string code = """
            var price = Amount("price", 30_000.Euros());
            var down = Number("down payment", 0, 100, 20, unit: "%");
            var height = Number("height", new Quantity(0, "m"), new Quantity(100, "m"), new Quantity(20, "m"));
            Live(v => $"{v.Money(price)} {v.Exact(down)} {v.Quantity(height)}")
            """;
        var run = await new PlaygroundSession().RunCellAsync("a", code, ["a"]);
        Assert.Empty(run.Errors);
        Assert.Equal("30000.00 EUR 1/5 20 m", run.Picture!.Panel!.Output.Text);
    }

    [Fact]
    public async Task DecimalKnobsAndSlidersKeepTheirDecimals()
    {
        const string code = "var q = Knob(\"q\", 0.1m, 10m, 0.7m, 1);\nvar p = Slider(\"p\", 0m, 1m, 0.25m, 2);\nLive(v => v.Exact(q) + v.Exact(p))";
        var run = await new PlaygroundSession().RunCellAsync("a", code, ["a"], new Dictionary<string, double> { ["p"] = 0.3 });
        Assert.Empty(run.Errors);
        Assert.Equal("1", run.Picture!.Panel!.Output.Text);
    }

    [Fact]
    public void ALinkCarriesTheFieldsAndAnOldOneStillLoads()
    {
        var state = new ShareState("nb", "", ["x"], null, [new Dictionary<string, string> { ["price"] = "61/2@ft" }]);
        Assert.Equal("61/2@ft", ShareLink.TryParse(ShareLink.ToFragment(state))!.Texts![0]!["price"]);
        var old = "s=" + Convert.ToBase64String("""{"M":"nb","C":["x"],"V":[{"gain":3}]}"""u8).TrimEnd('=');
        var read = ShareLink.TryParse(old)!;
        Assert.Null(read.Texts);
        Assert.Equal(3, read.Controls![0]!["gain"]);
    }

    // the values of a panel with one control
    private static ControlValues Panel(PanelControl control)
    {
        ControlValues? values = null;
        var live = Live(control, v => { values = v; return 0; });
        live.Evaluate(null);
        return values!;
    }
}
