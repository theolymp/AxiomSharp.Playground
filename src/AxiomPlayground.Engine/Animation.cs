using AxiomSharp.Physics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace AxiomPlayground.Engine;

/// <summary>A colour of a shape in an animation; the page picks the shade for the light and the dark theme.</summary>
public enum Ink { Plain, Blue, Orange, Green, Violet, Amber, Teal }

/// <summary>A place in the plane of an animation. A pair <c>(x, y)</c> or a mass stands for it.</summary>
public readonly record struct ScenePoint(double X, double Y)
{
    public static implicit operator ScenePoint((double X, double Y) at) => new(at.X, at.Y);
    public static implicit operator ScenePoint(MassShape mass) => mass.At;
}

/// <summary>One thing drawn in a frame of an animation, made by <c>Rod</c>, <c>Mass</c>, <c>Spring</c> and the like.</summary>
public class SceneShape
{
    internal SceneShape(string kind, ScenePoint[] points, Ink ink, bool pale = false)
        => (Kind, Points, Ink, Pale) = (kind, points, ink, pale);

    internal string Kind { get; }
    internal ScenePoint[] Points { get; }
    internal Ink Ink { get; }
    internal bool Pale { get; }
    internal double Size { get; init; }
    internal double Seconds { get; init; }
    internal string? Text { get; init; }
    internal double Value { get; init; }

    internal bool IsCurve => Kind == "curve";
    internal int Numbers => IsCurve ? 1 : 2 * Points.Length;

    // what has to stay the same from frame to frame: everything but the coordinates
    internal bool SameAs(SceneShape other) => Kind == other.Kind && Points.Length == other.Points.Length && Ink == other.Ink
        && Pale == other.Pale && Size.Equals(other.Size) && Seconds.Equals(other.Seconds) && Text == other.Text;
}

/// <summary>A round mass; other shapes take it as a place: <c>Rod((0, 0), bob)</c>, <c>Trail(bob, 2)</c>.</summary>
public sealed class MassShape : SceneShape
{
    internal MassShape(ScenePoint at, double size, Ink ink, bool pale) : base("mass", [at], ink, pale) => Size = size;

    /// <summary>The centre.</summary>
    public ScenePoint At => Points[0];

    internal Ink Colour => Ink;
}

/// <summary>What never changes of one shape of an animation. <see cref="Trail"/> counts frames; <see cref="Size"/> is a radius.</summary>
public sealed record MotionShape(string Kind, int Ink, bool Pale, int Points, double Size, int Trail, string? Text);

/// <summary>
/// An animation as the page plays it: <see cref="Frames"/> frames, <see cref="FrameTime"/> seconds apart. <see cref="Data"/> holds
/// little-endian 32-bit floats in base64, all numbers of one frame after the other: x and y of every point of a shape, one value
/// for a curve. <see cref="Bounds"/> are left, right, bottom and top of the scene. <see cref="Method"/>, <see cref="Step"/> and
/// <see cref="Drift"/> describe a simulation; <see cref="Stopped"/> says why the run ended early.
/// </summary>
public sealed record Motion(string? Title, double FrameTime, int Frames, IReadOnlyList<MotionShape> Shapes, double[] Bounds, string Data,
    SymplecticMethod? Method = null, double? Step = null, double? Drift = null, int StepsPerFrame = 0, string? Stopped = null)
{
    /// <summary>The numbers of one frame.</summary>
    public int Width => Shapes.Sum(s => s.Kind == "curve" ? 1 : 2 * s.Points);

    /// <summary>The numbers of all frames.</summary>
    public float[] Values() => MemoryMarshal.Cast<byte, float>(Convert.FromBase64String(Data)).ToArray();
}

/// <summary>Collects the frames of an animation and draws its still picture.</summary>
internal sealed class MotionBuilder
{
    public const int MaxFrames = 3601, MaxShapes = 500, MaxNumbers = 600_000;

    private readonly List<float> _data = [];
    private SceneShape[]? _first;
    private double _left = double.PositiveInfinity, _right = double.NegativeInfinity, _bottom = double.PositiveInfinity, _top = double.NegativeInfinity;

    public int Frames { get; private set; }

    /// <summary>The number of frames of a run of <paramref name="seconds"/> with this frame time, checked.</summary>
    public static int Count(double seconds, double frameTime)
    {
        double count = Math.Round(seconds / frameTime) + 1;
        if (!(count >= 2)) throw new PlainMessageException("An animation needs at least two frames: make it longer.");
        if (count > MaxFrames)
            throw new PlainMessageException(string.Create(CultureInfo.InvariantCulture,
                $"That is {count:0} frames; an animation holds at most {MaxFrames}. Make it shorter or take fewer frames per second."));
        return (int)count;
    }

