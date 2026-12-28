using System.Globalization;
using System.Text.RegularExpressions;

namespace Subproof;

/// <summary>SubRip (.srt) files.</summary>
public static partial class SubRip
{
    /// <summary>
    /// Reads a file's text: an optional number, a line of times and the text, up to the next one. Blank lines between them
    /// aren't needed, and one with more text after it is part of the text. The numbers aren't kept. Times that overlap or run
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
    /// written: the rest, positions and numbers too, stays as it was.
    /// </summary>
    /// <exception cref="ArgumentException">Not as many as in the file.</exception>
    public static string Update(string text, IReadOnlyList<Subtitle> subtitles)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(subtitles);
        string[] lines = Lines(text);
        var blocks = Subtitles(Blocks(lines));
        if (blocks.Count != subtitles.Count)
            throw new ArgumentException($"{subtitles.Count} subtitles for a file of {blocks.Count}.", nameof(subtitles));

        var written = new List<string>();
        int from = 0;
        for (int i = 0; i < blocks.Count; i++)
        {
            var (block, now, then) = (blocks[i], Read(lines, blocks[i]), subtitles[i]);
            written.AddRange(lines[from..(block.First - 1)]);
            written.Add(now.Start == then.Start && now.End == then.End ? lines[block.First - 1] : $"{Clock(then.Start)} --> {Clock(then.End)}{After(lines, block)}");

            // Many programs take a blank line for the subtitle's end.
            written.AddRange(now.Text == then.Text ? lines[block.First..block.End] : Lines(then.Text).Where(l => !string.IsNullOrWhiteSpace(l)));
            from = block.End;
        }

        written.AddRange(lines[from..]);
        return string.Join(Ending(text), written);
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
        string[] lines = Lines(text);
        var all = Blocks(lines);
        var blocks = Subtitles(all);
        ArgumentOutOfRangeException.ThrowIfNegative(place);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(place + count, blocks.Count, nameof(place));
        bool numbered = blocks.Count == 0 || blocks[0].Numbered;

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

        // What can't be read among those replaced comes after them.
        foreach (var block in count > 1 ? all.Where(b => b.Times is null && b.Start > blocks[place].Start && b.Start < blocks[place + count - 1].Start) : [])
        {
            if (added.Count > 0)
                added.Add("");
            added.AddRange(lines[block.Start..block.End]);
        }

        // Where what is replaced begins and ends, with the blank lines after it when nothing takes its place.
        int end = count > 0 ? all.IndexOf(blocks[place + count - 1]) : 0;
        bool last = count > 0 && end == all.Count - 1;
        int from = place < blocks.Count ? blocks[place].Start : all.Count > 0 ? all[^1].End : 0;
        int to = count == 0 ? from : added.Count > 0 || last ? all[end].End : all[end + 1].Start;
        if (count == 0 && with.Count > 0 && place < blocks.Count)
            added.Add("");
        else if (count == 0 && with.Count > 0 && all.Count > 0)
            added.Insert(0, "");
        else if (added.Count == 0 && last && all.IndexOf(blocks[place]) is > 0 and int start)
            from = all[start - 1].End;

        string[] written = [.. lines[..from], .. added, .. lines[to..]];
        var counted = all.Find(b => b.Numbered || b.Times is not null);
        int number = counted is { Numbered: true } && int.TryParse(lines[counted.Start], CultureInfo.InvariantCulture, out int first) ? first : 1;
        foreach (var block in Blocks(written).Where(b => b.Numbered || b.Times is not null))
        {
            if (block.Numbered)
                written[block.Start] = number.ToString(CultureInfo.InvariantCulture);
            number++;
        }

