using System.Collections;
using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using AxiomSharp.Audio;
using AxiomSharp.Core.NumberSystems;

namespace AxiomPlayground.Engine;

/// <summary>
/// A notebook cell that holds a file instead of code. Its source is one line, <c>#sound name sample:key</c>,
/// <c>#sound name file:take.wav</c> or <c>#data name file:table.csv</c>, so that order, replay and share links treat it
/// like any other cell. The cells below see the content as <paramref name="Name"/> and as <c>audio</c> (or <c>wav</c>)
/// for a sound, <c>data</c> for a table: the nearest file cell above wins.
/// </summary>
/// <param name="IsData">A table instead of a sound.</param>
/// <param name="Name">The variable of the cell.</param>
/// <param name="IsSample">One of the supplied <see cref="SampleSound"/>s instead of a file of the user.</param>
/// <param name="From">The key of the sample, or the name of the file.</param>
public sealed record FileCell(bool IsData, string Name, bool IsSample, string From)
{
    public static FileCell? Parse(string source)
    {
        var m = Regex.Match(source ?? "", @"\A#(sound|data) (\S+) (sample|file):([^\r\n]+)\s*\z");
        return m.Success && IsValidName(m.Groups[2].Value)
            ? new FileCell(m.Groups[1].Value == "data", m.Groups[2].Value, m.Groups[3].Value == "sample", m.Groups[4].Value.Trim())
            : null;
    }

    public override string ToString() => $"#{(IsData ? "data" : "sound")} {Name} {(IsSample ? "sample" : "file")}:{From}";

    private static readonly HashSet<string> Keywords = [.. ("abstract as base bool break byte case catch char checked class const continue decimal default delegate do double else enum event " +
        "explicit extern false finally fixed float for foreach goto if implicit in int interface internal is lock long namespace new null object operator out override " +
        "params private protected public readonly ref return sbyte sealed short sizeof stackalloc static string struct switch this throw true try typeof uint ulong " +
        "unchecked unsafe ushort using virtual void volatile while var await").Split(' ')];

    /// <summary>Whether a text can be the name of a C# variable.</summary>
    public static bool IsValidName(string name) => Regex.IsMatch(name, @"\A[\p{L}_][\p{L}\p{Nd}_]{0,39}\z") && !Keywords.Contains(name);

    /// <summary>A variable name made from the name of a file, not one of <paramref name="taken"/>.</summary>
    public static string NameFor(string fileName, IReadOnlyCollection<string> taken)
    {
        var name = Regex.Replace(Path.GetFileNameWithoutExtension(fileName), @"[^\p{L}\p{Nd}_]+", "_").Trim('_');
        if (name.Length > 30) name = name[..30];
        if (name.Length == 0 || char.IsDigit(name[0])) name = "file" + (name.Length == 0 ? "" : "_" + name);
        if (!IsValidName(name)) name += "_file";
        var free = name;
        for (int i = 2; taken.Contains(free); i++) free = name + i.ToString(CultureInfo.InvariantCulture);
        return free;
    }
}

/// <summary>One column of an opened table: exact numbers, <see cref="Doubles"/> for plots.</summary>
public sealed class Series(string name, Rational[] values) : IReadOnlyList<Rational>
{
    public string Name { get; } = name;
    public Rational this[int row] => values[row];
    public int Count => values.Length;
    public double[] Doubles => [.. values.Select(v => v.ToDouble())];
    public IEnumerator<Rational> GetEnumerator() => ((IEnumerable<Rational>)values).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => values.GetEnumerator();
    public override string ToString() => $"{Name}: {Count} numbers";
}

/// <summary>
/// The numbers of an opened CSV or text file, column by column: <c>data["speed"]</c> or <c>data[0]</c>. The numbers are
/// read exactly, so 0.1 is one tenth.
/// </summary>
public sealed class Dataset(IReadOnlyList<Series> columns)
{
    /// <summary>An opened table may be this large.</summary>
    public const int MaxBytes = 2 * 1024 * 1024, MaxRows = 100_000, MaxColumns = 100;

    public IReadOnlyList<Series> Columns { get; } = columns;
    public int Rows => Columns[0].Count;

    public Series this[int column] => column >= 0 && column < Columns.Count ? Columns[column]
        : throw new PlainMessageException($"There is no column {column}: the table has {Columns.Count}, counted from 0.");

