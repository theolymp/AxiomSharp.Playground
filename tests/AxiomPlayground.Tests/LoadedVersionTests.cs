using System.Reflection;
using AxiomPlayground.Engine;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomPlayground.Tests;

public class LoadedVersionTests
{
    [Fact]
    public void TheFooterNamesTheAssemblyThatIsLoaded()
    {
        var loaded = typeof(Rational).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;
        var version = loaded.Split('+')[0];
        Assert.Equal(version, LoadedVersion.AxiomSharp);
        // this test assembly carries no build date, so the line is the version alone
        Assert.Equal($"AxiomSharp {version}", LoadedVersion.Line(typeof(LoadedVersionTests).Assembly));
    }
}
