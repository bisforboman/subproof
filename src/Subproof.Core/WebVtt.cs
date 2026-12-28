using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Subproof;

/// <summary>
/// WebVTT (.vtt), read as browsers do (https://www.w3.org/TR/webvtt1/#file-parsing): what they would leave out can't be
/// read here either, such as times with a comma, or text after a blank line.
/// </summary>
internal sealed partial class WebVtt : FileFormat
{
    /// <summary>Whether a file's text is WebVTT: it has to begin with that word.</summary>
    public static bool Is(string text) => Signature().IsMatch(text);

    public override string Clock(TimeSpan time, bool hours) => Clock(time, hours, '.');

    // Another name for a cue may be used outside the file, so only where all are numbers are they taken for numbering.
    public override bool Numbers(IReadOnlyList<Block> subtitles) => subtitles.Count > 0 && subtitles.All(b => b.Numbered);

    public override List<Block> Blocks(string[] lines)
    {
        int at = 1;
        while (at < lines.Length && lines[at].Length > 0 && !HasArrow(lines[at]))
            at++;
        var blocks = new List<Block> { new(null, 0, false, 1, at, Expected: false) };
        while (true)
        {
            while (at < lines.Length && lines[at].Length == 0)
                at++;
            if (at == lines.Length)
                return blocks;

            // The times are on the first line or, after a name, the second. Any other arrow begins the next one.
            int start = at, times = -1;
            for (; at < lines.Length && lines[at].Length > 0; at++)
            {
                if (!HasArrow(lines[at]))
                    continue;
                if (times >= 0 || at > start + 1)
                    break;
                times = at;
            }

            var match = times < 0 ? Match.Empty : Times().Match(lines[times]);
            bool expected = times >= 0 || !(NotACue().IsMatch(lines[start]) || lines[start..at].All(string.IsNullOrWhiteSpace));
            blocks.Add(new Block(match.Success ? match : null, start, times > start && IsNumber(lines[start]), Math.Max(times, start) + 1, at, expected));
        }
    }

    // &amp; is read as &, so that it is counted and edited as what is seen. What then looks like a tag is taken for one.
    public override string Read(string written) => BetweenTags(written, t => WebUtility.HtmlDecode(t));

    public override string Write(string text) => BetweenTags(text, t => t
        .Replace("&", "&amp;", StringComparison.Ordinal)
        .Replace("<", "&lt;", StringComparison.Ordinal)
        .Replace(">", "&gt;", StringComparison.Ordinal));

    private static string BetweenTags(string text, Func<string, string> change)
    {
        var changed = new StringBuilder();
        int from = 0;
        foreach (Match tag in Checks.Tags().Matches(text))
        {
            changed.Append(change(text[from..tag.Index])).Append(tag.Value);
            from = tag.Index + tag.Length;
        }

        return changed.Append(change(text[from..])).ToString();
    }

    private static bool HasArrow(string line) => line.Contains("-->", StringComparison.Ordinal);

    [GeneratedRegex(@"^\uFEFF?WEBVTT(?:[ \t\r\n]|$)")]
    private static partial Regex Signature();

    // The groups are SubRip's: hours, minutes, seconds and milliseconds, twice. Settings may follow.
    [GeneratedRegex(@"^\s*(?:([0-9]{1,4}):)?([0-5][0-9]):([0-5][0-9])\.([0-9]{3})\s*-->\s*(?:([0-9]{1,4}):)?([0-5][0-9]):([0-5][0-9])\.([0-9]{3})(?![0-9])")]
    private static partial Regex Times();

    // Comments, style sheets and regions.
    [GeneratedRegex(@"^(?:NOTE(?:[ \t]|$)|(?:STYLE|REGION)\s*$)")]
    private static partial Regex NotACue();
}
