using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Subproof;

/// <summary>SubRip (.srt) files.</summary>
public static partial class SubRip
{
    // The byte order mark.
    private const char Mark = '\uFEFF';

    /// <summary>
    /// Reads a file's text: an optional number, a line of times and the text, up to the blank lines before the next one.
    /// A blank line with more text after it is part of the text. The numbers aren't kept. Times that overlap or run
    /// backwards are kept as written, for the checks to report. What can't be read is left out: see <see cref="Unreadable"/>.
    /// </summary>
    public static IReadOnlyList<Subtitle> Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        string[] lines = Lines(text);
        return [.. Subtitles(Blocks(lines)).Select(b => Read(lines, b))];
    }

    /// <summary>The parts of a file's text that aren't subtitles: with times that can't be read, or before the first one.</summary>
    public static IReadOnlyList<UnreadableBlock> Unreadable(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        string[] lines = Lines(text);
        var found = new List<UnreadableBlock>();
        int before = 0;
        foreach (var block in Blocks(lines))
        {
            if (block.Times is null)
                found.Add(new UnreadableBlock(Math.Min(block.First, block.End), before, string.Join('\n', lines[block.Start..block.End])));
            else
                before++;
        }

        return found;
    }

    /// <summary>
    /// The file's text with its subtitles changed to these, one for each it has, in its order. Only what differs is
    /// written: the rest, positions, numbers and each line's ending too, stays as it was.
    /// </summary>
    /// <exception cref="ArgumentException">Not as many as in the file.</exception>
    public static string Update(string text, IReadOnlyList<Subtitle> subtitles)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(subtitles);
        var (lines, endings) = Split(text);
        var blocks = Subtitles(Blocks(lines));
        if (blocks.Count != subtitles.Count)
            throw new ArgumentException($"{subtitles.Count} subtitles for a file of {blocks.Count}.", nameof(subtitles));

        (string Text, string Ending)[] whole = [.. lines.Zip(endings)];
        var written = new List<(string Text, string Ending)>();
        int from = 0;
        for (int i = 0; i < blocks.Count; i++)
        {
            var (block, now, then) = (blocks[i], Read(lines, blocks[i]), subtitles[i]);
            written.AddRange(whole[from..(block.First - 1)]);
            written.Add((now.Start == then.Start && now.End == then.End ? lines[block.First - 1] : $"{Clock(then.Start)} --> {Clock(then.End)}{After(lines, block)}", endings[block.First - 1]));

            // Many programs take a blank line for the subtitle's end. A line keeps its ending, and one more takes the last's.
            written.AddRange(now.Text == then.Text ? whole[block.First..block.End] : Filled(then.Text).Select((l, n) => (l, endings[Math.Min(block.First + n, block.End - 1)])));
            from = block.End;
        }

        written.AddRange(whole[from..]);
        return Join(text, written);
    }

    /// <summary>
    /// The file's text with some of its subtitles, <paramref name="count"/> from <paramref name="place"/>, replaced by
    /// others: none to take them out, and a count of 0 to put new ones in. The numbers follow; the rest stays as it was,
    /// what can't be read too.
    /// </summary>
    public static string Replace(string text, int place, int count, IReadOnlyList<Subtitle> with)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(with);
        var (lines, endings) = Split(text);
        (string Text, string Ending)[] whole = [.. lines.Zip(endings)];
        var all = Blocks(lines);
        var blocks = Subtitles(all);
        ArgumentOutOfRangeException.ThrowIfNegative(place);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(place + count, blocks.Count, nameof(place));
        bool numbered = blocks.Count == 0 || blocks[0].Numbered;

        var added = new List<(string Text, string Ending)>();
        for (int i = 0; i < with.Count; i++)
        {
            if (i > 0)
                added.Add(("", ""));
            if (numbered)
                added.Add(("0", ""));
            added.Add(($"{Clock(with[i].Start)} --> {Clock(with[i].End)}{(count > 0 ? After(lines, blocks[place + Math.Min(i, count - 1)]) : "")}", ""));
            added.AddRange(Filled(with[i].Text).Select(l => (l, "")));
        }

        // What can't be read among those replaced comes after them.
        foreach (var block in count > 1 ? all.Where(b => b.Times is null && b.Start > blocks[place].Start && b.Start < blocks[place + count - 1].Start) : [])
        {
            if (added.Count > 0)
                added.Add(("", ""));
            added.AddRange(whole[block.Start..block.End]);
        }

        // Where what is replaced begins and ends, with the blank lines after it when nothing takes its place.
        int end = count > 0 ? all.IndexOf(blocks[place + count - 1]) : 0;
        bool last = count > 0 && end == all.Count - 1;
        int from = place < blocks.Count ? blocks[place].Start : all.Count > 0 ? all[^1].End : 0;
        int to = count == 0 ? from : added.Count > 0 || last ? all[end].End : all[end + 1].Start;
        if (count == 0 && with.Count > 0 && place < blocks.Count)
            added.Add(("", ""));
        else if (count == 0 && with.Count > 0 && all.Count > 0)
            added.Insert(0, ("", ""));
        else if (added.Count == 0 && last && all.IndexOf(blocks[place]) is > 0 and int start)
            from = all[start - 1].End;

        (string Text, string Ending)[] written = [.. whole[..from], .. added, .. whole[to..]];
        var counted = all.Find(b => b.Numbered || b.Times is not null);
        int number = counted is { Numbered: true } && int.TryParse(lines[counted.Start], CultureInfo.InvariantCulture, out int first) ? first : 1;
        foreach (var block in Blocks([.. written.Select(l => l.Text)]).Where(b => b.Numbered || b.Times is not null))
        {
            if (block.Numbered)
                written[block.Start].Text = number.ToString(CultureInfo.InvariantCulture);
            number++;
        }

        return Join(text, written);
    }

    // The lines as a file again, with the byte order mark the text had. A line without an ending gets the text's usual
    // one, and the last line none.
    private static string Join(string text, IReadOnlyList<(string Text, string Ending)> lines)
    {
        string usual = LineEnding().Matches(text).GroupBy(m => m.Value).MaxBy(g => g.Count())?.Key ?? "\n";
        var joined = new StringBuilder(text, 0, text.Length - text.TrimStart(Mark).Length, text.Length + 100);
        for (int i = 0; i < lines.Count; i++)
        {
            joined.Append(lines[i].Text);
            if (i < lines.Count - 1)
                joined.Append(lines[i].Ending.Length > 0 ? lines[i].Ending : usual);
        }

        return joined.ToString();
    }

    // What follows the times on their line: positions, as a rule.
    private static string After(string[] lines, Block block) => lines[block.First - 1][(block.Times!.Groups[8].Index + block.Times.Groups[8].Length)..];

    private static string[] Lines(string text) => LineEnding().Split(text.TrimStart(Mark));

    // Each line's own ending too: none for the last one.
    private static (string[] Lines, string[] Endings) Split(string text) =>
        (Lines(text), [.. LineEnding().Matches(text).Select(m => m.Value), ""]);

    private static IEnumerable<string> Filled(string text) => Lines(text).Where(l => !string.IsNullOrWhiteSpace(l));

    private static Subtitle Read(string[] lines, Block block) =>
        new(Time(block.Times!, 1), Time(block.Times!, 5), string.Join('\n', lines[block.First..block.End]));

    private static List<Block> Subtitles(List<Block> blocks) => blocks.FindAll(b => b.Times is not null);

    // The file's subtitles, and what can't be read between them.
    private static List<Block> Blocks(string[] lines)
    {
        var blocks = new List<Block>();
        int start = Filled(lines, 0);
        while (start < lines.Length)
        {
            var (numbered, at) = Heading(lines, start);
            var times = at < lines.Length ? Times().Match(lines[at]) : Match.Empty;
            int first = at + 1, next = Math.Min(first, lines.Length), end;

            // Text after a blank line belongs to the subtitle before it, unless another begins there.
            do
            {
                end = next;
                while (end < lines.Length && !string.IsNullOrWhiteSpace(lines[end]))
                    end++;
                next = Filled(lines, end);
            }
            while (next < lines.Length && !Begins(lines, next));

            blocks.Add(new Block(times.Success ? times : null, start, numbered, first, end));
            start = next;
        }

        return blocks;
    }

    // The first line from this one on that isn't blank.
    private static int Filled(string[] lines, int from)
    {
        while (from < lines.Length && string.IsNullOrWhiteSpace(lines[from]))
            from++;
        return from;
    }

    // Whether there is a number here, and the line where the times should be: right after it, or after blank lines if
    // that is where they are.
    private static (bool Numbered, int Times) Heading(string[] lines, int start)
    {
        if (!IsNumber(lines[start]))
            return (false, start);
        int filled = Filled(lines, start + 1);
        return (true, filled < lines.Length && LikeTimes().IsMatch(lines[filled]) ? filled : start + 1);
    }

    private static bool Begins(string[] lines, int start) =>
        Heading(lines, start).Times is int at && at < lines.Length && LikeTimes().IsMatch(lines[at]);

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

    // What .NET takes for a line's end (string.ReplaceLineEndings).
    [GeneratedRegex(@"\r\n|[\r\n\f\u0085\u2028\u2029]")]
    private static partial Regex LineEnding();

    // Some programs write a full stop for the comma. Anything after the times (positions) is ignored.
    [GeneratedRegex(@"^\s*([0-9]{1,3}):([0-5][0-9]):([0-5][0-9])[,.]([0-9]{3})\s*-->\s*([0-9]{1,3}):([0-5][0-9]):([0-5][0-9])[,.]([0-9]{3})(?:\s.*)?$")]
    private static partial Regex Times();

    // A line meant as times, right or wrong: what has it isn't text.
    [GeneratedRegex(@"-->|^\s*[0-9]+:[0-9]+:[0-9]+")]
    private static partial Regex LikeTimes();

    // A subtitle in the file: its times' match (null if they can't be read), its first line, whether that is its number,
    // and its text's lines, from First up to End.
    private sealed record Block(Match? Times, int Start, bool Numbered, int First, int End);
}

/// <summary>A part of a file that can't be read as a subtitle.</summary>
/// <param name="Line">The line, from 1, where its times were expected.</param>
/// <param name="Before">How many subtitles come before it in the file.</param>
/// <param name="Text">All its lines, separated by '\n'.</param>
public sealed record UnreadableBlock(int Line, int Before, string Text);
