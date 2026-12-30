namespace AxiomPlayground.Web.Services;

/// <summary>
/// The address of a file of the site: with its content hash once published (tools/Stamp), else the path itself.
/// The map comes from index.html when the page starts.
/// </summary>
public static class Address
{
    public static IReadOnlyDictionary<string, string> Versions { get; set; } = new Dictionary<string, string>();

    public static string Of(string path) => Versions.TryGetValue(path, out var hash) ? $"{path}?v={hash}" : path;
}
