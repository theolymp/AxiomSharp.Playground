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
        + ".face{stroke:var(--f);stroke-width:.5}.graph-label{fill:var(--i);font:600 18px system-ui}.graph-weight{fill:var(--i);font:16px system-ui}</style>";

    private static string Folder()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AxiomPlayground.slnx"))) dir = dir.Parent;
        return Path.Combine(dir!.FullName, "src", "AxiomPlayground.Web", "wwwroot", "thumbs");
    }

    private static string Draw(Example e)
    {
        var svg = e.Mode == "nb"
            ? new NotebookRunner().Run(e.Text).Picture!.Svg
            : new QueryEngine().Run(e.Text).Pods.First(p => p.Kind == PodKind.Plot).Svg!;
        svg = svg[..(svg.IndexOf("</svg>", StringComparison.Ordinal) + 6)]; // a Bode plot has two panels; the first will do
        svg = svg.Replace("viewBox=\"0 0 640 444\"", "viewBox=\"0 0 640 380\""); // cut off the legend, its text is too small to read
        int rows = System.Text.RegularExpressions.Regex.Count(svg, "class=\"plot-legend\"");
        if (e.Mode == "nb" && rows > 1) // the same for any number of rows: 20 units each and 4 above them
            svg = System.Text.RegularExpressions.Regex.Replace(svg, "(viewBox=\"0 0 \\d+ )(\\d+)\"",
                m => $"{m.Groups[1].Value}{int.Parse(m.Groups[2].Value) - rows * 20 - 4}\"");
        int open = svg.IndexOf('>') + 1;
        return svg[..open] + Style + svg[open..];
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
            foreach (var e in pictures) File.WriteAllText(Path.Combine(folder, ExampleIndex.Thumbnail(e)), Draw(e));
        }
        Assert.All(pictures, e => Assert.True(File.Exists(Path.Combine(folder, ExampleIndex.Thumbnail(e))), e.Title));
        Assert.Equal(pictures.Count, pictures.Select(ExampleIndex.Thumbnail).Distinct().Count());
    }

    [Fact]
    public void SearchAndTopicsFilterTheExamples()
    {
        Assert.All(Examples.All, e => Assert.Contains(ExampleIndex.Topic(e), ExampleIndex.Topics));
        Assert.Contains(Examples.All, e => e.Title == "Bode diagram" && ExampleIndex.Matches(e, "BODE resonant", "Control and signals"));
        Assert.DoesNotContain(Examples.All, e => ExampleIndex.Matches(e, "zzzz", null));
        Assert.All(Examples.All.Where(e => ExampleIndex.Matches(e, "", "Notebook")), e => Assert.Equal("nb", e.Mode));
    }
}