    /// <summary>Adds a frame; false, and nothing added, when a number in it is not finite.</summary>
    public bool Add(SceneShape[]? shapes, int planned)
    {
        if (shapes is null || shapes.Length == 0 || shapes.Any(s => s is null)) throw new PlainMessageException("A frame needs at least one shape.");
        if (_first is null)
        {
            if (shapes.Length > MaxShapes) throw new PlainMessageException($"A frame holds at most {MaxShapes} shapes; this one has {shapes.Length}.");
            long numbers = (long)shapes.Sum(s => s.Numbers) * planned;
            if (numbers > MaxNumbers)
                throw new PlainMessageException(string.Create(CultureInfo.InvariantCulture,
                    $"The animation would send {numbers} numbers; at most {MaxNumbers} are possible. Use fewer shapes or points, a shorter run or fewer frames per second."));
        }
        else if (shapes.Length != _first.Length || !shapes.Zip(_first).All(p => p.First.SameAs(p.Second)))
            throw new PlainMessageException($"Every frame needs the same shapes, in the same order; only places and curve values may change. Frame {Frames} differs from the first one.");
        // the check comes first, so that a frame is taken as a whole or not at all
        foreach (var shape in shapes)
        {
            if (shape.IsCurve ? !float.IsFinite((float)shape.Value) : shape.Points.Any(p => !float.IsFinite((float)p.X) || !float.IsFinite((float)p.Y)))
            {
                if (_first is null) throw new PlainMessageException("The first frame holds a number that is not finite.");
                return false;
            }
        }
        _first ??= shapes;
        foreach (var shape in shapes)
        {
            if (shape.IsCurve) { _data.Add((float)shape.Value); continue; }
            foreach (var p in shape.Points)
            {
                _data.Add((float)p.X);
                _data.Add((float)p.Y);
                double r = Math.Max(shape.Size, 0);
                (_left, _right) = (Math.Min(_left, p.X - r), Math.Max(_right, p.X + r));
                (_bottom, _top) = (Math.Min(_bottom, p.Y - r), Math.Max(_top, p.Y + r));
            }
        }
        Frames++;
        return true;
    }

    public Picture Build(double frameTime, string? title, SymplecticMethod? method = null, double? step = null, double? drift = null,
        int stepsPerFrame = 0, string? stopped = null)
    {
        var first = _first!;
        if (!double.IsFinite(_left)) (_left, _right, _bottom, _top) = (-1, 1, -1, 1); // curves only
        double span = Math.Max(_right - _left, _top - _bottom);
        if (!(span > 0)) span = 2;
        double pad = span * 0.06;
        // a scene that is flat in one direction still gets some room there
        double wide = Math.Max(_right - _left, span * 0.3), high = Math.Max(_top - _bottom, span * 0.3);
        double cx = (_left + _right) / 2, cy = (_bottom + _top) / 2;
        double[] bounds = [cx - wide / 2 - pad, cx + wide / 2 + pad, cy - high / 2 - pad, cy + high / 2 + pad];
        var shapes = first.Select(s => new MotionShape(s.Kind, (int)s.Ink, s.Pale, s.IsCurve ? 0 : s.Points.Length,
            s.Kind == "mass" ? (s.Size > 0 ? s.Size : span / 40) : 0,
            s.Kind == "trail" ? (int)Math.Clamp(Math.Round(s.Seconds / frameTime), 1, MaxFrames) : 0, s.Text)).ToList();
        var values = CollectionsMarshal.AsSpan(_data);
        var motion = new Motion(title, frameTime, Frames, shapes, bounds, Convert.ToBase64String(MemoryMarshal.AsBytes(values)),
            method, step, drift is { } d && double.IsFinite(d) ? d : null, stepsPerFrame, stopped);
        return new Picture(Still(motion, values), Motion: motion);
    }

