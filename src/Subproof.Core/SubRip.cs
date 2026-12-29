using System.Text.RegularExpressions;

namespace Subproof;

/// <summary>SubRip (.srt): an optional number, a line of times and the text, up to the blank lines before the next one.</summary>
internal sealed partial class SubRip : FileFormat
{
    public override string Clock(TimeSpan time, bool hours) => Clock(time, true, ',');

    public override bool Numbers(IReadOnlyList<Block> subtitles) => subtitles.Count == 0 || subtitles[0].Numbered;

    public override List<Block> Blocks(string[] lines)
    {
        var blocks = new List<Block>();
        int start = Filled(lines, 0);
        while (start < lines.Length)
        {
            var (numbered, at) = Heading(lines, start);
            var times = at < lines.Length ? Times().Match(lines[at]) : Match.Empty;
            int first = at + 1, next = Math.Min(first, lines.Length), end;

            // Text after a blank line belongs to the subtitle before it, unless another begins there. Without a blank line
            // one begins too, but only at times that can be read.
            do
            {
                end = next;
                while (end < lines.Length && !string.IsNullOrWhiteSpace(lines[end]) && !HasTimes(lines, end))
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

    // Whether there are times here, or a number with times right after it.
    private static bool HasTimes(string[] lines, int at) =>
        Times().IsMatch(lines[at]) || (IsNumber(lines[at]) && at + 1 < lines.Length && Times().IsMatch(lines[at + 1]));

    private static bool Begins(string[] lines, int start) =>
        Heading(lines, start).Times is int at && at < lines.Length && LikeTimes().IsMatch(lines[at]);

    // Some programs write a full stop for the comma. Anything after the times (positions) is ignored.
    [GeneratedRegex(@"^\s*([0-9]{1,3}):([0-5][0-9]):([0-5][0-9])[,.]([0-9]{3})\s*-->\s*([0-9]{1,3}):([0-5][0-9]):([0-5][0-9])[,.]([0-9]{3})(?:\s.*)?$")]
    private static partial Regex Times();

    // A line meant as times, right or wrong: what has it isn't text.
    [GeneratedRegex(@"-->|^\s*[0-9]+:[0-9]+:[0-9]+")]
    private static partial Regex LikeTimes();
}
