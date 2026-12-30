using System.Text;
using AxiomPlayground.Stamp;
using Xunit;

namespace AxiomPlayground.Tests;

/// <summary>The publish step that puts content hashes into the addresses, on a small stand-in for a published site.</summary>
public sealed class StampTests : IDisposable
{
    private readonly List<string> _folders = [];

    public void Dispose() => _folders.ForEach(folder => Directory.Delete(folder, recursive: true));

    private string Site(string script = "one();")
    {
        var root = Directory.CreateTempSubdirectory("stamp").FullName;
        _folders.Add(root);
        void Put(string path, string text)
        {
            var file = Path.Combine(root, path);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, text);
        }
        Put("index.html", """
            <base href="/" />
            <script>window.axiomVersions = {}; document.querySelector('meta[name="axiom-version"]');</script>
            <meta name="engine-worker" content="worker" />
            <link rel="stylesheet" href="css/app.css" />
            <script type="importmap"></script>
            <script src="js/a.js"></script>
            <script src="_framework/blazor.webassembly.js"></script>
            <a href="" class="reload">Reload</a>
            """);
        Put("css/app.css", "a { src: url(\"../fonts/f.woff2\") } b { x: url(data:,) }");
        Put("fonts/f.woff2", "font");
        Put("js/a.js", script);
        Put("js/a.js.gz", "old");
        Put("examples/m/algebra.md", "# Algebra");
        Put("service-worker.js", "/* Manifest version: sdk */\nworker();\n");
        Put("service-worker-assets.js", "self.assetsManifest = {};");
        Put("_framework/blazor.webassembly.js", "boot");
        Put("_framework/dotnet.js", "page runtime");
        Put("_framework/Core.aaaaaaaaaa.wasm", "core");
        Put("worker/worker.js", "import { dotnet } from './_framework/dotnet.js'; read('index.json');");
        Put("worker/_framework/dotnet.js", "engine runtime");
        Put("worker/_framework/Core.aaaaaaaaaa.wasm", "core");
        Put("worker/_framework/Engine.bbbbbbbbbb.wasm", "engine");
        Put("worker/docs/index.json", """["Core.json"]""");
        Put("worker/docs/Core.json", "{}");
        return root;
    }

    private static string Hash(string text) => Stamper.Hash(Encoding.UTF8.GetBytes(text));
    private static string Read(string root, string path) => File.ReadAllText(Path.Combine(root, path));
    private static bool Exists(string root, string path) => File.Exists(Path.Combine(root, path));

    [Fact]
    public void EveryAddressCarriesTheHashOfItsContent()
    {
        var root = Site();
        var version = Stamper.Run(root);
        var html = Read(root, "index.html");
        Assert.Contains($"src=\"js/a.js?v={Hash("one();")}\"", html);
        Assert.Contains($"href=\"css/app.css?v={Stamper.Hash(File.ReadAllBytes(Path.Combine(root, "css/app.css")))}\"", html);
        Assert.Contains($"src=\"_framework/blazor.webassembly.js?v={Hash("boot")}\"", html);
        Assert.Contains($"\"./_framework/dotnet.js\":\"./_framework/dotnet.{Hash("page runtime")}.js\"", html);
        Assert.Contains($"\"examples/m/algebra.md\":\"{Hash("# Algebra")}\"", html);
        Assert.Contains($"<meta name=\"axiom-version\" content=\"{version}\" />", html);
        Assert.Contains("<base href=\"/\" />", html); // the docs workflow still finds it
        Assert.Contains("href=\"\" class=\"reload\"", html);
        Assert.Contains($"url(\"../fonts/f.woff2?v={Hash("font")}\")", Read(root, "css/app.css"));
        Assert.Contains("url(data:,)", Read(root, "css/app.css"));
        Assert.False(Exists(root, "js/a.js.br"));

        var assets = Read(root, "service-worker-assets.js");
        Assert.Contains($"\"version\": \"{version}\"", assets);
        Assert.Contains($"js/a.js?v={Hash("one();")}", assets);
        Assert.Contains("_framework/Core.aaaaaaaaaa.wasm", assets);
        Assert.DoesNotContain("index.html", assets);
        Assert.Equal($"/* Manifest version: {version} */\nworker();\n", Read(root, "service-worker.js"));
    }

    [Fact]
    public void TheEngineSharesTheFrameworkFolder()
    {
        var root = Site();
        Stamper.Run(root);
        var engine = $"_framework/dotnet.engine.{Hash("engine runtime")}.js";
        Assert.True(Exists(root, engine));
        Assert.True(Exists(root, "_framework/Engine.bbbbbbbbbb.wasm"));
        Assert.False(Directory.Exists(Path.Combine(root, "worker/_framework")));
        var worker = Read(root, "worker/worker.js");
        Assert.Contains($"'../{engine}'", worker);
        Assert.Contains($"read('index.json?v={Stamper.Hash(File.ReadAllBytes(Path.Combine(root, "worker/docs/index.json")))}')", worker);
        Assert.Equal($"[\"Core.json?v={Hash("{}")}\"]", Read(root, "worker/docs/index.json"));
    }

    [Fact]
    public void TheSameSiteGetsTheSameNamesAndAChangeOnlyItsOwn()
    {
        string first = Site(), again = Site(), changed = Site("two();");
        Assert.Equal(Stamper.Run(first), Stamper.Run(again));
        Assert.Equal(Read(first, "index.html"), Read(again, "index.html"));
        Stamper.Run(changed);
        Assert.NotEqual(Read(first, "index.html"), Read(changed, "index.html"));
        var other = Read(changed, "service-worker-assets.js").Split('\n');
        var lines = Read(first, "service-worker-assets.js").Split('\n');
        Assert.Equal(2, lines.Except(other).Count()); // the version and the one file
    }

    [Fact]
    public void ASiteIsStampedOnce()
    {
        var root = Site();
        Stamper.Run(root);
        Assert.Throws<InvalidOperationException>(() => Stamper.Run(root));
    }

    [Fact]
    public void DifferentFilesOfOneNameStopThePublish()
    {
        var root = Site();
        File.WriteAllText(Path.Combine(root, "worker/_framework/Core.aaaaaaaaaa.wasm"), "another core");
        Assert.Throws<InvalidOperationException>(() => Stamper.Run(root));
    }
}