    // one frame a little after the middle, with its trails, as an SVG: thumbnails, print and pages without the script
    private static string Still(Motion motion, ReadOnlySpan<float> values)
    {
        double left = motion.Bounds[0], right = motion.Bounds[1], bottom = motion.Bounds[2], top = motion.Bounds[3];
        const double width = 640;
        double height = Math.Round(Math.Clamp(width * (top - bottom) / (right - left), 220, 440));
        double scale = Math.Min(width / (right - left), height / (top - bottom));
        double SX(double x) => width / 2 + (x - (left + right) / 2) * scale;
        double SY(double y) => height / 2 - (y - (bottom + top) / 2) * scale;
        static string F(double d) => d.ToString("0.##", CultureInfo.InvariantCulture);
        int frame = (motion.Frames - 1) * 3 / 5, stride = motion.Width;
        var sb = new StringBuilder();
        var label = System.Net.WebUtility.HtmlEncode(motion.Title ?? "animation");
        sb.Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {F(width)} {F(height)}\" class=\"plot-svg\" role=\"img\" aria-label=\"{label}\">");
        int at = 0;
        foreach (var shape in motion.Shapes)
        {
            int offset = at;
            at += shape.Kind == "curve" ? 1 : 2 * shape.Points;
            if (shape.Kind == "curve") continue;
            var colour = shape.Ink == 0 ? "currentColor" : SvgPlot.Colors[shape.Ink - 1];
            var pale = shape.Pale ? " opacity=\"0.35\"" : "";
            var now = values.Slice(frame * stride + offset, 2 * shape.Points);
            string Point(ReadOnlySpan<float> v, int i) => F(SX(v[2 * i])) + " " + F(SY(v[2 * i + 1]));
            void Line(string path, double thick) => sb.Append($"<path d=\"{path}\" fill=\"none\" stroke=\"{colour}\" stroke-width=\"{F(thick)}\" stroke-linecap=\"round\" stroke-linejoin=\"round\"{pale}/>");
            switch (shape.Kind)
            {
                case "mass":
                    sb.Append($"<circle cx=\"{F(SX(now[0]))}\" cy=\"{F(SY(now[1]))}\" r=\"{F(Math.Max(shape.Size * scale, 2))}\" fill=\"{colour}\"{pale}/>");
                    break;
                case "note":
                    // on a phone the class makes the text 24 units high (about 13 px); a note near a side is moved inside
                    double half = 6.5 * shape.Text!.Length, at0 = SX(now[0]);
                    if (2 * half < width) at0 = Math.Clamp(at0, half, width - half);
                    sb.Append($"<text x=\"{F(at0)}\" y=\"{F(SY(now[1]))}\" class=\"scene-note\" fill=\"{colour}\" text-anchor=\"middle\" font-size=\"16\"{pale}>{System.Net.WebUtility.HtmlEncode(shape.Text)}</text>");
                    break;
                case "trail":
                    var path = new StringBuilder();
                    int from = Math.Max(0, frame - shape.Trail);
                    for (int f = from; f <= frame; f++)
                        path.Append(f == from ? "M " : " L ").Append(Point(values.Slice(f * stride + offset, 2), 0));
                    sb.Append($"<path d=\"{path}\" fill=\"none\" stroke=\"{colour}\" stroke-width=\"1.5\" opacity=\"0.6\"/>");
                    break;
                case "spring":
                    Line(Zigzag(SX(now[0]), SY(now[1]), SX(now[2]), SY(now[3])), 2);
                    break;
                default:
                    var line = new StringBuilder("M ").Append(Point(now, 0));
                    for (int i = 1; i < shape.Points; i++) line.Append(" L ").Append(Point(now, i));
                    if (shape.Kind == "arrow") line.Append(Head(SX(now[0]), SY(now[1]), SX(now[2]), SY(now[3])));
                    Line(line.ToString(), shape.Kind == "rod" ? 3.5 : 2);
                    break;
            }
        }
        return sb.Append("</svg>").ToString();

        // the same coils and head as the page draws (js/animation.js)
        static string Zigzag(double x0, double y0, double x1, double y1)
        {
            double dx = x1 - x0, dy = y1 - y0, length = Math.Sqrt(dx * dx + dy * dy);
            var path = new StringBuilder($"M {F(x0)} {F(y0)}");
            if (length > 0)
                for (int i = 0; i <= 15; i++)
                {
                    double along = 0.15 + 0.7 * i / 15, side = i is 0 or 15 ? 0 : i % 2 == 0 ? 7 : -7;
                    path.Append($" L {F(x0 + dx * along - dy / length * side)} {F(y0 + dy * along + dx / length * side)}");
                }
            return path.Append($" L {F(x1)} {F(y1)}").ToString();
        }
        static string Head(double x0, double y0, double x1, double y1)
        {
            double angle = Math.Atan2(y1 - y0, x1 - x0);
            return $" M {F(x1 - 10 * Math.Cos(angle - 0.45))} {F(y1 - 10 * Math.Sin(angle - 0.45))} L {F(x1)} {F(y1)}"
                + $" L {F(x1 - 10 * Math.Cos(angle + 0.45))} {F(y1 - 10 * Math.Sin(angle + 0.45))}";
        }
    }
}
