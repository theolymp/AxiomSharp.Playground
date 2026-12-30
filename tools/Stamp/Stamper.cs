using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AxiomPlayground.Stamp;

/// <summary>
/// Gives every file of the published playground an address that changes with its content, so a browser may keep each
/// one for ever: only index.html, service-worker.js and the asset list it imports keep their names. Files are addressed
/// as <c>name?v=hash</c>; the two dotnet.js carry the hash in their names, because the .NET loader hands a query of
/// its own address on to the other modules. The engine worker shares the _framework folder of the page.
/// </summary>
public static partial class Stamper
{
    /// <summary>The first ten hexadecimal digits of the SHA-256 of <paramref name="content"/>.</summary>
    public static string Hash(byte[] content) => Convert.ToHexStringLower(SHA256.HashData(content))[..10];

    [GeneratedRegex(@"url\(\s*([""']?)([^""')?#]+)\1\s*\)")]
    private static partial Regex CssUrl();

    [GeneratedRegex(@"\b(src|href)=""([^""#?:]+)""")]
    private static partial Regex Reference();

    [GeneratedRegex(@"^dotnet(\.engine)?\.[0-9a-f]{10}\.js$")]
    private static partial Regex StampedRuntime();

    [GeneratedRegex(@"/\* Manifest version: [^*]*\*/")]
    private static partial Regex VersionComment();

    /// <summary>Rewrites the published wwwroot folder <paramref name="root"/> in place and returns the version.</summary>
    public static string Run(string root)
    {
        string At(string path) => Path.Combine(root, path);
        string Read(string path) => File.ReadAllText(At(path));
        void Remove(string path)
        {
            foreach (var file in new[] { path, path + ".br", path + ".gz" }) File.Delete(At(file));
        }
        void Write(string path, string text)
        {
            Remove(path); // the compressed copies would still hold the old text
            File.WriteAllText(At(path), text);
        }
        void Replace(string path, string old, string now)
        {
            var text = Read(path);
            if (!text.Contains(old, StringComparison.Ordinal)) throw new InvalidOperationException($"{path} has no {old}");
            Write(path, text.Replace(old, now, StringComparison.Ordinal));
        }
        string HashOf(string path) => Hash(File.ReadAllBytes(At(path)));
        IEnumerable<string> Files(string folder) => Directory.EnumerateFiles(At(folder), "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(root, file).Replace('\\', '/'))
            .Where(file => !file.EndsWith(".br", StringComparison.Ordinal) && !file.EndsWith(".gz", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal).ToList();

        if (Read("index.html").Contains("<meta name=\"axiom-version\"", StringComparison.Ordinal))
            throw new InvalidOperationException($"{root} is stamped already");

        // the engine worker's runtime moves next to the page's: a file with the same name is the same file
        foreach (var path in Files("worker/_framework"))
        {
            var name = path["worker/_framework/".Length..];
            if (name == "dotnet.js") continue;
            var shared = "_framework/" + name;
            if (!File.Exists(At(shared))) File.Move(At(path), At(shared));
            else if (HashOf(path) != HashOf(shared)) throw new InvalidOperationException($"page and engine differ in {name}");
        }
        foreach (var old in Directory.EnumerateFiles(At("_framework"), "dotnet*.js*")
            .Where(file => StampedRuntime().IsMatch(Path.GetFileName(file).Replace(".br", "").Replace(".gz", ""))).ToList()) File.Delete(old);
        string Named(string from, string prefix)
        {
            var name = $"_framework/{prefix}.{HashOf(from)}.js";
            File.Move(At(from), At(name), overwrite: true);
            Remove(from);
            return name;
        }
        var engine = Named("worker/_framework/dotnet.js", "dotnet.engine");
        var runtime = Named("_framework/dotnet.js", "dotnet");
        Directory.Delete(At("worker/_framework"), recursive: true);

        // the documentation files are listed in docs/index.json, and the list is named by worker.js
        var docs = JsonSerializer.Deserialize<string[]>(Read("worker/docs/index.json"))!;
        Write("worker/docs/index.json", JsonSerializer.Serialize(docs.Select(name => $"{name}?v={HashOf("worker/docs/" + name)}")));
        Replace("worker/worker.js", "'./_framework/dotnet.js'", $"'../{engine}'");
        Replace("worker/worker.js", "read('index.json')", $"read('index.json?v={HashOf("worker/docs/index.json")}')");

        // style sheets name their fonts, so they are rewritten before their own hash is taken
        foreach (var sheet in Files("").Where(f => f.EndsWith(".css", StringComparison.Ordinal)))
        {
            var folder = Path.GetDirectoryName(At(sheet))!;
            Write(sheet, CssUrl().Replace(Read(sheet), match =>
            {
                var target = Path.Combine(folder, match.Groups[2].Value);
                return File.Exists(target) ? $"url(\"{match.Groups[2].Value}?v={Hash(File.ReadAllBytes(target))}\")" : match.Value;
            }));
        }

        // one map for everything that is addressed by name
        var versions = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var path in Files(""))
        {
            if (path.StartsWith("_framework/", StringComparison.Ordinal) && path != "_framework/blazor.webassembly.js") continue;
            if (path is "index.html" or "service-worker.js" or "service-worker-assets.js" || path.EndsWith("LICENSE", StringComparison.Ordinal)) continue;
            versions[path] = HashOf(path);
        }

        var html = Reference().Replace(Read("index.html"), match =>
            versions.TryGetValue(match.Groups[2].Value, out var hash) ? $"{match.Groups[1].Value}=\"{match.Groups[2].Value}?v={hash}\"" : match.Value);
        html = Insert(html, "<script type=\"importmap\"></script>",
            $"<script type=\"importmap\">{{\"imports\":{{\"./_framework/dotnet.js\":\"./{runtime}\"}}}}</script>");
        html = Insert(html, "window.axiomVersions = {};", $"window.axiomVersions = {JsonSerializer.Serialize(versions)};");

        // what the service worker keeps: every address the page can ask for
        var assets = Files("_framework").Where(path => path != "_framework/blazor.webassembly.js")
            .Concat(versions.Select(pair => $"{pair.Key}?v={pair.Value}")).Order(StringComparer.Ordinal).ToList();
        // the publish puts its own version comment at the top of the worker
        var worker = VersionComment().Replace(Read("service-worker.js"), "").Trim();
        var version = Hash(Encoding.UTF8.GetBytes(html + string.Join('\n', assets) + worker));
        Write("index.html", Insert(html, "<meta name=\"engine-worker\"", $"<meta name=\"axiom-version\" content=\"{version}\" />\n    <meta name=\"engine-worker\""));
        Write("service-worker-assets.js", "self.assetsManifest = " + JsonSerializer.Serialize(
            new { version, assets = assets.Select(url => new { url }) }, new JsonSerializerOptions { WriteIndented = true }) + ";\n");
        Write("service-worker.js", $"/* Manifest version: {version} */\n{worker}\n");
        return version;

        static string Insert(string text, string old, string now) => text.Contains(old, StringComparison.Ordinal)
            ? text.Replace(old, now, StringComparison.Ordinal)
            : throw new InvalidOperationException($"index.html has no {old}");
    }
}
