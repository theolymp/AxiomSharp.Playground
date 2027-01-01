# Family trees
Which species are close, rebuilt from how much they differ.

## A family tree from distances
The two closest groups join first, and the branch points are as high as half their distance; made-up numbers.
level: first
kinds: interactive plot
tags: UPGMA, phylogeny, tree, Newick, distance
library: Biology.DistanceMatrix, Biology.Taxon, Biology.DescentTree, Biology.DescentEdge, Core.NumberSystems.Rational
expect: panel "human to chimp, to gorilla, to orang"

```csharp
var near = Knob("human to chimp", 1, 6, 2, step: 1);
var middle = Knob("to gorilla", 6, 9, 6, step: 1);
var far = Knob("to orang", 10, 16, 10, step: 2);
var human = Taxon.New();
var chimp = Taxon.New();
var gorilla = Taxon.New();
var orang = Taxon.New();

Live([near, middle, far], v =>
{
    var (a, b, c) = (v.Whole(near), v.Whole(middle), v.Whole(far));
    var distances = new DistanceMatrix((human, chimp, a), (human, gorilla, b), (chimp, gorilla, b),
        (human, orang, c), (chimp, orang, c), (gorilla, orang, c));
    var tree = distances.Upgma().Tree;
    Console.WriteLine(tree.ToNewick());
    Console.WriteLine($"one clock fits all: {distances.IsUltrametric}");
    Console.WriteLine($"along the tree, human to gorilla: {tree.Distance(human, gorilla)}");

    // the root on the left, the living species on the right
    var shapes = new List<SceneShape>();
    var row = 0;
    (double Depth, double Row) Draw(DescentTree node, double depth)
    {
        if (node.Taxon is { } species)
        {
            var at = 2.0 * row++;
            shapes.Add(Note((depth + 1.4, at - 0.25), species.Name));
            shapes.Add(Note((depth + 2.6, at - 0.25), " "));       // room for the name
            return (depth, at);
        }
        var ends = node.Children.Select(edge => Draw(edge.Child, depth + edge.Length!.Value.ToDouble())).ToArray();
        var here = ends.Average(end => end.Row);
        shapes.Add(Path([(depth, ends[0].Row), (depth, ends[^1].Row)], Ink.Blue));
        foreach (var end in ends)
            shapes.Add(Path([(depth, end.Row), (end.Depth, end.Row)], Ink.Blue));
        return (depth, here);
    }
    var root = Draw(tree, 0);
    shapes.Add(Mass((root.Depth, root.Row), 0.15, Ink.Orange));
    return Animate(1, _ => [.. shapes], title: "branch lengths show how long ago", framesPerSecond: 1);
})
```
