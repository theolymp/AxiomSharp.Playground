# Formulas as markup
The same expression as LaTeX, MathML and a web page.

## One formula, three notations
A fraction written for TeX, for browsers and for Typst.
level: further
tags: latex, mathml, typst, export
library: Core.Expressions.Expression, Visualization.ExpressionRenderer
expect: console "<mfrac>"

```csharp
var f = Expression.Sin(x) / 2;
using var renderer = new AxiomSharp.Visualization.ExpressionRenderer();
Console.WriteLine(renderer.ToMathML(f));
f.ToLatex()
```
