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
        Assert.Contains("serviceWorker.register('service-worker.js'", html); // relative: follows the rewritten base
        Assert.DoesNotContain("register('/", html);
    }

    [Fact]
    public void PublishedWorkerVersionsItsCacheAndDropsOldOnes()
    {
        var js = Read("wwwroot", "service-worker.published.js");
        Assert.Contains("self.assetsManifest.version", js);
        Assert.Contains("caches.delete", js);
        Assert.Contains("self.registration.scope", js); // no hard-coded base path
        Assert.DoesNotContain("const base = \"/\"", js);
    }

    [Fact]
    public void NewVersionIsLookedForAtOnceAndReusesUnchangedFiles()
    {
        var html = Read("wwwroot", "index.html");
        Assert.Contains("reg.update()", html);
        Assert.Contains("'visibilitychange', check", html);
        Assert.Contains("'updatefound', () => offer(reg.installing)", html); // before the download, not after it
        Assert.Contains("hashedResponses()", Read("wwwroot", "service-worker.published.js"));
    }

    [Fact]
    public void DevelopmentWorkerDoesNotCache()
    {
        Assert.DoesNotContain("caches", Read("wwwroot", "service-worker.js"));
    }
}
