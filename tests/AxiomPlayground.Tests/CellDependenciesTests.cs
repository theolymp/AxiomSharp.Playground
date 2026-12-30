using AxiomPlayground.Engine;
using Xunit;

namespace AxiomPlayground.Tests;

public class CellDependenciesTests
{
    private static int[] After(int changed, params string[] cells)
    {
        var names = CellDependencies.Analyze(cells);
        return [.. CellDependencies.Dependants(names, changed + 1, names[changed].Changes)];
    }

    [Fact]
    public void Users_of_a_name_and_their_users_follow() =>
        Assert.Equal([1, 3], After(0, "var a = 2;", "var b = a + 1;", "var c = 5;", "b * 2"));

    [Fact]
    public void A_cell_that_defines_the_name_anew_ends_it() =>
        Assert.Empty(After(0, "var a = 2;", "var a = 7;", "a + 1"));

    [Fact]
    public void A_redefinition_that_reads_the_name_carries_on() =>
        Assert.Equal([1, 2], After(0, "var a = 2;", "var a2 = a; var z = a2;", "z"));

    [Fact]
    public void Functions_and_lambdas_read_names()
    {
        Assert.Equal([1, 2], After(0, "var a = 2;", "double f(double t) => t * a;", "f(3)"));
        Assert.Equal([1], After(0, "var a = 2;", "Enumerable.Range(0, 3).Select(i => i * a)"));
    }

    [Fact]
    public void Changing_a_value_in_place_counts_as_a_change()
    {
        Assert.Equal([1, 2], After(0, "var list = new List<int>();", "list.Add(1);", "list.Count"));
        Assert.Equal([2], After(1, "var v = new double[3];", "v[0] = 1;", "v.Sum()"));
    }

    [Fact]
    public void A_call_for_a_value_changes_nothing() =>
        Assert.Empty(CellDependencies.Analyze(["var f = x * x;", "f.Differentiate(x)"])[1].Mutates);

    [Fact]
    public void Text_and_comments_are_no_use() =>
        Assert.Empty(After(0, "var a = 2;", "var s = \"a\"; // a\ns"));

    [Fact]
    public void A_file_cell_defines_its_name() =>
        Assert.Equal([1, 2], After(0, "#sound piano sample:piano", "Analyze(piano)", "audio.Duration"));

    [Fact]
    public void An_example_that_means_a_symbol_declares_it_again_below_a_knob_of_that_name()
    {
        var joined = CellDependencies.Join(["var z = 3;"], ["// a square\nvar f = z * z;", "f.Evaluate(z.Is(2))"]);
        Assert.Equal("// a square\nvar z = Expression.Variable(\"z\"); // the symbol again\nvar f = z * z;", joined[0]);
        Assert.Equal("f.Evaluate(z.Is(2))", joined[1]);
    }

    [Fact]
    public void An_example_joins_unchanged_without_a_clash()
    {
        string[] example = ["var z = 2;", "z + 1"];
        Assert.Same(example, CellDependencies.Join(["var z = 3;"], example)); // it brings a z of its own
        Assert.Same(example, CellDependencies.Join(["var a = 3;"], example));
        string[] symbol = ["z * z"];
        Assert.Same(symbol, CellDependencies.Join([], symbol));
    }
}
