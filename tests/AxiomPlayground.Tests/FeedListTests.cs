using System.Text.RegularExpressions;
using Xunit;

namespace AxiomPlayground.Tests;

/// <summary>
/// The workflow and the README pack the library into a local feed from a list of package names. A package that is referenced
/// but missing there builds on a machine with an older feed and fails everywhere else.
/// </summary>
public partial class FeedListTests
{
    [Theory]
    [InlineData(".github/workflows/ci.yml")]
    [InlineData("README.md")]
    public void EveryReferencedPackageIsPacked(string file)
    {
        string root = Root();
        var packed = PackLoop().Match(File.ReadAllText(Path.Combine(root, file))).Groups[1].Value.Split(' ');
        var referenced = Directory.EnumerateFiles(Path.Combine(root, "src"), "*.csproj", SearchOption.AllDirectories)
            .SelectMany(project => Reference().Matches(File.ReadAllText(project))).Select(m => m.Groups[1].Value).Distinct().ToArray();
        Assert.NotEmpty(referenced);
        Assert.Empty(referenced.Except(packed));
    }

    private static string Root()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "Directory.Packages.props")))
            folder = folder.Parent ?? throw new DirectoryNotFoundException("The root of the repository was not found.");
        return folder.FullName;
    }

    [GeneratedRegex("for p in ([^;]+); do")]
    private static partial Regex PackLoop();

    [GeneratedRegex("PackageReference Include=\"AxiomSharp\\.([^\"]+)\"")]
    private static partial Regex Reference();
}
