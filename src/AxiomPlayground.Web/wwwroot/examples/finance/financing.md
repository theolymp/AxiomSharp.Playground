# Financing
Loans, instalments and residual values, solved for any one unknown.

## The financing calculator
Choose what you want to know; the other numbers are knobs.
level: first
kinds: interactive plot
tags: loan, instalment, residual value, solve, car
library: Finance.Financing, Finance.FinancingQuantity, Finance.FinancingException, Finance.RepaymentSchedule, Finance.Commission, Finance.Residual, Finance.CalendarPeriod
expect: panel "find, price, down, residual, payment, months, rate"

```csharp
var find = Choice("find", "payment", "price", "down payment", "residual", "term", "rate");
var price = Knob("price", 5000, 80000, 30000, unit: "EUR", step: 500);
var down = Knob("down", 0, 20000, 5000, unit: "EUR", step: 500);
var residual = Knob("residual", 0, 30000, 12000, unit: "EUR", step: 500);
var payment = Knob("payment", 100, 1500, 350, unit: "EUR", step: 10);
var months = Knob("months", 12, 96, 48, step: 6);
var rate = Knob("rate", 0, 12, 3.9, unit: "%", step: 0.1);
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
            Price = v.Exact(price).Euros(),
            DownPayment = v.Exact(down).Euros(),
            Commission = Commission.None,
            Residual = v.Exact(residual).Euros(),
            Payment = v.Exact(payment).Euros(),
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
var balance = Knob("balance", 500, 10000, 3000, unit: "EUR", step: 500);
var payment = Knob("payment", 20, 500, 90, unit: "EUR", step: 5);
var rate = Knob("rate", 0, 24, 18, unit: "%", step: 1);
Live([balance, payment, rate], v =>
{
    var card = new Financing
    {
        Price = v.Exact(balance).Euros(),
        DownPayment = 0.Euros(),
        Commission = Commission.None,
        Residual = Residual.None,
        Payment = v.Exact(payment).Euros(),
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
        double interest = v[balance] * v[rate] / 12;
        return $"The first month's interest is {interest:F2} EUR. {error.Message}";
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
var rate = Knob("rate", 0, 12, 3.9, unit: "%", step: 0.1);
var months = Knob("months", 12, 96, 48, step: 6);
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
var rate = Knob("rate", 0, 12, 3.9, unit: "%", step: 0.1);
var months = Knob("months", 12, 96, 48, step: 6);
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
library: Finance.Financing, Finance.FinancingComparison, Core.NumberSystems.Rational, Finance.Commission, Finance.Residual, Finance.CalendarPeriod
expect: panel "rate B, price B, months"

```csharp
var lowRate = Knob("rate B", 0, 12, 6.9, unit: "%", step: 0.1);
var lowPrice = Knob("price B", 25000, 31000, 28000, unit: "EUR", step: 250);
var months = Knob("months", 12, 96, 48, step: 6);
Live([lowRate, lowPrice, months], v =>
{
    Financing Offer(Rational price, Rational percent) => new()
    {
        Price = price.Euros(), DownPayment = 0.Euros(), Commission = Commission.None, Residual = Residual.None,
        Term = v.Whole(months).Months(), Rate = (100 * percent).Percent().NominalPerYear(CalendarPeriod.Month),
    };
    var a = Offer(30000, new Rational(29, 1000)).Solve();
    var b = Offer(v.Exact(lowPrice), v.Exact(lowRate)).Solve();
    Console.WriteLine($"offer A: {a.TotalPaid.Rounded(MidpointRounding.AwayFromZero)} in total, {a.Payment.Rounded(MidpointRounding.AwayFromZero)} a month");
    Console.WriteLine($"offer B: {b.TotalPaid.Rounded(MidpointRounding.AwayFromZero)} in total, {b.Payment.Rounded(MidpointRounding.AwayFromZero)} a month");
    return StemPlot("total paid (EUR): offer A at 1, offer B at 2", ("total", [(1, a.TotalPaid.Value.ToDouble()), (2, b.TotalPaid.Value.ToDouble())]));
})
```
