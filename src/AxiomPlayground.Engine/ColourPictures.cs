using System.Globalization;
using System.Net;
using System.Text;
using AxiomSharp.Colors;

namespace AxiomPlayground.Engine;

/// <summary>Pictures that show colours themselves instead of their codes.</summary>
internal static class ColourPictures
{
    private const int Width = 640, Gap = 8, PerRow = 6, Steps = 96;

    public static Picture Swatches(IReadOnlyList<(string Label, Srgb<double> Colour)> fields)
    {
        if (fields.Count == 0) throw new PlainMessageException("There is no colour to show.");
        int columns = Math.Min(fields.Count, PerRow), rows = (fields.Count + columns - 1) / columns;
        const int field = 90, row = field + 30;
        var size = (double)(Width - Gap * (columns - 1)) / columns;
        var svg = Start(rows * row, "Colours: " + string.Join(", ", fields.Select(f => $"{f.Label} {Hex(f.Colour)}")));
        for (int i = 0; i < fields.Count; i++)
        {
            var (x, y) = (i % columns * (size + Gap), i / columns * row);
            svg.Append($"<rect x=\"{F(x)}\" y=\"{y}\" width=\"{F(size)}\" height=\"{field}\" rx=\"4\" style=\"fill:{Hex(fields[i].Colour)}\"><title>{Hex(fields[i].Colour)}</title></rect>");
            Text(svg, F(x), y + field + 18, fields[i].Label);
        }

        return new(svg.Append("</svg>").ToString());
    }

    public static Picture Strips(IReadOnlyList<(string Label, Func<double, Srgb<double>> Colour)> bands)
    {
        if (bands.Count == 0) throw new PlainMessageException("There is no colour to show.");
        const int band = 48, row = band + 30;
        var svg = Start(bands.Count * row, "Colour bands: " + string.Join(", ", bands.Select(b => b.Label)));
        for (int k = 0; k < bands.Count; k++)
        {
            for (int i = 0; i < Steps; i++)
            {
                // half a unit of overlap, otherwise thin gaps show between the steps
                var width = (double)Width / Steps + (i < Steps - 1 ? 0.5 : 0);
                svg.Append($"<rect x=\"{F((double)Width * i / Steps)}\" y=\"{k * row}\" width=\"{F(width)}\" height=\"{band}\" style=\"fill:{Hex(bands[k].Colour(i / (Steps - 1.0)))}\"/>");
            }

            Text(svg, "0", k * row + band + 18, bands[k].Label);
        }

        return new(svg.Append("</svg>").ToString());
    }

    internal static string Hex(Srgb<double> c) => $"#{Byte(c.R):x2}{Byte(c.G):x2}{Byte(c.B):x2}";

    private static int Byte(double v) => double.IsFinite(v)
        ? (int)Math.Round(255 * Math.Clamp(v, 0, 1))
        : throw new PlainMessageException("The parts of a colour must be finite numbers.");

    private static StringBuilder Start(int height, string label) => new(
        $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {Width} {height}\" class=\"plot-svg\" role=\"img\" aria-label=\"{WebUtility.HtmlEncode(label)}\">");

    private static void Text(StringBuilder svg, string x, int y, string label)
        => svg.Append($"<text x=\"{x}\" y=\"{y}\" class=\"plot-legend\">{WebUtility.HtmlEncode(label)}</text>");

    private static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
}
