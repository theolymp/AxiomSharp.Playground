# Plots and graphs
Draw functions, surfaces, level lines and fields.

## Plot over a range
Ranges accept expressions such as 2pi.
level: first
kinds: plot
tags: function graph
expect: plot "−0.5"

```ask
plot sin x from 0 to 2pi
```

## Several curves
Separate curves with commas.
level: first
kinds: plot
tags: function graph, compare
expect: plot "−0.5"

```ask
plot sin x, cos x, sin x cos x from -3 to 3
```

## Product with a sine
A plain formula is simplified, evaluated and graphed.
level: first
kinds: plot
tags: function graph, trigonometry
expect: plot "−10"

```ask
x^2 sin x
```

## Damped oscillation
An envelope and the oscillation it bounds.
level: first
kinds: plot
tags: function graph, oscillation, decay
expect: plot "−0.8"

```ask
plot e^(-x/4) sin(3x), e^(-x/4), -e^(-x/4) from 0 to 12
```

## A surface
sin x cos y in three dimensions; drag to turn it.
level: further
kinds: interactive plot
tags: surface, three dimensions
expect: plot "x, y: -6.283 to 6.283, z: -0.985 to 0.985"

```ask
plot3d sin(x) cos(y)
```

## Level lines
Contours around a saddle between two hills and two hollows.
level: further
kinds: plot
tags: contour, two variables
expect: plot "-4"

```ask
contour x y e^(-(x^2 + y^2)/4) from -4 to 4
```

## A vector field
Rotation with a pull towards the centre.
level: further
kinds: plot
tags: field, arrows
expect: plot "-3"

```ask
vectorfield -y - x/3, x - y/3 from -3 to 3
```
