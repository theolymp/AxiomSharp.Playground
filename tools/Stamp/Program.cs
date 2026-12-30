using AxiomPlayground.Stamp;

if (args is not [var root]) throw new ArgumentException("usage: Stamp <wwwroot of the published playground>");
Console.WriteLine($"stamped, version {Stamper.Run(root)}");
