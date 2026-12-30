# Differential equations
Ordinary and partial differential equations, solved and drawn.

## Direction field
y' = x - y with three solution curves.
level: first
kinds: plot
tags: direction field, first order
expect: plot "slope field"

```ask
slopefield x - y through (0, 1), (0, -1), (-1, -1)
```

## Slope field
y' = x - y with numerical solution curves through three points.
level: further
kinds: plot
tags: slope field, first order
expect: plot "slope field"

```csharp
SlopeField(x - y, [(0, 1), (0, -1), (-1, -1)])
```

## Damped pendulum
The phase plane of a system of two equations.
level: further
kinds: plot
tags: pendulum, oscillation, damping
expect: plot "phase portrait"

```ask
phase x' = y, y' = -sin x - y/4 through (-3, 2.5), (3, -2.5), (0, 2)
```

## Phase portrait
A damped pendulum, x' = y and y' = -sin x - y/4, with two trajectories.
level: further
kinds: plot
tags: phase portrait, system
expect: plot "phase portrait"

```csharp
PhasePlot(y, -Sin(x) - y / 4, [(-3, 2.5), (3, -2)], -5, 5, -3, 3)
```

## Initial value problem
Leibniz notation with an initial value.
level: first
kinds: plot
tags: initial value problem, exponential
expect: plot "10000"

```ask
dy/dx = y with y(0) = 1
```

## Separable ODE
y' = x y gives C e^(x^2/2).
level: further
tags: separable
expect: text "Linear equation, integrating factor"

```ask
y' = x y
```

## First-order ODE with an integrating factor
y' + y = x gives x - 1 + C e^(-x).
level: further
tags: integrating factor, linear equation
expect: text "Linear equation, integrating factor"

```ask
y' + y = x
```

## Damped oscillator
A linear differential equation with initial values, solved exactly and graphed.
level: further
kinds: plot
tags: oscillator, damping, second order
expect: plot "−0.2"

```ask
y'' + 2y' + 5y = 0, y(0) = 1, y'(0) = 0
```

## Forced oscillation
Characteristic roots plus a particular solution for the driving term.
level: advanced
kinds: plot
tags: oscillation, resonance, forcing
expect: plot "−0.4"

```ask
y'' + 4y = sin t, y(0) = 0, y'(0) = 0
```

## A boundary value problem
y'' = y with y(0) = 0 and y(1) = 1 gives sinh x / sinh 1.
level: advanced
kinds: plot
tags: boundary value problem
expect: plot "0.1"

```ask
y'' - y = 0, y(0) = 0, y(1) = 1
```

## An ODE by Laplace transform
y'' + 2y' + 5y = 0, y(0) = 1, y'(0) = 1: transform, solve for Y, transform back.
level: advanced
tags: laplace transform
library: Core.Expressions.Expression, Calculus.Transforms, Calculus.Transforms+Laplace
expect: math "t(2 t\right) + e^{-t} \cdot \sin\left(2 t\right)"

```csharp
// transformed: (s^2 + 2s + 5) Y - s - 3 = 0
var s = Expression.Variable("s");
var Y = (s + 3) / (s * s + 2 * s + 5);
var solution = Transforms.Laplace.InverseTransform(Y, s, t);
Console.WriteLine($"y(0) = {solution.Evaluate(t.Is(0))}");
solution
```

## Heat equation with a source
u_t = u_xx + sin x + sin 3x on [0, pi]: the two modes rise towards the steady state.
level: advanced
tags: heat equation, partial differential equation
library: Calculus.BoundaryValueProblems, Calculus.EndCondition
expect: math "\cdot \sin\left(3 x\right) - e^{-t} \cdot \sin x"

```csharp
var source = Sin(x) + Sin(3 * x);
var u = BoundaryValueProblems.HeatEquation(0, x, t, 1, Pi,
    EndCondition.Dirichlet(0), EndCondition.Dirichlet(0), source);
u.PartialSum
```

## Poisson equation in a disk
Value problem with source 4 in the unit disk and boundary values sin θ: u = r^2 - 1 + r sin θ.
level: advanced
tags: poisson equation, partial differential equation, disk
library: Core.Expressions.Expression, Calculus.BoundaryValueProblems
expect: math "ot \sin \theta = r^{2} + r \cdot \sin \theta - 1"

```csharp
var r = Expression.Variable("r");
var theta = Expression.Variable("θ");
var u = BoundaryValueProblems.PoissonDisk(4, Sin(theta), theta, r, 1, terms: 3);
u.PartialSum
```
