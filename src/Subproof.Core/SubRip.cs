using System.Text.RegularExpressions;

namespace Subproof;

/// <summary>
/// SubRip (.srt): an optional number, a line of times and the text, up to the next one, as a rule after a blank line.
/// How it is read is compared with FFmpeg's reading (FFmpegTests).
/// </summary>
internal sealed partial class SubRip : FileFormat
{
    public override string Clock(TimeSpan time, bool hours) => Clock(time, true, ',');

    public override bool IsOdd(Match times) => !UsualTimes().IsMatch(times.Value);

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

            // Text after a blank line belongs to the subtitle before it, unless another begins there. One can also begin
            // without a blank line before it.
            do
            {
                end = next;
                while (end < lines.Length && !string.IsNullOrWhiteSpace(lines[end]) && !BeginsInText(lines, end))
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
        if (!IsNumber(lines[start].TrimStart('\uFEFF')))
            return (false, start);
        int filled = Filled(lines, start + 1);
        return (true, filled < lines.Length && LikeTimes().IsMatch(lines[filled]) ? filled : start + 1);
    }

    // After a blank line. A line of its own right before the times, such as "2.", isn't the text of the one before.
    private static bool Begins(string[] lines, int start) =>
        (Heading(lines, start).Times is int at && at < lines.Length && LikeTimes().IsMatch(lines[at])) || AreTimes(lines, start + 1);

    // Right after a line of text: the times, or their number.
    private static bool BeginsInText(string[] lines, int start) =>
        LikeTimes().IsMatch(lines[start]) || (IsNumber(lines[start]) && start + 1 < lines.Length && LikeTimes().IsMatch(lines[start + 1]));

    private static bool AreTimes(string[] lines, int at) => at < lines.Length && Times().IsMatch(lines[at]);

    // Digits left out, and minutes and seconds past 59, can only mean one time; they are read, and IsOdd tells.
    // Milliseconds with fewer digits could mean two. Some programs write a full stop for the comma. Anything after the times (positions) is ignored. A byte order mark
    // is there when files have been put together.
    [GeneratedRegex(@"^[\s\uFEFF]*([0-9]{1,3}):([0-9]{1,2}):([0-9]{1,2})[,.]([0-9]{3})\s*-->\s*([0-9]{1,3}):([0-9]{1,2}):([0-9]{1,2})[,.]([0-9]{3})(?:\s.*)?$")]
    private static partial Regex Times();

    [GeneratedRegex(@"^[\s\uFEFF]*[0-9]{2,3}:[0-5][0-9]:[0-5][0-9][,.][0-9]{3}\s*-->\s*[0-9]{2,3}:[0-5][0-9]:[0-5][0-9][,.]")]
    private static partial Regex UsualTimes();

    // A line meant as times, right or wrong, and so not text: with a time, down to the seconds, beside an arrow, with
    // the format's own arrow between two times, or with a time and its milliseconds at its start. "go --> there", "Open 10:00 -> 18:00" and "10:30:00 is when" are text.
    [GeneratedRegex(@"[0-9]\s*:\s*[0-9]+\s*[:,.]\s*[0-9].*(?:[-\u2013\u2014]>|\u2192)|(?:[-\u2013\u2014]>|\u2192).*[0-9]\s*:\s*[0-9]+\s*[:,.]\s*[0-9]|[0-9]\s*:\s*[0-9]+\s*-->\s*[0-9]+\s*:|^[\s\uFEFF]*[0-9]+:[0-9]+:[0-9]+[,.][0-9]")]
    private static partial Regex LikeTimes();
}
