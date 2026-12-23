using System.Globalization;
using System.Net;
using System.Text;
using AxiomSharp.GraphTheory;

namespace AxiomPlayground.Engine;

/// <summary>Draws a graph as SVG with a deterministic force-directed layout.</summary>
internal static class GraphDrawing
{
    private const int Width = 560, Height = 400, Margin = 34, Radius = 17, MaxVertices = 80;

    public static Picture Draw<T>(Graph<T> graph, IEnumerable<Graph<T>.Edge<T>>? highlight) where T : IEquatable<T>
    {
        var vertices = graph.Vertices.ToList();
        if (vertices.Count > MaxVertices) throw new ArgumentException($"The drawing is limited to {MaxVertices} vertices.");
        var index = vertices.Select((v, i) => (v, i)).ToDictionary(p => p.v, p => p.i);
        var edges = graph.Edges.ToList();
        var marked = new HashSet<(int, int)>();
        foreach (var e in highlight ?? [])
        {
            marked.Add((index[e.Source], index[e.Target]));
            if (!graph.IsDirected) marked.Add((index[e.Target], index[e.Source]));
        }
        var points = Layout(vertices.Count, edges.Select(e => (index[e.Source], index[e.Target])).ToList());
        bool weighted = edges.Any(e => e.Weight != AxiomSharp.Core.NumberSystems.Rational.One);

        static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        var sb = new StringBuilder();
        sb.Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {Width} {Height}\" class=\"graph-svg\" role=\"img\" aria-label=\"Graph drawing\">");
        var labels = new StringBuilder();
        foreach (var e in edges)
        {
            int from = index[e.Source], to = index[e.Target];
            var (a, b) = (points[from], points[to]);
            string hi = marked.Contains((from, to)) ? " hi" : "";
            double mx, my;
            if (from == to)
            {
                sb.Append($"<circle cx=\"{F(a.X)}\" cy=\"{F(a.Y - Radius - 9)}\" r=\"12\" class=\"graph-edge{hi}\"/>");
                (mx, my) = (a.X, a.Y - Radius - 24);
            }
            else
            {
                double dx = b.X - a.X, dy = b.Y - a.Y, len = Math.Max(1e-9, Math.Sqrt(dx * dx + dy * dy));
                double ux = dx / len, uy = dy / len;
                // two arcs in opposite directions bend apart
                double bend = graph.IsDirected && graph.HasEdge(e.Target, e.Source) ? 22 : 0;
                double cx = (a.X + b.X) / 2 - uy * bend, cy = (a.Y + b.Y) / 2 + ux * bend;
                double tx = b.X - cx, ty = b.Y - cy, tl = Math.Max(1e-9, Math.Sqrt(tx * tx + ty * ty));
                tx /= tl;
                ty /= tl;
                double endX = b.X - tx * Radius, endY = b.Y - ty * Radius;
                sb.Append($"<path d=\"M{F(a.X)} {F(a.Y)}Q{F(cx)} {F(cy)} {F(endX)} {F(endY)}\" class=\"graph-edge{hi}\"/>");
                if (graph.IsDirected)
                    sb.Append($"<path d=\"M{F(endX)} {F(endY)}L{F(endX - 11 * tx - 5 * ty)} {F(endY - 11 * ty + 5 * tx)}L{F(endX - 11 * tx + 5 * ty)} {F(endY - 11 * ty - 5 * tx)}Z\" class=\"graph-head{hi}\"/>");
                (mx, my) = ((a.X + b.X) / 2 - uy * bend / 2, (a.Y + b.Y) / 2 + ux * bend / 2);
            }
            if (weighted) labels.Append($"<text x=\"{F(mx)}\" y=\"{F(my + 4)}\" class=\"graph-weight\" text-anchor=\"middle\">{WebUtility.HtmlEncode(e.Weight.ToString())}</text>");
        }
        sb.Append(labels);
        for (int i = 0; i < vertices.Count; i++)
        {
            sb.Append($"<circle cx=\"{F(points[i].X)}\" cy=\"{F(points[i].Y)}\" r=\"{Radius}\" class=\"graph-node\"/>");
            sb.Append($"<text x=\"{F(points[i].X)}\" y=\"{F(points[i].Y + 4.5)}\" class=\"graph-label\" text-anchor=\"middle\">{WebUtility.HtmlEncode(vertices[i].ToString())}</text>");
        }
        sb.Append("</svg>");
        return new Picture(sb.ToString());
    }

    /// <summary>Fruchterman-Reingold from a circle (no randomness), then stretched to the picture.</summary>
    private static (double X, double Y)[] Layout(int n, IReadOnlyList<(int A, int B)> edges)
    {
        var p = new (double X, double Y)[n];
        for (int i = 0; i < n; i++) p[i] = (Math.Cos(2 * Math.PI * i / n), Math.Sin(2 * Math.PI * i / n));
        double k = 2.0 / Math.Sqrt(Math.Max(1, n)), heat = 0.2;
        for (int step = 0; step < 200; step++, heat *= 0.98)
        {
            var move = new (double X, double Y)[n];
            void Push(int i, int j, Func<double, double> force)
            {
                double dx = p[i].X - p[j].X, dy = p[i].Y - p[j].Y, d = Math.Max(0.01, Math.Sqrt(dx * dx + dy * dy)), f = force(d);
                move[i] = (move[i].X + dx / d * f, move[i].Y + dy / d * f);
                move[j] = (move[j].X - dx / d * f, move[j].Y - dy / d * f);
            }
            for (int i = 0; i < n; i++)
                for (int j = i + 1; j < n; j++) Push(i, j, d => k * k / d);
            foreach (var (a, b) in edges)
                if (a != b) Push(a, b, d => -d * d / k);
            for (int i = 0; i < n; i++)
            {
                // a weak pull to the centre keeps separate components in the picture
                double mx = move[i].X - 0.1 * p[i].X, my = move[i].Y - 0.1 * p[i].Y;
                double m = Math.Max(1e-9, Math.Sqrt(mx * mx + my * my)), s = Math.Min(m, heat) / m;
                p[i] = (p[i].X + mx * s, p[i].Y + my * s);
            }
        }
        if (n == 0) return p;
        double x0 = p.Min(q => q.X), x1 = p.Max(q => q.X), y0 = p.Min(q => q.Y), y1 = p.Max(q => q.Y);
        for (int i = 0; i < n; i++)
            p[i] = (x1 - x0 < 1e-9 ? Width / 2.0 : Margin + (p[i].X - x0) / (x1 - x0) * (Width - 2 * Margin),
                    y1 - y0 < 1e-9 ? Height / 2.0 : Margin + (p[i].Y - y0) / (y1 - y0) * (Height - 2 * Margin));
        return p;
    }
}
