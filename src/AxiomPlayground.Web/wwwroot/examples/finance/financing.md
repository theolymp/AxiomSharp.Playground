# Financing
Loans, instalments and residual values, solved for any one unknown.

## The financing calculator
Choose what you want to know; the other numbers are typed as amounts and number fields, exactly to the cent.
level: first
kinds: interactive plot
tags: loan, instalment, residual value, solve, car
library: Finance.Financing, Finance.FinancingQuantity, Finance.FinancingException, Finance.RepaymentSchedule, Finance.Commission, Finance.Residual, Finance.CalendarPeriod
expect: panel "find, price, down, residual, payment, months, rate"

```csharp
var find = Choice("find", "payment", "price", "down payment", "residual", "term", "rate");
var price = Amount("price", 30_000.Euros(), 5_000.Euros(), 80_000.Euros(), 500.Euros());
var down = Amount("down", 5_000.Euros(), 0.Euros(), 20_000.Euros(), 500.Euros());
var residual = Amount("residual", 12_000.Euros(), 0.Euros(), 30_000.Euros(), 500.Euros());
var payment = Amount("payment", 350.Euros(), 100.Euros(), 1_500.Euros(), 10.Euros());
var months = Number("months", 12, 96, 48, step: 6);
var rate = Number("rate", 0m, 12m, 3.9m, unit: "%", step: 0.1m);
Live([find, price, down, residual, payment, months, rate], v =>
{
    var unknown = v.Option(find) switch
    {
        "price" => FinancingQuantity.Price,
        "down payment" => FinancingQuantity.DownPayment,
        "residual" => FinancingQuantity.Residual,
        "term" => FinancingQuantity.Term,
        "rate" => FinancingQuantity.Rate,
        _ => FinancingQuantity.Payment,
    };
    try
    {
        var offer = new Financing
        {
            Price = v.Money(price),
            DownPayment = v.Money(down),
            Commission = Commission.None,
            Residual = v.Money(residual),
            Payment = v.Money(payment),
            Term = v.Whole(months).Months(),
            Rate = (100 * v.Exact(rate)).Percent().NominalPerYear(CalendarPeriod.Month),
        };
        var plan = offer.Without(unknown).Solve();
        var rows = plan.Schedule(MidpointRounding.AwayFromZero);
        Console.WriteLine($"payment: {plan.Payment.Rounded(MidpointRounding.AwayFromZero)}");
        Console.WriteLine($"price: {plan.Price.Rounded(MidpointRounding.AwayFromZero)}, down payment: {plan.DownPayment.Rounded(MidpointRounding.AwayFromZero)}");
        Console.WriteLine($"residual value: {plan.Residual.Rounded(MidpointRounding.AwayFromZero)}");
        Console.WriteLine($"payments: {plan.PaymentCount}, rate per year: {100 * plan.NominalAnnualRate.Fraction.ToDouble():F2} %");
        Console.WriteLine($"total interest: {rows.TotalInterest}, last payment: {rows[^1].Payment}");
        return (object)StemPlot("balance after each payment (EUR)", ("balance", rows.Select(r => ((double)r.Number, r.Balance.Value.ToDouble())).ToArray()));
    }
    catch (Exception error) when (error is FinancingException or ArgumentException)
    {
        return $"No result for these numbers: {error.Message}";
    }
})
```

## Paying off a card balance
How long a fixed payment takes; a payment no larger than the interest never ends.
level: first
kinds: interactive plot
tags: card, balance, term, interest, never paid off
library: Finance.Financing, Finance.FinancingException, Finance.RepaymentSchedule, Finance.Commission, Finance.Residual, Finance.CalendarPeriod
expect: panel "balance, payment, rate"

```csharp
var balance = Amount("balance", 3_000.Euros(), 500.Euros(), 10_000.Euros(), 500.Euros());
var payment = Amount("payment", 90.Euros(), 20.Euros(), 500.Euros(), 5.Euros());
var rate = Number("rate", 0m, 24m, 18m, unit: "%", step: 1m);
Live([balance, payment, rate], v =>
{
    var card = new Financing
    {
        Price = v.Money(balance),
        DownPayment = 0.Euros(),
        Commission = Commission.None,
        Residual = Residual.None,
        Payment = v.Money(payment),
        Rate = (100 * v.Exact(rate)).Percent().NominalPerYear(CalendarPeriod.Month),
    };
    try
    {
        var plan = card.Solve();
        var rows = plan.Schedule(MidpointRounding.AwayFromZero);
        Console.WriteLine($"{plan.PaymentCount} payments, the last one {rows[^1].Payment}");
        Console.WriteLine($"total interest {rows.TotalInterest}");
        return (object)StemPlot("balance after each payment (EUR)", ("balance", rows.Select(r => ((double)r.Number, r.Balance.Value.ToDouble())).ToArray()));
    }
    catch (FinancingException error)
    {
        var interest = (v.Money(balance).Value * v.Exact(rate) / 12).Euros().Rounded(MidpointRounding.AwayFromZero);
        return $"The first month's interest is {interest}. {error.Message}";
    }
})
```

