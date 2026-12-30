namespace AxiomPlayground.Engine;

/// <summary>
/// The address of a view of the catalogue, the part behind <c>#</c>:
/// <c>examples[/area[/topic[/example]]][?q=words&amp;kind=sound&amp;level=first]</c>.
/// </summary>
public sealed record ExampleRoute(
    string? Area = null, string? Topic = null, string? Example = null, string Query = "", string? Kind = null, ExampleLevel? Level = null)
{
    private const string Root = "examples";

    public bool Filtered => Query.Trim().Length > 0 || Kind is not null || Level is not null;

    public static ExampleRoute? Parse(string fragment)
    {
        var parts = fragment.TrimStart('#').Split('?', 2);
        var path = parts[0].Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (path.Length == 0 || path[0] != Root) return null;
        var route = new ExampleRoute(path.ElementAtOrDefault(1), path.ElementAtOrDefault(2), path.ElementAtOrDefault(3));
        foreach (var pair in parts.ElementAtOrDefault(1)?.Split('&') ?? [])
        {
            if (pair.Split('=', 2) is not [var key, var raw]) continue;
            var value = Uri.UnescapeDataString(raw);
            if (key == "q") route = route with { Query = value };
            else if (key == "kind" && ExampleIndex.KindNames.Contains(value)) route = route with { Kind = value };
            else if (key == "level" && Enum.TryParse<ExampleLevel>(value, ignoreCase: true, out var level)) route = route with { Level = level };
        }
        return route;
    }

    public string ToFragment()
    {
        var path = string.Join('/', new[] { Root, Area, Topic, Example }.TakeWhile(p => p is not null));
        var query = new List<string>();
        if (Query.Length > 0) query.Add("q=" + Uri.EscapeDataString(Query));
        if (Kind is not null) query.Add("kind=" + Kind);
        if (Level is { } level) query.Add("level=" + level.ToString().ToLowerInvariant());
        return "#" + path + (query.Count > 0 ? "?" + string.Join('&', query) : "");
    }

    /// <summary>The address of one example.</summary>
    public static ExampleRoute Of(Example e) => new(e.Topic.Split('/')[0], e.Topic.Split('/')[1], e.Slug);

    /// <summary>The example the address names, or null.</summary>
    public Example? Find() => Example is null ? null : Examples.All.FirstOrDefault(e => e.Topic == $"{Area}/{Topic}" && e.Slug == Example);

    /// <summary>True when the example lies below the area and topic of the address.</summary>
    public bool Contains(Example e) => Area is null || e.Topic == $"{Area}/{Topic}" || Topic is null && e.Topic.StartsWith(Area + "/", StringComparison.Ordinal);
}
