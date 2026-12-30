namespace AxiomPlayground.Engine;

/// <summary>
/// Colour scales for level pictures, from the background of the theme to its strongest tone. The stops are joined in
/// the OKLab space, so that equal steps of the level look about equally far apart, and lightness only ever goes one way.
/// </summary>
internal static class ColorScale
{
    /// <summary>White through teal and blue to a deep violet.</summary>
    public static byte[] Light { get; } = Palette(0xFFFFFF, 0xBFE3DC, 0x45A9A4, 0x1F6FB2, 0x3B2A7A, 0x16062E);

    /// <summary>The dark panel colour through blue, teal and amber to a pale yellow.</summary>
    public static byte[] Dark { get; } = Palette(0x0E333B, 0x1D5277, 0x2F8288, 0x6CB472, 0xF0C24A, 0xFFF6C0);

    private static byte[] Palette(params int[] stops)
    {
        var lab = stops.Select(ToLab).ToArray();
        var palette = new byte[256 * 3];
        for (int i = 0; i < 256; i++)
        {
            double at = i / 255.0 * (lab.Length - 1);
            int k = Math.Min((int)at, lab.Length - 2);
            double share = at - k;
            var (l, a, b) = (lab[k].L + share * (lab[k + 1].L - lab[k].L), lab[k].A + share * (lab[k + 1].A - lab[k].A),
                lab[k].B + share * (lab[k + 1].B - lab[k].B));
            double x = Cube(l + 0.3963377774 * a + 0.2158037573 * b), y = Cube(l - 0.1055613458 * a - 0.0638541728 * b),
                z = Cube(l - 0.0894841775 * a - 1.2914855480 * b);
            palette[3 * i] = Encode(4.0767416621 * x - 3.3077115913 * y + 0.2309699292 * z);
            palette[3 * i + 1] = Encode(-1.2684380046 * x + 2.6097574011 * y - 0.3413193965 * z);
            palette[3 * i + 2] = Encode(-0.0041960863 * x - 0.7034186147 * y + 1.7076147010 * z);
        }
        return palette;
    }

    private static (double L, double A, double B) ToLab(int rgb)
    {
        static double Linear(int c)
        {
            double v = c / 255.0;
            return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        }
        double r = Linear(rgb >> 16), g = Linear((rgb >> 8) & 255), b = Linear(rgb & 255);
        double l = Math.Cbrt(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b);
        double m = Math.Cbrt(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b);
        double s = Math.Cbrt(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b);
        return (0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s, 1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s,
            0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s);
    }

    private static double Cube(double v) => v * v * v;

    private static byte Encode(double v)
    {
        v = Math.Clamp(v, 0, 1);
        v = v <= 0.0031308 ? 12.92 * v : 1.055 * Math.Pow(v, 1 / 2.4) - 0.055;
        return (byte)Math.Round(255 * v);
    }
}
