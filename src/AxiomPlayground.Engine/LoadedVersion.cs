using System.Reflection;
using AxiomSharp.Core.NumberSystems;

namespace AxiomPlayground.Engine;

/// <summary>What the page says about itself, read from the assemblies that are loaded: an old copy in the browser's
/// cache shows its own, old number.</summary>
public static class LoadedVersion
{
    /// <summary>The version of the loaded AxiomSharp, without the build metadata after <c>+</c>.</summary>
    public static string AxiomSharp { get; } = typeof(Rational).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];

    /// <summary>The line in the footer; the date is the one <paramref name="playground"/> was built on, if it says.</summary>
    public static string Line(Assembly playground)
    {
        var built = playground.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == "BuildDate")?.Value;
        return built is null ? $"AxiomSharp {AxiomSharp}" : $"AxiomSharp {AxiomSharp} · playground built {built}";
    }
}
