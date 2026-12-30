using AxiomPlayground.Engine;
using Xunit;

namespace AxiomPlayground.Tests;

public class CommandSearchTests
{
    private static readonly SearchEntry[] Entries =
    [
        new("Example", "a", "Taylor series", "Terms of the sine."),
        new("Example", "b", "Sine sweep", "A rising tone."),
        new("Action", "c", "Add a code cell", "An empty cell below.", "new"),
    ];

    private static string Keys(string query) => string.Concat(CommandSearch.Find(Entries, query).Select(e => e.Key));

    [Fact]
    public void Titles_come_before_descriptions() => Assert.Equal("ba", Keys("sine"));

    [Fact]
    public void Every_word_has_to_be_there() => Assert.Equal("a", Keys("sine terms"));

    [Fact]
    public void Extra_words_of_an_entry_are_found() => Assert.Equal("c", Keys("NEW"));

    [Fact]
    public void Without_a_query_all_are_listed_and_nothing_fits_nonsense()
    {
        Assert.Equal("abc", Keys(""));
        Assert.Empty(Keys("zzz"));
    }

    [Fact]
    public void The_library_entries_have_what_opening_them_needs() =>
        Assert.All(CommandSearch.Library, e => Assert.False(string.IsNullOrWhiteSpace(e.Key) || string.IsNullOrWhiteSpace(e.Title)));
}
