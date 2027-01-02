# Genes and sequences
Crosses, chance in small populations and comparing sequences of letters.

## Cross two plants
Two genes, each parent with none, one or two dominant copies: the shares of the offspring, exactly.
level: first
kinds: interactive plot
tags: Mendel, cross, genotype, phenotype, probability
library: Biology.Gene, Biology.GenePair, Biology.Parent, Biology.Cross, Biology.Allele
expect: panel "mother shape, mother colour, father shape, father colour"

```csharp
var motherShape = Knob("mother shape", 0, 2, 1);
var motherColour = Knob("mother colour", 0, 2, 1);
var fatherShape = Knob("father shape", 0, 2, 1);
var fatherColour = Knob("father colour", 0, 2, 1);
var shape = Gene.Simple("shape", "R", "r");
var colour = Gene.Simple("colour", "Y", "y");
GenePair Pair(Gene gene, long dominant)
    => GenePair.Of(dominant > 0 ? gene.Dominant : gene.Recessive, dominant > 1 ? gene.Dominant : gene.Recessive);
Live([motherShape, motherColour, fatherShape, fatherColour], v =>
{
    var mother = Parent.Of(Pair(shape, v.Whole(motherShape)), Pair(colour, v.Whole(motherColour)));
    var father = Parent.Of(Pair(shape, v.Whole(fatherShape)), Pair(colour, v.Whole(fatherColour)));
    var cross = Cross.Of(mother, father);
    var rows = cross.Phenotypes.Select(p => (Looks: $"{p.Key}", Share: p.Value)).OrderByDescending(p => p.Share.EvaluateDouble()).ThenBy(p => p.Looks, StringComparer.Ordinal).ToArray();
    foreach (var (looks, share) in rows)
        Console.WriteLine($"looks {looks}: {share}");
    Console.WriteLine($"{cross.Genotypes.Count} different genotypes");
    return StemPlot("shares of the looks, most frequent first",
        [.. rows.Select((row, i) => (row.Looks, new[] { ((double)i + 1, row.Share.EvaluateDouble()) }))]);
})
```

## Genes on the same chromosome
Linked genes travel together unless recombination parts them; half is as good as unlinked.
level: further
kinds: interactive plot
tags: linkage, recombination, test cross, genetics
library: Biology.Gene, Biology.GenePair, Biology.Parent, Biology.Cross, Biology.Allele, Core.Expressions.Expression, Core.NumberSystems.Rational
expect: panel "recombination"

```csharp
var percent = Knob("recombination", 0, 50, 10, unit: "%");
var shape = Gene.Simple("shape", "A", "a");
var colour = Gene.Simple("colour", "B", "b");
var tester = Parent.Of(GenePair.Of(shape.Recessive, shape.Recessive), GenePair.Of(colour.Recessive, colour.Recessive));
Live(percent, v =>
{
    var r = Expression.Constant((Rational)v.Whole(percent) / 100);
    var parent = Parent.Linked((shape.Dominant, colour.Dominant), (shape.Recessive, colour.Recessive), r);
    var cross = Cross.Of(parent, tester);
    var rows = cross.Phenotypes.Select(p => (Looks: $"{p.Key}", Share: p.Value)).OrderBy(p => p.Looks, StringComparer.Ordinal).ToArray();
    foreach (var (looks, share) in rows)
        Console.WriteLine($"{looks}: {share}");
    var both = Cross.Of(parent, parent).Phenotype(GenePair.Of(shape.Recessive, shape.Recessive), GenePair.Of(colour.Recessive, colour.Recessive));
    Console.WriteLine($"crossed with itself, both recessive: {both}");
    var shares = Enumerable.Range(0, 51).Select(i =>
    {
        var other = Parent.Linked((shape.Dominant, colour.Dominant), (shape.Recessive, colour.Recessive), Expression.Constant((Rational)i / 100));
        var offspring = Cross.Of(other, tester);
        return (Percent: (double)i,
            Parental: offspring.Phenotype(GenePair.Of(shape.Recessive, shape.Recessive), GenePair.Of(colour.Recessive, colour.Recessive)).EvaluateDouble(),
            New: offspring.Phenotype(GenePair.Of(shape.Dominant, shape.Recessive), GenePair.Of(colour.Recessive, colour.Recessive)).EvaluateDouble());
    }).ToArray();
    return ScatterPlot("shares of offspring over the recombination in percent",
        ("like a parent", shares.Select(s => (s.Percent, s.Parental)).ToArray()), ("recombined", shares.Select(s => (s.Percent, s.New)).ToArray()));
})
```

