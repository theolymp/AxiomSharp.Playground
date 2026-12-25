using AxiomPlayground.Engine;

if (args.Length != 1)
{
    Console.Error.WriteLine("usage: DocPack <output directory>");
    return 1;
}

var files = DocBuilder.Write(AppContext.BaseDirectory, args[0]);
if (files.Count == 0)
{
    Console.Error.WriteLine("DocPack: no XML documentation files found beside the tool.");
    return 1;
}

// the worker reads this list, then the files
File.WriteAllText(Path.Combine(args[0], "index.json"), System.Text.Json.JsonSerializer.Serialize(files));
return 0;
