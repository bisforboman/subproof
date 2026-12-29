using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Subproof;

/// <summary>Subtitle files: WebVTT (.vtt) if the text begins with that word, else SubRip (.srt).</summary>
public static partial class SubtitleFile
{
    // The byte order mark.
    private const char Mark = '\uFEFF';

    /// <summary>
    /// Reads a file's text. In SubRip, a blank line with more text after it is part of the text. The numbers aren't kept.
    /// Times that overlap or run backwards are kept as written, for the checks to report. What can't be read is left out:
    /// see <see cref="Unreadable"/>.
    /// </summary>
    public static IReadOnlyList<Subtitle> Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        string[] lines = Lines(text);
        var format = Format(text);
        return [.. Subtitles(format.Blocks(lines)).Select(b => Read(format, lines, b))];
    }

    /// <summary>Whether a file's text is WebVTT.</summary>
    public static bool IsWebVtt(string text) => WebVtt.Is(text);

    /// <summary>What follows each subtitle's times on their line: WebVTT's settings, SubRip's positions.</summary>
    public static IReadOnlyList<string> Settings(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        string[] lines = Lines(text);
        return [.. Subtitles(Format(text).Blocks(lines)).Select(b => After(lines, b).Trim())];
    }

    /// <summary>The parts of a file's text that aren't subtitles: with times that can't be read, or before the first one.</summary>
    public static IReadOnlyList<UnreadableBlock> Unreadable(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        string[] lines = Lines(text);
        var format = Format(text);
        var found = new List<UnreadableBlock>();
        int before = 0;
        foreach (var block in format.Blocks(lines))
        {
            if (block.Times is null && block.Expected)
                found.Add(new UnreadableBlock(Math.Min(block.First, block.End), before, string.Join('\n', lines[block.Start..block.End])));
            else if (block.Times is not null)
                before++;
        }

        return found;
    }

    /// <summary>
    /// The subtitles whose times are read but not written in the usual way (0:0:1,000 or 00:00:60,000), which some
    /// players may refuse: a <see cref="ProblemKind.OddTimes"/> for each. Only SubRip has any.
    /// </summary>
    public static IReadOnlyList<Problem> OddTimes(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var format = Format(text);
        return [.. Subtitles(format.Blocks(Lines(text))).Index().Where(b => format.IsOdd(b.Item.Times!)).Select(b => new Problem(ProblemKind.OddTimes, b.Index, 0, 0))];
    }

    /// <summary>The file's text with those times written in the usual way: one subtitle's, or all.</summary>
    public static string WriteOddTimes(string text, int? place = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        var (lines, endings) = Split(text);
        var format = Format(text);
        string[] written = [.. lines];
        foreach (var (i, block) in Subtitles(format.Blocks(lines)).Index())
        {
            if ((place is null || place == i) && format.IsOdd(block.Times!))
                written[block.First - 1] = $"{Clock(format, Read(format, lines, block), block)}{After(lines, block)}";
        }

        return Join(text, [.. written.Zip(endings)]);
    }

    /// <summary>
    /// The subtitles right after another's text, without the blank line some players need to tell them apart: a
    /// <see cref="ProblemKind.NoBlankLine"/> for each. Only SubRip has any: in WebVTT the times are enough.
    /// </summary>
    public static IReadOnlyList<Problem> MissingBlankLines(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        string[] lines = Lines(text);
        return WebVtt.Is(text) ? [] : [.. Subtitles(Format(text).Blocks(lines)).Index().Where(b => IsClose(lines, b.Item)).Select(b => new Problem(ProblemKind.NoBlankLine, b.Index, 0, 0))];
    }

    /// <summary>The file's text with those blank lines put in: before one subtitle, or all.</summary>
    public static string AddBlankLines(string text, int? place = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (WebVtt.Is(text))
            return text;
        var (lines, endings) = Split(text);
        List<(string Text, string Ending)> written = [.. lines.Zip(endings)];

        // From the last one, so that the places of those before it stay.
        foreach (var (i, block) in Subtitles(Format(text).Blocks(lines)).Index().Reverse())
        {
            if ((place is null || place == i) && IsClose(lines, block))
                written.Insert(block.Start, ("", endings[block.Start - 1]));
        }

        return Join(text, written);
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
        var format = Format(text);
        var blocks = Subtitles(format.Blocks(lines));
        if (blocks.Count != subtitles.Count)
            throw new ArgumentException($"{subtitles.Count} subtitles for a file of {blocks.Count}.", nameof(subtitles));

        (string Text, string Ending)[] whole = [.. lines.Zip(endings)];
        var written = new List<(string Text, string Ending)>();
        int from = 0;
        for (int i = 0; i < blocks.Count; i++)
        {
            var (block, now, then) = (blocks[i], Read(format, lines, blocks[i]), subtitles[i]);
            written.AddRange(whole[from..(block.First - 1)]);
            written.Add((now.Start == then.Start && now.End == then.End ? lines[block.First - 1] : $"{Clock(format, then, block)}{After(lines, block)}", endings[block.First - 1]));

            // Many programs take a blank line for the subtitle's end. A line keeps its ending, and one more takes the last's.
            written.AddRange(now.Text == then.Text ? whole[block.First..block.End] : Filled(format.Write(then.Text)).Select((l, n) => (l, endings[Math.Min(block.First + n, block.End - 1)])));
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
        var format = Format(text);
        (string Text, string Ending)[] whole = [.. lines.Zip(endings)];
        var all = format.Blocks(lines);
        var blocks = Subtitles(all);
        ArgumentOutOfRangeException.ThrowIfNegative(place);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(place + count, blocks.Count, nameof(place));
        bool numbered = format.Numbers(blocks);
        var like = blocks.Count == 0 ? null : blocks[Math.Min(place, blocks.Count - 1)];

        var added = new List<(string Text, string Ending)>();
        for (int i = 0; i < with.Count; i++)
        {
            if (i > 0)
                added.Add(("", ""));
            if (numbered)
                added.Add(("0", ""));
            else if (i == 0 && count > 0)
                added.AddRange(whole[blocks[place].Start..(blocks[place].First - 1)]); // its name
            added.Add(($"{Clock(format, with[i], like)}{(count > 0 ? After(lines, blocks[place + Math.Min(i, count - 1)]) : "")}", ""));
            added.AddRange(Filled(format.Write(with[i].Text)).Select(l => (l, "")));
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
        {
            added.Add(("", ""));
            if (from > 0 && !string.IsNullOrWhiteSpace(lines[from - 1]))
                added.Insert(0, ("", ""));
        }
        else if (count == 0 && with.Count > 0 && all.Count > 0)
        {
            added.Insert(0, ("", ""));
        }
        else if (added.Count == 0 && last && all.IndexOf(blocks[place]) is > 0 and int start)
        {
            from = all[start - 1].End;
        }

        (string Text, string Ending)[] written = [.. whole[..from], .. added, .. whole[to..]];
        var counted = all.Find(b => b.Numbered || b.Times is not null);
        int number = counted is { Numbered: true } && int.TryParse(lines[counted.Start], CultureInfo.InvariantCulture, out int first) ? first : 1;
        foreach (var block in format.Blocks([.. written.Select(l => l.Text)]).Where(b => b.Numbered || b.Times is not null))
        {
            if (block.Numbered && (numbered || format is SubRip))
                written[block.Start].Text = number.ToString(CultureInfo.InvariantCulture);
            number++;
        }

        return Join(text, written);
    }

    // The lines as a file again, with the byte order mark the text had. A line without an ending gets the text's usual
    // one, and the last line none.
    private static string Join(string text, IReadOnlyList<(string Text, string Ending)> lines)
    {
        string usual = LineEndings(text).Matches(text).GroupBy(m => m.Value).MaxBy(g => g.Count())?.Key ?? "\n";
        var joined = new StringBuilder(text, 0, text.Length - text.TrimStart(Mark).Length, text.Length + 100);
        for (int i = 0; i < lines.Count; i++)
        {
            joined.Append(lines[i].Text);
            if (i < lines.Count - 1)
                joined.Append(lines[i].Ending.Length > 0 ? lines[i].Ending : usual);
        }

        return joined.ToString();
    }

    private static bool IsClose(string[] lines, Block block) => block.Start > 0 && !string.IsNullOrWhiteSpace(lines[block.Start - 1]);

    // What follows the times on their line: positions, as a rule.
    private static string After(string[] lines, Block block) => lines[block.First - 1][(block.Times!.Groups[8].Index + block.Times.Groups[8].Length)..];

    private static string[] Lines(string text) => LineEndings(text).Split(text.TrimStart(Mark));

    // Each line's own ending too: none for the last one.
    private static (string[] Lines, string[] Endings) Split(string text) =>
        (Lines(text), [.. LineEndings(text).Matches(text).Select(m => m.Value), ""]);

    private static IEnumerable<string> Filled(string text) => Lines(text).Where(l => !string.IsNullOrWhiteSpace(l));

    private static FileFormat Format(string text) => WebVtt.Is(text) ? new WebVtt() : new SubRip();

    // The times' line, with hours unless one like it has none.
    private static string Clock(FileFormat format, Subtitle subtitle, Block? like)
    {
        bool hours = like is null || like.Times!.Groups[1].Success || like.Times.Groups[5].Success;
        return $"{format.Clock(subtitle.Start, hours)} --> {format.Clock(subtitle.End, hours)}";
    }

    private static Subtitle Read(FileFormat format, string[] lines, Block block) =>
        new(Time(block.Times!, 1), Time(block.Times!, 5), format.Read(string.Join('\n', lines[block.First..block.End])));

    private static List<Block> Subtitles(List<Block> blocks) => blocks.FindAll(b => b.Times is not null);

    private static TimeSpan Time(Match match, int group)
    {
        int Part(int offset) => match.Groups[group + offset] is { Success: true } part ? int.Parse(part.ValueSpan, CultureInfo.InvariantCulture) : 0;
        return new TimeSpan(0, Part(0), Part(1), Part(2), Part(3));
    }

    // A SubRip file sent through a program that adds a \r to each \n has \r\r\n; to a browser reading WebVTT that is two.
    private static Regex LineEndings(string text) => WebVtt.Is(text) ? LineEnding() : LineEndingOrDoubled();

    [GeneratedRegex(@"\r\n|\r|\n")]
    private static partial Regex LineEnding();

    [GeneratedRegex(@"\r?\r\n|\r|\n")]
    private static partial Regex LineEndingOrDoubled();
}

/// <summary>A part of a file that can't be read as a subtitle.</summary>
/// <param name="Line">The line, from 1, where its times were expected.</param>
/// <param name="Before">How many subtitles come before it in the file.</param>
/// <param name="Text">All its lines, separated by '\n'.</param>
public sealed record UnreadableBlock(int Line, int Before, string Text);