## Will one mutant take over?
In a small population chance decides; a fitter newcomer only shifts the odds.
level: further
kinds: interactive plot
tags: Moran model, genetic drift, fixation probability, selection
library: Biology.Moran, Core.NumberSystems.Rational, Core.Expressions.Expression
expect: panel "population, fitness"

```csharp
var size = Knob("population", 4, 40, 10);
var fitness = Knob("fitness", 50, 200, 120, unit: "%", step: 10);
Live([size, fitness], v =>
{
    int n = (int)v.Whole(size);
    var model = new Moran(n, (Rational)v.Whole(fitness) / 100);
    var chance = model.FixationProbability();
    Console.WriteLine($"one mutant takes over with probability {chance.EvaluateDouble():0.0000}; a neutral one with 1/{n}");
    Console.WriteLine($"steps until one kind is left: {model.ExpectedAbsorptionTime().EvaluateDouble():0.0} on average");
    var neutral = new Moran(n);
    return ScatterPlot("chance of takeover over the number of mutants",
        ("this fitness", Enumerable.Range(1, n - 1).Select(k => ((double)k, model.FixationProbability(k).EvaluateDouble())).ToArray()),
        ("neutral", Enumerable.Range(1, n - 1).Select(k => ((double)k, neutral.FixationProbability(k).EvaluateDouble())).ToArray()));
})
```

## Line up two sequences
Scores for matches, mismatches and gaps decide which alignment wins, and how many tie.
level: further
kinds: interactive plot
tags: alignment, DNA, gaps, score, local
library: Biology.Alignment, Biology.AlignmentResult-1, Biology.PairwiseAlignment-1, Biology.Scoring, Biology.AlignmentKind, Biology.Dna, Biology.DnaBase
expect: panel "match, mismatch, gap, kind"

```csharp
var match = Knob("match", 1, 3, 1);
var mismatch = Knob("mismatch", -3, 0, -1);
var gap = Knob("gap", -4, -1, -1);
var kind = Choice("kind", Enum.GetNames<AlignmentKind>());
var first = Dna.Parse("GATTACAGATT");
var second = Dna.Parse("GCATGCTAGT");
Live([match, mismatch, gap, kind], v =>
{
    var scoring = Scoring.Simple(v.Whole(match), v.Whole(mismatch), v.Whole(gap));
    var result = Alignment.Align(first, second, scoring, Enum.Parse<AlignmentKind>(v.Option(kind)));
    Console.WriteLine($"score {result.Score}, {result.Count} best alignments");
    foreach (var alignment in result.All.Take(3))
        Console.WriteLine($"\n{alignment}");
    // the way of each best alignment through the table: across for a letter of the first, up for one of the second
    (double X, double Y)[] Way(PairwiseAlignment<DnaBase> alignment)
    {
        double x = alignment.FirstStart, y = alignment.SecondStart;
        return [(x, y), .. alignment.Columns.Select(c => (x += c.First is null ? 0 : 1, y += c.Second is null ? 0 : 1))];
    }
    return ScatterPlot("ways of the best alignments through the table",
        [.. result.All.Take(3).Select((a, i) => ($"way {i + 1}", Way(a)))]);
})
```

## One letter changes a protein
Change a single base and read the message again: nothing, another amino acid or an early stop.
level: first
kinds: interactive plot
tags: DNA, RNA, protein, mutation, genetic code
library: Biology.Dna, Biology.Rna, Biology.Protein, Biology.DnaBase, Biology.GeneticCode
expect: panel "position, new base"

