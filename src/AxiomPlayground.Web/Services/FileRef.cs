namespace AxiomPlayground.Web.Services;

/// <summary>A file the user chose, dropped or pasted; the page's script holds it under the token.</summary>
public sealed record FileRef(string Token, string Name);
