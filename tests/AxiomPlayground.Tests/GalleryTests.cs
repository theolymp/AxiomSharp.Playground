using System.Globalization;
using System.Text.RegularExpressions;
using AxiomPlayground.Engine;
using Xunit;

namespace AxiomPlayground.Tests;

public class GalleryTests
{
    // the embedded style stands in for the page's stylesheet, which an <img> cannot use
    private const string Style = "<style>:root{--f:#ffffff;--g:#dde8e5;--a:#5b7478;--i:#10292e;--c:#0e3b43}svg{color:var(--i)}"
        + "@media(prefers-color-scheme:dark){:root{--f:#0e333b;--g:#1c454e;--a:#9dbbbb;--i:#e9f1ef;--c:#f0a202;--s0:#6cb4f0;--s1:#fb923c;--s2:#4ade80;--s3:#c99bff;--s4:#fbbf24;--s5:#2dd4bf}"
        + "[stroke='#0072B2']{stroke:#56b4e9}[stroke='#D55E00']{stroke:#ff8a3d}[stroke='#009E73']{stroke:#2fd3a5}}"
        + ".plot-frame{fill:var(--f);stroke:var(--a)}.plot-grid{stroke:var(--g)}.plot-axis{stroke:var(--a);stroke-width:2}"
        + ".plot-tick,.plot-legend,.plot-title{display:none}.field-mark{stroke:var(--a);stroke-width:2;fill:none}"
        + ".graph-edge{stroke:var(--a);stroke-width:2;fill:none}.graph-head{fill:var(--a)}.graph-edge.hi{stroke:var(--c);stroke-width:5}"
        + ".graph-head.hi{fill:var(--c)}.graph-node{fill:var(--f);stroke:var(--c);stroke-width:2}"
        + ".spectro-dark{display:none}@media(prefers-color-scheme:dark){.spectro-light{display:none}.spectro-dark{display:inline}}"
        + ".face{stroke:var(--f);stroke-width:.5}.graph-label{fill:var(--i);font:600 18px system-ui}.graph-weight{fill:var(--i);font:16px system-ui}"
        + "svg[preserveAspectRatio=none] :is(path,line){vector-effect:non-scaling-stroke}"
        + "svg[preserveAspectRatio=none] path[stroke-width='2']{stroke-width:2.6px}</style>";

