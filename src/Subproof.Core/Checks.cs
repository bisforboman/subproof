using System.Globalization;
using System.Text.RegularExpressions;

namespace Subproof;

/// <summary>The checks that need only the subtitles, not the video.</summary>
public static partial class Checks
{
    // Files round times to a millisecond, so a length between two of them can be off by one: 2 frames at 24 a second are
    // 83.33 ms, written as 83. What rounding alone explains isn't a problem.
    private const double Rounding = 0.001;

    // Keeps the arithmetic's own error from deciding a value exactly at its limit.
    private const double Epsilon = 1e-9;

    /// <summary>Every problem, by the subtitles' order in the list. The list needn't be in order of time.</summary>
    public static IReadOnlyList<Problem> Run(IReadOnlyList<Subtitle> subtitles, Limits limits)
    {
        ArgumentNullException.ThrowIfNull(subtitles);
        ArgumentNullException.ThrowIfNull(limits);
        if (!(limits.FrameRate > 0) || !double.IsFinite(limits.FrameRate))
            throw new ArgumentOutOfRangeException(nameof(limits), limits.FrameRate, "The frame rate must be above 0.");

        var problems = new List<Problem>();
        for (int i = 0; i < subtitles.Count; i++)
            CheckOne(subtitles[i], i, limits, problems);
        CheckNeighbours(subtitles, limits, problems);
        return [.. problems.OrderBy(p => p.Index)];
    }

    /// <summary>
    /// The characters in each line as a viewer sees them: without tags (&lt;i&gt;, {\an8}) or spaces at the ends, and a
    /// letter with its accents, or an emoji, as one.
    /// </summary>
    public static IReadOnlyList<int> LineLengths(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return [.. Tags().Replace(text, "").Split('\n').Select(line => new StringInfo(line.Trim()).LengthInTextElements)];
    }

    private static void CheckOne(Subtitle subtitle, int index, Limits limits, List<Problem> problems)
    {
        double seconds = (subtitle.End - subtitle.Start).TotalSeconds;
        var lines = LineLengths(subtitle.Text);
        int characters = lines.Sum();

        if (seconds <= 0)
        {
            problems.Add(new Problem(ProblemKind.EndsBeforeItStarts, index, seconds, 0));
        }
        else
        {
            if (characters > (limits.MaxCharactersPerSecond * (seconds + Rounding)) + Epsilon)
                problems.Add(new Problem(ProblemKind.TooFast, index, characters / seconds, limits.MaxCharactersPerSecond));
            if (seconds + Rounding < limits.MinSeconds - Epsilon)
                problems.Add(new Problem(ProblemKind.TooShort, index, seconds, limits.MinSeconds));
            if (seconds - Rounding > limits.MaxSeconds + Epsilon)
                problems.Add(new Problem(ProblemKind.TooLong, index, seconds, limits.MaxSeconds));
        }

        if (lines.Max() > limits.MaxLineLength)
            problems.Add(new Problem(ProblemKind.LineTooLong, index, lines.Max(), limits.MaxLineLength));
        if (lines.Count > limits.MaxLines)
            problems.Add(new Problem(ProblemKind.TooManyLines, index, lines.Count, limits.MaxLines));
    }

    // Each subtitle against the one before it that stays longest, so one that covers several is found with each of them.
    private static void CheckNeighbours(IReadOnlyList<Subtitle> subtitles, Limits limits, List<Problem> problems)
    {
        double minGap = limits.MinGapFrames / limits.FrameRate;
        int? before = null;
        foreach (int i in Enumerable.Range(0, subtitles.Count).Where(i => subtitles[i].End > subtitles[i].Start).OrderBy(i => subtitles[i].Start))
        {
            if (before is int b)
            {
                double gap = (subtitles[i].Start - subtitles[b].End).TotalSeconds;
                if (gap < 0)
                    problems.Add(new Problem(ProblemKind.Overlap, b, -gap, 0, i));
                else if (gap + Rounding < minGap - Epsilon)
                    problems.Add(new Problem(ProblemKind.GapTooSmall, b, gap * limits.FrameRate, limits.MinGapFrames, i));
            }

            if (before is not int longest || subtitles[i].End > subtitles[longest].End)
                before = i;
        }
    }

    [GeneratedRegex(@"</?(?:i|b|u|s|font)(?:\s[^>]*)?>|\{\\[^}]*\}", RegexOptions.IgnoreCase)]
    private static partial Regex Tags();
}
