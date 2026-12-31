using System.Globalization;
using System.Text.RegularExpressions;
using AxiomPlayground.Engine;
using Xunit;

namespace AxiomPlayground.Tests;

/// <summary>The numbers of the examples on circuits, mechanics, logarithms and financing, each derived again here.</summary>
public class NewExamplesValuesTests
{
    private static string Console(string title)
    {
        var result = ExampleRun.Of(Examples.All.Single(e => e.Title == title));
        return result.Picture?.Panel?.Output.Console ?? result.Console;
    }

    private static double[] Numbers(string title, string pattern)
    {
        var text = Console(title);
        var match = Regex.Match(text, pattern);
        Assert.True(match.Success, text);
        return match.Groups.Values.Skip(1).Select(g => double.Parse(g.Value, CultureInfo.InvariantCulture)).ToArray();
    }

    // monthly payment in arrears: what is lent minus the discounted residual, spread as an annuity
    private static double Payment(double lent, double residual, double yearly, int months)
    {
        var r = yearly / 12;
        var q = Math.Pow(1 + r, -months);
        return (lent - residual * q) * r / (1 - q);
    }

    [Fact]
    public void TheCalculatorStartsWithTheAnnuity()
    {
        var shown = Numbers("The financing calculator", @"payment: ([\d.]+)")[0];
        Assert.Equal(Payment(25000, 12000, 0.039, 48), shown, 0.006);
    }

    [Fact]
    public void TheCardBalanceRunsOut()
    {
        // in cents: 1.5 % interest a month, rounded away from zero, then 90 EUR off
        decimal balance = 3000, interest = 0;
        int count = 0;
        while (balance > 0)
        {
            var add = Math.Round(balance * 0.015m, 2, MidpointRounding.AwayFromZero);
            interest += add;
            balance = balance + add - 90;
            count++;
        }
        var shown = Numbers("Paying off a card balance", @"(\d+) payments, the last one ([\d.]+)[\s\S]*total interest ([\d.]+)");
        Assert.Equal(count, shown[0]);
        Assert.Equal((double)(90 + balance), shown[1], 0.006);
        Assert.Equal((double)interest, shown[2], 0.006);
    }

    [Fact]
    public void AdvanceAndArrearsDifferByOneMonthOfInterest()
    {
        Assert.Contains("ratio 4013/4000", Console("In advance or in arrears")); // 1 + 0.039/12
    }

    [Fact]
    public void TheDownPaymentLine()
    {
        var shown = Numbers("Down payment against monthly payment", @"nothing down: ([\d.]+) EUR, with 10000 EUR down: ([\d.]+)");
        Assert.Equal(Payment(30000, 12000, 0.039, 48), shown[0], 0.006);
        Assert.Equal(Payment(20000, 12000, 0.039, 48), shown[1], 0.006);
    }

    [Fact]
    public void TheTwoOffers()
    {
        var shown = Numbers("Low rate or low price", @"A: ([\d.]+)[^\n]*\n[^\n]*B: ([\d.]+)");
        Assert.Equal(48 * Payment(30000, 0, 0.029, 48), shown[0], 0.5);
        Assert.Equal(48 * Payment(28000, 0, 0.069, 48), shown[1], 0.5);
    }

    [Fact]
    public void TheSwingAtResonance()
    {
        // q'' + 4 q = cos 2t from rest is q = t sin(2t) / 4
        Assert.Equal(10 * Math.Sin(20) / 4, Numbers("Pushing a swing at the right time", @"after 10 s: ([-\d.]+)")[0], 0.001);
    }

    [Theory]
    // turns ratio 2 on 8 V: 4 V at the load, which the source sees as 2 * 2 * 2 ohms and feeds with 8 / 8 A
    [InlineData("A transformer by its windings", "output 4 V")]
    [InlineData("A transformer by its windings", "sees 8 ohms and delivers 1 A")]
    // R1 = C1 = R2 = C2 = 1: Elmore sum R1 (C1 + C2) + R2 C2
    [InlineData("Delay of a long wire", "Elmore estimate: 3")]
    [InlineData("A latch remembers a pulse", "kept: True")]
    // twice the sum of three delays of 2 ns; 2 ns clock to output, 4 ns logic and 1 ns setup
    [InlineData("A clock from three inverters", "period 12 ns")]
    [InlineData("How fast may the clock be", "smallest period 7 ns")]
    [InlineData("How fast may the clock be", "highest frequency 1000/7 MHz")]
    // the step response of 1 / (s^2 + 3 s + 1) passes one half at 2.225
    [InlineData("Delay of a long wire", "half of the step arrives after 2.225 s")]
    // 2^3 = 8; 4 and 2 have binary logarithms 2 and 1 and differ by 2; log x < 2 is 0 < x < 10^2
    [InlineData("Which number has this logarithm", "x = 8")]
    [InlineData("A logarithm meets a line", "x = 2")]
    [InlineData("A quadratic in the logarithm", "x = 2, 4")]
    [InlineData("A logarithmic inequality", "(0, 100)")]
    [InlineData("Two equations with logarithms", "x = 4, y = 2")]
    public void TheExamplesSay(string title, string expected) => Assert.Contains(expected, Console(title));
}
