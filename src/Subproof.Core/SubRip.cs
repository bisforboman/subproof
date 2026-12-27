using System.Globalization;
using System.Text.RegularExpressions;

namespace Subproof;

/// <summary>SubRip (.srt) files.</summary>
public static partial class SubRip
{
    /// <summary>
    /// Reads a file's text: blocks separated by blank lines, each an optional number, a line of times and the text.
    /// The numbers aren't kept. Times that overlap or run backwards are kept as written, for the checks to report.
    /// </summary>
    /// <exception cref="FormatException">A block isn't a subtitle; the message names its line in the file.</exception>
    public static IReadOnlyList<Subtitle> Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        string[] lines = Lines(text);
        return [.. Blocks(lines).Select(b => Read(lines, b))];
    }

    /// <summary>
    /// The file's text with its subtitles changed to these, one for each it has, in its order. Only what differs is
    /// written: the rest, positions and numbers too, stays as it was.
    /// </summary>
    /// <exception cref="ArgumentException">Not as many as in the file.</exception>
    public static string Update(string text, IReadOnlyList<Subtitle> subtitles)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(subtitles);
        string[] lines = Lines(text);
        var blocks = Blocks(lines);
        if (blocks.Count != subtitles.Count)
            throw new ArgumentException($"{subtitles.Count} subtitles for a file of {blocks.Count}.", nameof(subtitles));

        var written = new List<string>();
        int from = 0;
        for (int i = 0; i < blocks.Count; i++)
        {
            var (block, now, then) = (blocks[i], Read(lines, blocks[i]), subtitles[i]);
            written.AddRange(lines[from..(block.First - 1)]);
            written.Add(now.Start == then.Start && now.End == then.End ? lines[block.First - 1] : $"{Clock(then.Start)} --> {Clock(then.End)}{After(lines, block)}");

            // A blank line would end the subtitle.
            written.AddRange(now.Text == then.Text ? lines[block.First..block.End] : Lines(then.Text).Where(l => !string.IsNullOrWhiteSpace(l)));
            from = block.End;
        }

        written.AddRange(lines[from..]);
        return string.Join(Ending(text), written);
    }

    /// <summary>
    /// The file's text with some of its subtitles, <paramref name="count"/> from <paramref name="place"/>, replaced by
    /// others: none to take them out, and a count of 0 to put new ones in. The numbers follow; the rest stays as it was.
    /// </summary>
    public static string Replace(string text, int place, int count, IReadOnlyList<Subtitle> with)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(with);
        string[] lines = Lines(text);
        var blocks = Blocks(lines);
        ArgumentOutOfRangeException.ThrowIfNegative(place);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(place + count, blocks.Count, nameof(place));
        bool numbered = blocks.Count == 0 || blocks[0].Numbered;
        bool last = place + count == blocks.Count;

        var added = new List<string>();
        for (int i = 0; i < with.Count; i++)
        {
            if (i > 0)
                added.Add("");
            if (numbered)
                added.Add("0");
            added.Add($"{Clock(with[i].Start)} --> {Clock(with[i].End)}{(count > 0 ? After(lines, blocks[place + Math.Min(i, count - 1)]) : "")}");
            added.AddRange(Lines(with[i].Text).Where(l => !string.IsNullOrWhiteSpace(l)));
        }

        // Where what is replaced begins and ends, with the blank lines after it when nothing takes its place.
        int from = place < blocks.Count ? blocks[place].Start : blocks.Count > 0 ? blocks[^1].End : 0;
        int to = count == 0 ? from : with.Count > 0 || last ? blocks[place + count - 1].End : blocks[place + count].Start;
        if (count == 0 && with.Count > 0 && place < blocks.Count)
            added.Add("");
        else if (count == 0 && with.Count > 0 && blocks.Count > 0)
            added.Insert(0, "");
        else if (with.Count == 0 && last && place > 0)
            from = blocks[place - 1].End;

        string[] written = [.. lines[..from], .. added, .. lines[to..]];
        int number = blocks.Count > 0 && numbered && int.TryParse(lines[blocks[0].Start], CultureInfo.InvariantCulture, out int first) ? first : 1;
        foreach (var block in Blocks(written))
        {
            if (block.Numbered)
                written[block.Start] = number.ToString(CultureInfo.InvariantCulture);
            number++;
        }

        return string.Join(Ending(text), written);
    }

    private static string Ending(string text) => text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";

    // What follows the times on their line: positions, as a rule.
    private static string After(string[] lines, Block block) => lines[block.First - 1][(block.Times.Groups[8].Index + block.Times.Groups[8].Length)..];

    private static string[] Lines(string text) => text.TrimStart('\uFEFF').ReplaceLineEndings("\n").Split('\n');

    private static Subtitle Read(string[] lines, Block block) =>
        new(Time(block.Times, 1), Time(block.Times, 5), string.Join('\n', lines[block.First..block.End]));

    private static List<Block> Blocks(string[] lines)
    {
        var blocks = new List<Block>();
        int i = 0;
        while (true)
        {
            while (i < lines.Length && string.IsNullOrWhiteSpace(lines[i]))
                i++;
            if (i == lines.Length)
                return blocks;

            int start = i;
            bool numbered = IsNumber(lines[i]);
            if (numbered)
                i++;
            var times = i < lines.Length ? Times().Match(lines[i]) : Match.Empty;
            if (!times.Success)
                throw new FormatException(string.Create(CultureInfo.InvariantCulture, $"Line {Math.Min(i + 1, lines.Length)}: expected times such as 00:00:01,000 --> 00:00:02,500."));

            int first = ++i;
            while (i < lines.Length && !string.IsNullOrWhiteSpace(lines[i]))
                i++;
            blocks.Add(new Block(times, start, numbered, first, i));
        }
    }

    private static string Clock(TimeSpan time)
    {
        long ms = (long)Math.Round(Math.Max(0, time.TotalMilliseconds));
        return string.Create(CultureInfo.InvariantCulture, $"{ms / 3600000:00}:{ms / 60000 % 60:00}:{ms / 1000 % 60:00},{ms % 1000:000}");
    }

    private static bool IsNumber(string line) => line.Trim().All(char.IsAsciiDigit);

    private static TimeSpan Time(Match match, int group)
    {
        int Part(int offset) => int.Parse(match.Groups[group + offset].ValueSpan, CultureInfo.InvariantCulture);
        return new TimeSpan(0, Part(0), Part(1), Part(2), Part(3));
    }

    // Some programs write a full stop for the comma. Anything after the times (positions) is ignored.
    [GeneratedRegex(@"^\s*([0-9]{1,3}):([0-5][0-9]):([0-5][0-9])[,.]([0-9]{3})\s*-->\s*([0-9]{1,3}):([0-5][0-9]):([0-5][0-9])[,.]([0-9]{3})(?:\s.*)?$")]
    private static partial Regex Times();

    // A subtitle in the file: its times' match, its first line, whether that is its number, and its text's lines, from
    // First up to End.
    private sealed record Block(Match Times, int Start, bool Numbered, int First, int End);
}
