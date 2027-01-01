using System.Collections;
using System.Numerics;
using System.Runtime.CompilerServices;
using AxiomSharp.Core;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomPlayground.Engine;

/// <summary>Whether a result is exact, rounded, or not a mathematical value at all (a text, a plot, a sound).</summary>
public enum Precision { None, Exact, Rounded, Unknown }

/// <summary>
/// Tells exact from rounded results by the type of the value, never by its text: integers, <see cref="Rational"/> and
/// expressions over them are exact; anything holding floating-point or decimal numbers is rounded. A fraction with a very
/// large denominator may be the approximation of an irrational number, so nothing is claimed about it.
/// </summary>
public static class Exactness
{
    public static Precision Of(object? value) => Of(value, 0);

    private static Precision Of(object? value, int depth)
    {
        switch (value)
        {
            case null or string or char or bool or Enum or Delegate or Picture or LiveCell: return Precision.None;
            case AxiomSharp.Audio.AudioBuffer<double> or AxiomSharp.Audio.AudioBuffer<float>: return Precision.None;
        }
        if (depth > 6) return Precision.None;
        var type = value.GetType();
        if (IsFloating(type)) return Precision.Rounded;
        if (value is Rational fraction) return MayBeApproximate(fraction) ? Precision.Unknown : Precision.Exact;
        if (IsWhole(type)) return Precision.Exact;
        // a result that says so itself, such as the outcome of the equation solver
        if (type.GetProperty("IsExact") is { PropertyType: var flag } property && flag == typeof(bool))
            return (bool)property.GetValue(value)! ? Precision.Exact : Precision.Rounded;
        if (value is AxiomSharp.LinearAlgebra.Matrix or AxiomSharp.LinearAlgebra.Vector)
            return All((IEnumerable)value, depth);
        if (value is Expression expression) return InTree(expression);
        if (type.IsGenericType && type.GetGenericArguments().Any(IsFloating)) return Precision.Rounded;
        if (value is ITuple tuple) return Combine(Enumerable.Range(0, tuple.Length).Select(i => Of(tuple[i], depth + 1)));
        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(KeyValuePair<,>))
            return Combine([Of(type.GetProperty("Key")!.GetValue(value), depth + 1), Of(type.GetProperty("Value")!.GetValue(value), depth + 1)]);
        if (value is IEnumerable items) return All(items, depth);
        if (type.Namespace?.StartsWith("AxiomSharp", StringComparison.Ordinal) == true)
        {
            if (type.GetProperties().Any(p => IsFloating(p.PropertyType))) return Precision.Rounded;
            if (value is IMathFormattable) return Precision.Exact;
        }
        return Precision.None;
    }

    private static Precision All(IEnumerable items, int depth) => Combine(items.Cast<object?>().Take(10_000).Select(o => Of(o, depth + 1)));

    // one rounded part makes the whole rounded
    private static Precision Combine(IEnumerable<Precision> parts)
    {
        var result = Precision.None;
        foreach (var part in parts)
        {
            if (part == Precision.Rounded) return part;
            if (part == Precision.Unknown || (part == Precision.Exact && result == Precision.None)) result = part;
        }
        return result;
    }

    // more than about 15 digits: Evaluate gives sin(1) as such a fraction
    private static bool MayBeApproximate(Rational value) => value.Denominator.GetBitLength() > 50;

    // rounded when a constant of a floating-point domain, or one marked as approximate, sits anywhere in the tree
    private static Precision InTree(Expression expression)
    {
        var result = Precision.Exact;
        var open = new Stack<Expression>([expression]);
        while (open.TryPop(out var node))
        {
            var type = node.GetType();
            if (type.IsGenericType && type.GetGenericArguments().Any(IsFloating)) return Precision.Rounded;
            if (node is ConstantExpression { IsApproximate: true }) return Precision.Rounded;
            if (node is ConstantExpression constant && MayBeApproximate(constant.Value)) result = Precision.Unknown;
            foreach (var child in node.GetChildren()) open.Push(child);
        }
        return result;
    }

    private static bool IsFloating(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        return type == typeof(double) || type == typeof(float) || type == typeof(decimal) || type == typeof(Half)
            || type == typeof(Complex) || type.IsArray && IsFloating(type.GetElementType()!)
            || type.IsGenericType && type.GetGenericArguments().Any(IsFloating);
    }

    private static bool IsWhole(Type type) =>
        type == typeof(Rational) || type == typeof(BigInteger) || type == typeof(int) || type == typeof(long)
        || type == typeof(short) || type == typeof(byte) || type == typeof(sbyte) || type == typeof(uint)
        || type == typeof(ulong) || type == typeof(ushort) || type == typeof(Int128) || type == typeof(UInt128);
}