```csharp
var place = Slider("position", 1, 24, 5);
var letter = Choice("new base", Enum.GetNames<DnaBase>());
var dna = Dna.Parse("ATGGCCATTGTAATGGGCCGCTGA");
Live([place, letter], v =>
{
    var at = (int)v.Whole(place) - 1;
    var changed = new Dna(dna.Select((b, i) => i == at ? Enum.Parse<DnaBase>(v.Option(letter)) : b));
    Console.WriteLine($"before: {dna.Transcribe().Translate()}");
    Console.WriteLine($"after:  {changed.Transcribe().Translate()}");

    // codon by codon: the old message above, the new one below, read by a moving frame
    var shapes = new List<SceneShape>();
    var messages = new[] { dna.Transcribe(), changed.Transcribe() };
    for (var row = 0; row < 2; row++)
    {
        var m = messages[row];
        for (var i = 0; i < 8; i++)
        {
            var acid = GeneticCode.Translate(m[3 * i], m[3 * i + 1], m[3 * i + 2]);
            var differs = row == 1 && i == at / 3;
            shapes.Add(Note((i, 1.6 - 1.6 * row), $"{m[3 * i]}{m[3 * i + 1]}{m[3 * i + 2]}", differs ? Ink.Orange : Ink.Plain));
            shapes.Add(Note((i, 1.1 - 1.6 * row), $"{acid}", differs ? Ink.Orange : Ink.Blue));
        }
    }
    return Animate(8, t =>
    {
        var x = Math.Min(7, Math.Floor(t));
        return [.. shapes, Path([(x - 0.45, -0.8), (x + 0.45, -0.8), (x + 0.45, 1.95), (x - 0.45, 1.95), (x - 0.45, -0.8)], Ink.Green)];
    }, title: "the ribosome reads three letters at a time", framesPerSecond: 4);
})
```

## What a family tells about a child
A sick sibling makes it likely that a healthy child still carries the allele.
level: further
kinds: interactive plot
tags: pedigree, carrier, conditional probability, recessive
library: Biology.Pedigree, Biology.PedigreeAnalysis, Biology.Gene, Biology.GenePair, Biology.Linkage
expect: panel "carriers in the population, the sibling, parents"

```csharp
var common = Knob("carriers in the population", 1, 50, 2, unit: "%", step: 1);   // the frequency of the allele
var sibling = Choice("the sibling", "sick", "healthy", "not examined");
var parents = Choice("parents", "both healthy", "mother sick");

Live([common, sibling, parents], v =>
{
    var gene = Gene.Simple("trait", "A", "a");
    var (a, b) = (gene.Dominant, gene.Recessive);
    var family = new Pedigree();
    var mother = family.Add("mother");
    var father = family.Add("father");
    var other = family.Add("sibling", mother, father);
    var child = family.Add("child", mother, father);
    var sick = GenePair.Of(b, b).Trait;
    var healthy = GenePair.Of(a, a).Trait;
    var motherIsSick = v.Option(parents) == "mother sick";

    var analysis = new PedigreeAnalysis(Linkage.Autosomal, (a, 1 - v.Exact(common)), (b, v.Exact(common)))
        .Observe(mother, motherIsSick ? sick : healthy).Observe(father, healthy).Observe(child, healthy);
    if (v.Option(sibling) != "not examined") analysis = analysis.Observe(other, v.Option(sibling) == "sick" ? sick : healthy);

    SceneShape[] Man(double x, double y, Ink ink) =>
        [Path([(x - 14, y - 14), (x + 14, y - 14), (x + 14, y + 14), (x - 14, y + 14), (x - 14, y - 14)], ink)];
    SceneShape Woman(double x, double y, bool ill, bool pale) => ill ? Mass((x, y), 14, Ink.Orange)
        : Path([.. Enumerable.Range(0, 37).Select(i => (ScenePoint)(x + 14 * Math.Cos(i * Math.PI / 18), y + 14 * Math.Sin(i * Math.PI / 18)))], Ink.Blue, pale: pale);
    var risk = analysis.Probability(child, GenePair.Of(a, b));
    Console.WriteLine($"the healthy child carries the allele with probability {risk}");
    return Scene(
    [
        Rod((-46, 80), (46, 80)), Rod((0, 80), (0, 45)), Rod((-50, 45), (50, 45)), Rod((-50, 45), (-50, 14)), Rod((50, 45), (50, 14)),
        Woman(-60, 80, motherIsSick, false), .. Man(60, 80, Ink.Blue),
        Woman(-50, 0, v.Option(sibling) == "sick", v.Option(sibling) == "not examined"), .. Man(50, 0, Ink.Violet),
        Note((0, -52), "filled orange: sick", Ink.Orange),
        Note((-60, 105), "mother"), Note((60, 105), "father"), Note((-55, -28), $"sibling: {v.Option(sibling)}"),
        Note((55, -28), $"child: {100 * risk.ToDouble():F1} % carrier", Ink.Violet),
    ], title: "a family of four");
})
```
