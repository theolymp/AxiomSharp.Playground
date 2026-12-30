using Xunit;

namespace AxiomPlayground.Tests;

/// <summary>Source-level checks of the offline setup; the generated manifest is verified by tools/check-offline.sh after a publish.</summary>
public class OfflineTests
{
    private static string Web
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AxiomPlayground.slnx"))) dir = dir.Parent;
            return Path.Combine(dir?.FullName ?? throw new InvalidOperationException("repository root not found"), "src", "AxiomPlayground.Web");
        }
    }

    private static string Read(params string[] path) => File.ReadAllText(Path.Combine([Web, .. path]));

    [Fact]
    public void ProjectGeneratesTheManifestAndSwapsInThePublishedWorker()
    {
        var csproj = Read("AxiomPlayground.Web.csproj");
        Assert.Contains("<ServiceWorkerAssetsManifest>service-worker-assets.js</ServiceWorkerAssetsManifest>", csproj);
        Assert.Contains("PublishedContent=\"wwwroot/service-worker.published.js\"", csproj);
    }

    [Fact]
    public void IndexRegistersTheWorkerRelativeToTheBaseHref()
    {
        var html = Read("wwwroot", "index.html");
        Assert.Contains("<base href=\"/\" />", html); // the docs workflow rewrites exactly this string
        Assert.Contains("workers.register('service-worker.js'", html); // relative: follows the rewritten base
        Assert.DoesNotContain("register('/", html);
    }

    [Fact]
    public void PublishedWorkerKeepsOneStoreAndDeletesOnlyWhatNoOpenPageNeeds()
    {
        var js = Read("wwwroot", "service-worker.published.js");
        Assert.Contains("self.assetsManifest.version", js);
        Assert.Contains("caches.delete", js);
        Assert.Contains("self.registration.scope", js); // no hard-coded base path
        Assert.DoesNotContain("const base = \"/\"", js);
        Assert.Contains("const cacheName = 'axiom-playground';", js);
        Assert.Contains("openVersions()", js);
    }

    [Fact]
    public void IndexComesFromTheNetworkFirstAndHashedFilesFromTheCache()
    {
        var js = Read("wwwroot", "service-worker.published.js");
        Assert.Contains("fetch(indexUrl, { cache: 'no-cache' })", js);
        Assert.Contains("const indexWait = 2000;", js);
        Assert.Contains("if (cached) return cached;", js);
    }

    [Fact]
    public void NewVersionIsLookedForAtOnceAndNeverReloadsByItself()
    {
        var html = Read("wwwroot", "index.html");
        Assert.Contains("reg.update()", html);
        Assert.Contains("'visibilitychange', check", html);
        Assert.Contains("'updatefound', () => offer(reg.installing)", html); // before the download, not after it
        Assert.Contains("button.onclick = () => location.reload();", html);
        Assert.Equal(1, html.Split("location.reload").Length - 1);
    }

    [Fact]
    public void FilesAddressedByNameGoThroughTheVersionMap()
    {
        var html = Read("wwwroot", "index.html");
        Assert.Contains("window.axiomVersions = {};", html); // tools/Stamp fills exactly this
        Assert.Contains("axiomUrl(\"js/rack-worklet.js\")", Read("wwwroot", "js", "rack.js"));
        Assert.Contains("Address.Of($\"examples/{topic}.md\")", Read("Services", "ExampleBodies.cs"));
        var csproj = Read("AxiomPlayground.Web.csproj");
        Assert.Contains("Stamp.dll", csproj);
    }

    [Fact]
    public void DevelopmentWorkerDoesNotCache()
    {
        Assert.DoesNotContain("caches", Read("wwwroot", "service-worker.js"));
    }
}