        return string.Join(Ending(text), written);
    }

    private static string Ending(string text) => text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";

    // What follows the times on their line: positions, as a rule.
    private static string After(string[] lines, Block block) => lines[block.First - 1][(block.Times!.Groups[8].Index + block.Times.Groups[8].Length)..];

    private static string[] Lines(string text) => text.TrimStart('\uFEFF').Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');

    private static Subtitle Read(string[] lines, Block block) =>
        new(Time(block.Times!, 1), Time(block.Times!, 5), string.Join('\n', lines[block.First..block.End]));

    private static List<Block> Subtitles(List<Block> blocks) => blocks.FindAll(b => b.Times is not null);

    // The file's subtitles, and what can't be read between them.
    private static List<Block> Blocks(string[] lines)
    {
        int[] filled = [.. Enumerable.Range(0, lines.Length).Where(i => !string.IsNullOrWhiteSpace(lines[i]))];
        if (filled.Length == 0)
            return [];

        // Each line of times begins a subtitle, also without a blank line before it, at the number before it if there is one.
        var begins = new List<(int At, int Times)>();
        for (int i = 0; i < filled.Length; i++)
        {
            if (LikeTimes().IsMatch(lines[filled[i]]))
                begins.Add((i > 0 && IsNumberOf(lines, filled[i - 1], filled[i]) ? i - 1 : i, filled[i]));
        }

        var blocks = new List<Block>();
        if (begins.Count == 0 || begins[0].At > 0)
        {
            bool numbered = IsNumber(lines[filled[0]]);
            int end = filled[begins.Count == 0 ? ^1 : begins[0].At - 1] + 1;
            blocks.Add(new Block(null, filled[0], numbered, Math.Min(filled[0] + (numbered ? 2 : 1), end), end));
        }

        for (int i = 0; i < begins.Count; i++)
        {
            var (at, line) = begins[i];
            var times = Times().Match(lines[line]);
            int last = i + 1 < begins.Count ? begins[i + 1].At - 1 : filled.Length - 1;
            blocks.Add(new Block(times.Success ? times : null, filled[at], filled[at] < line, line + 1, filled[last] + 1));
        }

        return blocks;
    }

    // Whether a line is the number of the times after it: right before them, or on its own between blank lines. The last
    // line of a text can be digits too ("1984").
    private static bool IsNumberOf(string[] lines, int line, int times) =>
        IsNumber(lines[line]) && (line == times - 1 || line == 0 || string.IsNullOrWhiteSpace(lines[line - 1]));

    private static string Clock(TimeSpan time)
    {
        long ms = (long)Math.Round(Math.Max(0, time.TotalMilliseconds));
        return string.Create(CultureInfo.InvariantCulture, $"{ms / 3600000:00}:{ms / 60000 % 60:00}:{ms / 1000 % 60:00},{ms % 1000:000}");
    }

    private static bool IsNumber(string line) => Number().IsMatch(line);

    private static TimeSpan Time(Match match, int group)
    {
        int Part(int offset) => int.Parse(match.Groups[group + offset].ValueSpan, CultureInfo.InvariantCulture);
        return new TimeSpan(0, Part(0), Part(1), Part(2), Part(3));
    }

    // Some programs write a full stop for the comma. Anything after the times (positions) is ignored.
    [GeneratedRegex(@"^\s*([0-9]{1,3}):([0-5][0-9]):([0-5][0-9])[,.]([0-9]{3})\s*-->\s*([0-9]{1,3}):([0-5][0-9]):([0-5][0-9])[,.]([0-9]{3})(?:\s.*)?$")]
    private static partial Regex Times();

    [GeneratedRegex(@"^\s*-?[0-9]+\s*$")]
    private static partial Regex Number();

    // A line meant as times, right or wrong, and so not text: with a time, down to the seconds, beside an arrow, or with a
    // time as the format writes it at its start. "Open 10:00 -> 18:00" and "10:30:00 is when" are text.
    [GeneratedRegex(@"[0-9]\s*:\s*[0-9]+\s*[:,.]\s*[0-9].*(?:[-\u2013\u2014]>|\u2192)|(?:[-\u2013\u2014]>|\u2192).*[0-9]\s*:\s*[0-9]+\s*[:,.]\s*[0-9]|^\s*[0-9]+:[0-9]+:[0-9]+[,.][0-9]")]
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
