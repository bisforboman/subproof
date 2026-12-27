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
        string[] lines = text.TrimStart('\uFEFF').ReplaceLineEndings("\n").Split('\n');
        var subtitles = new List<Subtitle>();
        int i = 0;
        while (true)
        {
            while (i < lines.Length && string.IsNullOrWhiteSpace(lines[i]))
                i++;
            if (i == lines.Length)
                return subtitles;

            if (IsNumber(lines[i]))
                i++;
            var times = i < lines.Length ? Times().Match(lines[i]) : Match.Empty;
            if (!times.Success)
                throw new FormatException(string.Create(CultureInfo.InvariantCulture, $"Line {Math.Min(i + 1, lines.Length)}: expected times such as 00:00:01,000 --> 00:00:02,500."));

            int first = ++i;
            while (i < lines.Length && !string.IsNullOrWhiteSpace(lines[i]))
                i++;
            subtitles.Add(new Subtitle(Time(times, 1), Time(times, 5), string.Join('\n', lines[first..i])));
        }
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
}
