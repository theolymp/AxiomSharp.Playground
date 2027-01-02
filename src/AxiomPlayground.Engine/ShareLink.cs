using System.Text;
using System.Text.Json;

namespace AxiomPlayground.Engine;

/// <summary>The part of the playground state that travels in a link.</summary>
/// <param name="Mode"><c>ask</c> (formula line) or <c>nb</c> (notebook).</param>
/// <param name="Query">The formula-line text.</param>
/// <param name="Cells">The notebook cell sources.</param>
/// <param name="Controls">Per cell, the positions of its controls by name; null at their start values.</param>
/// <param name="Texts">Per cell, the states of its number fields by name (see <see cref="PanelControl.State"/>).</param>
public sealed record ShareState(string Mode, string Query, IReadOnlyList<string> Cells,
    IReadOnlyList<IReadOnlyDictionary<string, double>?>? Controls = null,
    IReadOnlyList<IReadOnlyDictionary<string, string>?>? Texts = null);

/// <summary>Encodes a <see cref="ShareState"/> as a URL fragment (<c>#s=...</c>, base64url of compact JSON) and back.</summary>
public static class ShareLink
{
    private const string Prefix = "s=";

    public static string ToFragment(ShareState state)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(new Dto { M = state.Mode, Q = state.Query, C = [.. state.Cells], V = state.Controls?.ToList(), T = state.Texts?.ToList() },
            new JsonSerializerOptions { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull });
        return Prefix + Convert.ToBase64String(json).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    /// <summary>Reads a fragment (with or without the leading '#'); null if it is not a valid share fragment.</summary>
    public static ShareState? TryParse(string? fragment)
    {
        if (string.IsNullOrEmpty(fragment)) return null;
        fragment = fragment.TrimStart('#');
        if (!fragment.StartsWith(Prefix, StringComparison.Ordinal)) return null;
        try
        {
            string b64 = fragment[Prefix.Length..].Replace('-', '+').Replace('_', '/');
            b64 = b64.PadRight(b64.Length + (4 - b64.Length % 4) % 4, '=');
            var dto = JsonSerializer.Deserialize<Dto>(Encoding.UTF8.GetString(Convert.FromBase64String(b64)));
            if (dto is null) return null;
            return new ShareState(dto.M == "nb" ? "nb" : "ask", dto.Q ?? "", dto.C ?? [], dto.V, dto.T);
        }
        catch (Exception ex) when (ex is FormatException or JsonException or ArgumentException)
        {
            return null;
        }
    }

    private sealed class Dto
    {
        public string? M { get; set; }
        public string? Q { get; set; }
        public List<string>? C { get; set; }
        public List<IReadOnlyDictionary<string, double>?>? V { get; set; }
        public List<IReadOnlyDictionary<string, string>?>? T { get; set; }
    }
}