    private static string Folder()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AxiomPlayground.slnx"))) dir = dir.Parent;
        return Path.Combine(dir!.FullName, "src", "AxiomPlayground.Web", "wwwroot", "thumbs");
    }

    private static string Draw(Example e)
    {
        SignalPictures.SpectrogramSize.Value = (200, 110); // small pixels for a small picture
        var svg = e.Mode == "nb"
            ? ExampleRun.Of(e).Picture!.Svg
            : new QueryEngine().Run(e.Text).Pods.First(p => p.Kind == PodKind.Plot).Svg!;
        svg = svg[..(svg.IndexOf("</svg>", StringComparison.Ordinal) + 6)]; // a Bode plot has two panels; the first will do
        svg = svg.Replace("viewBox=\"0 0 640 444\"", "viewBox=\"0 0 640 380\""); // cut off the legend, its text is too small to read
        int rows = System.Text.RegularExpressions.Regex.Count(svg, "class=\"plot-legend\"");
        if (e.Mode == "nb" && rows > 1) // the same for any number of rows: 20 units each and 4 above them
            svg = System.Text.RegularExpressions.Regex.Replace(svg, "(viewBox=\"0 0 \\d+ )(\\d+)\"",
                m => $"{m.Groups[1].Value}{int.Parse(m.Groups[2].Value) - rows * 20 - 4}\"");
        svg = Fill(svg);
        int open = svg.IndexOf('>') + 1;
        return svg[..open] + Style + svg[open..];
    }

    // A plot shows only its frame (the labels around it are hidden anyway), and flat curves are stretched to the height,
    // by at most 2.5: the strokes keep their width on the screen (see the style), so stretching does not thin them.
    private static string Fill(string svg)
    {
        var frame = Regex.Match(svg, "<rect x=\"([\\d.]+)\" y=\"([\\d.]+)\" width=\"([\\d.]+)\" height=\"([\\d.]+)\" class=\"plot-frame\"");
        if (!frame.Success) return svg;
        double Value(Group g) => double.Parse(g.Value, CultureInfo.InvariantCulture);
        var (x, y, width, height) = (Value(frame.Groups[1]), Value(frame.Groups[2]), Value(frame.Groups[3]), Value(frame.Groups[4]));
        var heights = Regex.Matches(svg, "<path d=\"([^\"]+)\" fill=\"none\"")
            .SelectMany(p => Regex.Matches(p.Groups[1].Value, "[ML] ?-?[\\d.]+[ ,](-?[\\d.]+)").Select(m => Value(m.Groups[1])))
            .Where(v => v >= y && v <= y + height).ToList();
        var (top, span) = (y, height);
        if (heights.Count > 1)
        {
            span = Math.Clamp((heights.Max() - heights.Min()) * 1.12, height / 2.5, height);
            top = Math.Clamp((heights.Max() + heights.Min() - span) / 2, y, y + height - span);
        }
        return Regex.Replace(svg, "viewBox=\"[^\"]+\"", FormattableString.Invariant(
            $"viewBox=\"{x:0.##} {top:0.##} {width:0.##} {span:0.##}\" preserveAspectRatio=\"none\""), RegexOptions.None, TimeSpan.FromSeconds(1));
    }

    // the pictures number their clip paths with a running counter: in a file the ids come from the file
    // instead, so that drawing again changes nothing and no two thumbnails on a page share an id
    private static string OwnIds(string svg, string file)
    {
        var numbers = Regex.Matches(svg, @"plot-clip-(\d+)").Select(m => m.Groups[1].Value).Distinct().ToList();
        return Regex.Replace(svg, @"plot-clip-(\d+)", m => $"plot-clip-{Path.GetFileNameWithoutExtension(file)}-{numbers.IndexOf(m.Groups[1].Value)}");
    }

    /// <summary>Set the environment variable WRITE_THUMBNAILS to redraw the files after a change to a picture.</summary>
    [Fact]
    public void EveryPictureExampleHasAThumbnail()
    {
        var folder = Folder();
        var pictures = Examples.All.Where(ExampleIndex.HasPicture).ToList();
        Assert.NotEmpty(pictures);
        if (Environment.GetEnvironmentVariable("WRITE_THUMBNAILS") is not null)
        {
            Directory.CreateDirectory(folder);
            foreach (var e in pictures)
            {
                try { File.WriteAllText(Path.Combine(folder, ExampleIndex.Thumbnail(e)), OwnIds(Draw(e), ExampleIndex.Thumbnail(e))); }
                catch (Exception ex) { throw new InvalidOperationException(e.Title, ex); }
            }
        }
        Assert.All(pictures, e => Assert.True(File.Exists(Path.Combine(folder, ExampleIndex.Thumbnail(e))), e.Title));
        Assert.Equal(pictures.Count, pictures.Select(ExampleIndex.Thumbnail).Distinct().Count());
    }

    // the rule, not a list of titles: whatever draws when it runs is shown with a picture in the gallery
    [Fact]
    public void EveryExampleThatDrawsHasAPicture()
    {
        var missing = Examples.All.Where(e => e.Kinds.Contains("plot") != Draws(e) && !e.Kinds.Contains("interactive")).Select(e => e.Title).ToList();
        Assert.True(missing.Count == 0, string.Join("; ", missing));
    }

    private static bool Draws(Example e) => e.Mode == "nb"
        ? ExampleRun.Of(e).Picture?.Svg is { Length: > 0 }
        : new QueryEngine().Run(e.Text).Pods.Any(p => p.Kind == PodKind.Plot);

    [Fact]
    public void TheFeaturedExamplesShowAPictureOrAFormula()
    {
        Assert.Equal(6, ExampleIndex.Featured.Count);
        Assert.All(ExampleIndex.Featured, title =>
        {
            var e = Examples.All.Single(x => x.Title == title);
            Assert.True(ExampleIndex.HasPicture(e) != (ExampleIndex.FeaturedFormula(e) is not null), title);
        });
    }
}
