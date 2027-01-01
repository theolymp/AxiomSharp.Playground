# Optimal control and estimation
Best damping, regulators and filters for noisy states.

## Best damping of a transfer function
The squared error of a step response with the damping z as a letter, z + 1/(4z), is smallest at z = 1/2.
level: advanced
tags: damping, optimisation, transfer function
library: Core.Expressions.Expression, Control.ParametricTransferFunction
expect: math "\frac{1}{2}"

```csharp
var s = Expression.Variable("s");   // the analysis knows its letters by name
var z = Expression.Variable("z");
var error = new ParametricTransferFunction(s + 2 * z, s * s + 2 * z * s + 1, s);
Console.WriteLine($"error: {error.H2NormSquared().Value}");
error.MinimizeH2Norm()!.Parameter
```

## Exact LQR Riccati solution
The optimal regulator of the double integrator: P and the gain contain sqrt 3 exactly.
level: advanced
tags: lqr, riccati, regulator
library: Control.StateSpace, LinearAlgebra.Matrix, Core.Expressions.Expression, Control.Lqr
expect: math "d K = \begin{pmatrix} 1 & \sqrt{3} \end{pmatrix}"

```csharp
var model = new StateSpace(
    new Matrix(new Expression[,] { { 0, 1 }, { 0, 0 } }),
    new Matrix(new Expression[,] { { 0 }, { 1 } }),
    new Matrix(new Expression[,] { { 1, 0 } }));
var weights = new Matrix(new Expression[,] { { 1, 0 }, { 0, 1 } });
var lqr = Lqr.TwoByTwo(model, weights, 1);
lqr
```

## Exact Kalman filter
The steady-state gain for a position measurement of a double integrator: (sqrt 2, 1).
level: advanced
tags: kalman filter, estimation, noise
library: Control.StateSpace, LinearAlgebra.Matrix, Control.KalmanFilter
expect: text "[sqrt(2), 1]"

```csharp
var plant = new StateSpace(Matrix.Parse("[[0,1],[0,0]]"), Matrix.Parse("[[0],[1]]"), Matrix.Parse("[[1,0]]"));
KalmanFilter.Continuous(plant, Matrix.Parse("[[0,0],[0,1]]"), 1).Gain
```
