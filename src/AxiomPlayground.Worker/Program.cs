using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Text.Json;
using AxiomPlayground.Engine;

namespace AxiomPlayground.Worker;

/// <summary>
/// The engine of the playground, running in its own .NET runtime inside a dedicated Web Worker (see <c>worker.js</c>).
/// The page sends JSON requests (<see cref="WorkerRequest"/>) and gets JSON replies (<see cref="WorkerReply"/>); the
/// session with the live objects never leaves this worker. Stop terminates the worker.
/// </summary>
[SupportedOSPlatform("browser")]
public static partial class EngineHost
{
    private static readonly PlaygroundSession Session = CreateSession();

    // the hover cards show example code, so the worker carries the topic files
    private static PlaygroundSession CreateSession()
    {
        var assembly = typeof(EngineHost).Assembly;
        foreach (var name in assembly.GetManifestResourceNames().Where(n => n.EndsWith(".md", StringComparison.Ordinal)))
        {
            using var reader = new StreamReader(assembly.GetManifestResourceStream(name)!);
            Examples.Provide(reader.ReadToEnd());
        }
        return new();
    }

    // not run: the worker script starts the runtime with dotnet.create() and calls Handle
    public static void Main() { }

    [JSExport]
    public static Task<string> Handle(string requestJson) => PlaygroundProtocol.HandleAsync(Session, requestJson);

    /// <summary>One step of the warm-up (see <see cref="WarmUp"/>); false after the last one.</summary>
    [JSExport]
    public static bool Warm(int step) => WarmUp.Run(step);

    /// <summary>Gives a file cell its content; the reply is an <see cref="OpenedFile"/> as JSON.</summary>
    [JSExport]
    public static string OpenFile(string id, string name, byte[] bytes, bool decoded) =>
        JsonSerializer.Serialize(Session.OpenFile(id, name, bytes, decoded), PlaygroundProtocol.Json);

    [JSExport]
    public static void AddDocs(string json) => Session.AddDocs(json);
}
