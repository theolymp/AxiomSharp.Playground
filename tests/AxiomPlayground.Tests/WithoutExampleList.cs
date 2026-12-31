namespace AxiomPlayground.Tests;

/// <summary>The modules of the library that no example shows yet, in ordinal order.</summary>
internal static class WithoutExampleList
{
    public static readonly string[] Modules =
    [
        "Dynamics",
        // real-time control starts its own thread, which the browser does not offer
        "Realtime",
    ];
}