    public Series this[string name] => Columns.FirstOrDefault(c => c.Name == name)
        ?? Columns.FirstOrDefault(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
        ?? throw new PlainMessageException($"There is no column \"{name}\"; the columns are {string.Join(", ", Columns.Select(c => c.Name))}.");

    public override string ToString() => $"{Rows} rows of {string.Join(", ", Columns.Select(c => c.Name))}";

    private const string Number = @"[+-]?(\d+(\.\d*)?|\.\d+)([eE][+-]?\d{1,3})?";

    /// <summary>
    /// Reads a table: the separator (semicolon, tab, comma or blanks) is recognised, a first line that is not made of
    /// numbers names the columns, and with another separator than the comma a decimal comma is understood.
    /// </summary>
    public static Dataset Parse(string text)
    {
        var lines = text.TrimStart('\uFEFF').Split('\n').Select((l, i) => (Text: l.Trim(), Line: i + 1))
            .Where(l => l.Text.Length > 0 && l.Text[0] != '#').ToList();
        if (lines.Count == 0) throw new PlainMessageException("The file holds no numbers.");
        if (lines.Count > MaxRows + 1) throw new PlainMessageException($"The table has more than {MaxRows} rows.");

        // the separator is the one of the last line: a data line, not the names
        var probe = lines[^1].Text;
        char? separator = probe.Contains(';') ? ';' : probe.Contains('\t') ? '\t'
            : Regex.IsMatch(probe, @"\s") && !Regex.IsMatch(probe, @",\s") ? ' '
            : probe.Contains(',') ? ',' : null;
        // one column of numbers with a decimal comma: a single comma on every line, and no comma in the names
        if (separator == ',' && !lines[0].Text.Contains(',') && lines.Count > 1
            && lines.Skip(1).All(l => Regex.IsMatch(l.Text, @"\A[+-]?\d+,\d+\z"))) separator = null;
        bool decimalComma = separator != ',';

        string[] Fields(string line) => separator switch
        {
            null => [line],
            ' ' => Regex.Split(line, @"\s+"),
            { } s => [.. line.Split(s).Select(f => f.Trim().Trim('"'))],
        };
        bool TryNumber(string field, out Rational value)
        {
            if (decimalComma) field = field.Replace(',', '.');
            value = default;
            var m = Regex.Match(field, @"\A" + Number + @"\z");
            if (!m.Success || field.Length > 100) return false;
            // exactly: the digits without the point, over a power of ten
            var parts = m.Value.Split('e', 'E');
            int point = parts[0].IndexOf('.');
            int scale = (parts.Length > 1 ? int.Parse(parts[1], CultureInfo.InvariantCulture) : 0) - (point < 0 ? 0 : parts[0].Length - point - 1);
            var digits = BigInteger.Parse(parts[0].Replace(".", ""), CultureInfo.InvariantCulture);
            value = scale < 0 ? new Rational(digits, BigInteger.Pow(10, -scale)) : new Rational(digits * BigInteger.Pow(10, scale), 1);
            return true;
        }

        var first = Fields(lines[0].Text);
        bool named = !first.All(f => TryNumber(f, out _));
        var names = named ? first.Select((f, i) => f.Length > 0 ? f : $"column{i}").ToArray() : [.. first.Select((_, i) => $"column{i}")];
        if (names.Length > MaxColumns) throw new PlainMessageException($"The table has more than {MaxColumns} columns.");
        var values = names.Select(_ => new List<Rational>()).ToArray();
        var wrong = new List<string>();
        foreach (var (line, number) in named ? lines.Skip(1) : lines)
        {
            var fields = Fields(line);
            var row = new Rational[names.Length];
            if (fields.Length != names.Length) wrong.Add($"line {number} has {fields.Length} fields instead of {names.Length}");
            else if (Enumerable.Range(0, names.Length).FirstOrDefault(i => !TryNumber(fields[i], out row[i]), -1) is var bad and >= 0)
                wrong.Add($"line {number}: \"{(fields[bad].Length > 20 ? fields[bad][..20] + "..." : fields[bad])}\" is not a number");
            else
                for (int i = 0; i < names.Length; i++) values[i].Add(row[i]);
            if (wrong.Count == 5) break;
        }
        if (wrong.Count > 0) throw new PlainMessageException("Lines that cannot be read: " + string.Join("; ", wrong) + ".");
        if (values[0].Count == 0) throw new PlainMessageException("The file holds names but no numbers.");
        return new Dataset([.. names.Select((n, i) => new Series(n, [.. values[i]]))]);
    }
}

/// <summary>What the page is told about an opened file; <see cref="Error"/> is set when there is none.</summary>
public sealed record OpenedFile(string? Error);

/// <summary>Reads the files of file cells.</summary>
public static class Files
{
    /// <summary>A sound (WAV or AIFF) or a table, told by the first bytes and the name; the content is null on an error.</summary>
    public static (object? Content, bool Cut, string? Error) Read(string fileName, byte[] bytes)
    {
        try
        {
            if (Regex.IsMatch(fileName, @"\.(csv|txt|tsv|dat)\z", RegexOptions.IgnoreCase))
            {
                if (bytes.Length > Dataset.MaxBytes) return (null, false, "The table is larger than 2 MB.");
                return (Dataset.Parse(System.Text.Encoding.UTF8.GetString(bytes)), false, null);
            }
            if (bytes.Length > Sound.MaxFileBytes) return (null, false, "The file is larger than 20 MB.");
            var audio = bytes.AsSpan().StartsWith("FORM"u8) ? Aiff(bytes) : Wav.Read<double>(bytes.AsSpan());
            if (audio.Frames == 0) return (null, false, "The file holds no samples.");
            var keep = audio.SampleRate * Sound.KeptSeconds;
            bool cut = audio.Frames > keep;
            if (cut) audio = audio.Slice(0, (int)keep.ToDouble());
            return (audio, cut, null);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return (null, false, NotebookRunner.Message(ex));
        }
    }

    private static AudioBuffer<double> Aiff(byte[] bytes)
    {
        using var reader = AiffReader.Open(new MemoryStream(bytes));
        int channels = reader.Layout.Count;
        var samples = new List<double>();
        var block = new double[4096 * channels];
        // no more than what is kept, and one frame to know that there was more
        var limit = (reader.SampleRate.ToDouble() * Sound.KeptSeconds + 1) * channels;
        for (int frames; samples.Count < limit && (frames = reader.Read(block.AsSpan())) > 0;)
            samples.AddRange(block.AsSpan(0, frames * channels));
        return AudioBuffer<double>.FromInterleaved(reader.SampleRate, reader.Layout, samples.ToArray());
    }
}
