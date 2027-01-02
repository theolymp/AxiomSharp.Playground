# Scheduling
Who runs when: periodic tasks, projects and two machines.

## Deadlines of periodic tasks
Three tasks share one processor; lengthen one and compare the policies.
level: further
kinds: interactive plot
tags: real time, rate monotonic, edf
library: Optimization.TaskSet, Optimization.SchedulingPolicy, Optimization.PeriodicTask
expect: panel "policy, control execution, log execution"

```csharp
var policy = Choice<SchedulingPolicy>("policy");
var control = Number("control execution", 1m, 9m, 4m, unit: "ms", step: 1m);
var logging = Number("log execution", 1m, 20m, 10m, unit: "ms", step: 1m);
Live([policy, control, logging], v =>
{
    var sensor = PeriodicTask.New(10.Milliseconds(), 2.Milliseconds());
    var regulator = PeriodicTask.New(15.Milliseconds(), (v.Exact(control) * 1000).Milliseconds());
    var logger = PeriodicTask.New(35.Milliseconds(), (v.Exact(logging) * 1000).Milliseconds());
    TaskSet set = [sensor, regulator, logger];
    var chosen = v.Chosen<SchedulingPolicy>(policy);
    Console.WriteLine(set.Analyze(chosen));
    Console.WriteLine($"utilization {set.Utilization}");
    return Drawing(set.Simulate(chosen, 105.Milliseconds()).ToSvg());
})
```

## The critical path of a building job
Walls and pipes run side by side; only the slower one delays the roof.
level: first
kinds: interactive plot
tags: critical path, project, slack
library: Optimization.ProjectPlan, Optimization.ProjectActivity
expect: panel "walls, pipes, roof"

```csharp
var walls = Number("walls", 1m, 10m, 5m, step: 1m);
var pipes = Number("pipes", 1m, 10m, 2m, step: 1m);
var roof = Number("roof", 1m, 10m, 4m, step: 1m);
Live([walls, pipes, roof], v =>
{
    var ground = ProjectActivity.New(3.Days());
    var wall = ProjectActivity.New(v.Whole(walls).Days(), [ground], "walls");
    var pipe = ProjectActivity.New(v.Whole(pipes).Days(), [ground], "pipes");
    var top = ProjectActivity.New(v.Whole(roof).Days(), [wall, pipe], "roof");
    var plan = ProjectPlan.Of(top);
    Console.WriteLine($"{plan.Duration.ToUnit(DurationUnit.Day)} in all; critical: {string.Join(", ", plan.CriticalPath)}");
    Console.WriteLine($"slack of the pipes: {plan[pipe].TotalSlack.ToUnit(DurationUnit.Day)}");
    return Drawing(plan.ToSvg());
})
```

## Two machines in a row
Every part is sanded, then painted; Johnson's rule finds the shortest order.
level: first
kinds: interactive plot
tags: flow shop, johnson, gantt
library: Optimization.TwoMachineFlowShop, Optimization.FlowShopJob
expect: panel "lid painting, box sanding, lamp painting"

```csharp
var lidPaint = Number("lid painting", 1m, 9m, 6m, step: 1m);
var boxSand = Number("box sanding", 1m, 9m, 5m, step: 1m);
var lampPaint = Number("lamp painting", 1m, 9m, 2m, step: 1m);
Live([lidPaint, boxSand, lampPaint], v =>
{
    var lid = FlowShopJob.New(3.Minutes(), v.Whole(lidPaint).Minutes());
    var box = FlowShopJob.New(v.Whole(boxSand).Minutes(), 2.Minutes());
    var lamp = FlowShopJob.New(1.Minutes(), v.Whole(lampPaint).Minutes());
    var best = TwoMachineFlowShop.Johnson(box, lid, lamp);
    var given = TwoMachineFlowShop.InOrder(box, lid, lamp);
    Console.WriteLine($"best order {string.Join(", ", best.Order)}: {best.Makespan.ToUnit(DurationUnit.Minute)}");
    Console.WriteLine($"order box, lid, lamp: {given.Makespan.ToUnit(DurationUnit.Minute)}");
    return Stack(Drawing(best.ToSvg("sanding", "painting")), Drawing(given.ToSvg("sanding", "painting")));
})
```