## In advance or in arrears
Paying at the start of each month instead of the end changes the payment by exactly one month of interest.
level: further
kinds: interactive plot
tags: payment timing, annuity, exact ratio
library: Finance.Financing, Finance.PaymentTiming, Core.NumberSystems.Rational, Finance.Commission, Finance.Residual, Finance.CalendarPeriod
expect: panel "rate, months"

```csharp
var rate = Number("rate", 0m, 12m, 3.9m, unit: "%", step: 0.1m);
var months = Number("months", 12, 96, 48, step: 6);
Live([rate, months], v =>
{
    var car = new Financing
    {
        Price = 30_000.Euros(), DownPayment = 5_000.Euros(), Commission = Commission.None, Residual = 12_000.Euros(),
        Term = v.Whole(months).Months(), Rate = (100 * v.Exact(rate)).Percent().NominalPerYear(CalendarPeriod.Month),
    };
    var late = car.Solve().Payment.Value;
    var early = (car with { Timing = PaymentTiming.Advance }).Solve().Payment.Value;
    Console.WriteLine($"in arrears {late.ToDouble():F2} EUR, in advance {early.ToDouble():F2} EUR");
    Console.WriteLine($"ratio {late / early}");
    return StemPlot("payment (EUR): arrears at 1, advance at 2", ("payment", [(1, late.ToDouble()), (2, early.ToDouble())]));
})
```

## Down payment against monthly payment
With two unknowns the answers form a straight line.
level: further
kinds: interactive plot
tags: relation, trade-off, down payment
library: Finance.Financing, Finance.FinancingQuantity, Finance.FinancingRelation, Finance.Commission, Finance.Residual, Finance.CalendarPeriod
expect: panel "rate, months"

```csharp
var rate = Number("rate", 0m, 12m, 3.9m, unit: "%", step: 0.1m);
var months = Number("months", 12, 96, 48, step: 6);
Live([rate, months], v =>
{
    var car = new Financing
    {
        Price = 30_000.Euros(), Commission = Commission.None, Residual = 12_000.Euros(),
        Term = v.Whole(months).Months(), Rate = (100 * v.Exact(rate)).Percent().NominalPerYear(CalendarPeriod.Month),
    };
    var line = car.Relation(x: FinancingQuantity.DownPayment);
    var (none, much) = (line.Function(0).ToDouble(), line.Function(10_000).ToDouble());
    Console.WriteLine($"with nothing down: {none:F2} EUR, with 10000 EUR down: {much:F2} EUR");
    return LinePlot("monthly payment (EUR) over the down payment (EUR)", 0, 10000, ("payment", d => none + (much - none) * d / 10000));
})
```

## Low rate or low price
Two offers side by side: which one costs less in total depends on the term.
level: further
kinds: interactive plot
tags: compare offers, total cost
library: Finance.Financing, Finance.Money, Finance.FinancingComparison, Core.NumberSystems.Rational, Finance.Commission, Finance.Residual, Finance.CalendarPeriod
expect: panel "rate B, price B, months"

```csharp
var lowRate = Number("rate B", 0m, 12m, 6.9m, unit: "%", step: 0.1m);
var lowPrice = Amount("price B", 28_000.Euros(), 25_000.Euros(), 31_000.Euros(), 250.Euros());
var months = Number("months", 12, 96, 48, step: 6);
Live([lowRate, lowPrice, months], v =>
{
    Financing Offer(Money price, Rational percent) => new()
    {
        Price = price, DownPayment = 0.Euros(), Commission = Commission.None, Residual = Residual.None,
        Term = v.Whole(months).Months(), Rate = (100 * percent).Percent().NominalPerYear(CalendarPeriod.Month),
    };
    var a = Offer(30_000.Euros(), new Rational(29, 1000)).Solve();
    var b = Offer(v.Money(lowPrice), v.Exact(lowRate)).Solve();
    Console.WriteLine($"offer A: {a.TotalPaid.Rounded(MidpointRounding.AwayFromZero)} in total, {a.Payment.Rounded(MidpointRounding.AwayFromZero)} a month");
    Console.WriteLine($"offer B: {b.TotalPaid.Rounded(MidpointRounding.AwayFromZero)} in total, {b.Payment.Rounded(MidpointRounding.AwayFromZero)} a month");
    return StemPlot("total paid (EUR): offer A at 1, offer B at 2", ("total", [(1, a.TotalPaid.Value.ToDouble()), (2, b.TotalPaid.Value.ToDouble())]));
})
```
