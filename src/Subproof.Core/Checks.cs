using System.Globalization;
using System.Text.RegularExpressions;

namespace Subproof;

/// <summary>The checks.</summary>
public static partial class Checks
{
    // Files round times to a millisecond, so a length between two of them can be off by one: 2 frames at 24 a second are
    // 83.33 ms, written as 83. What rounding alone explains isn't a problem.
    private const double Rounding = 0.001;

    // Keeps the arithmetic's own error from deciding a value exactly at its limit.
    private const double Epsilon = 1e-9;

    /// <summary>
    /// Every problem, by the subtitles' order in the list. The list needn't be in order of time, nor the cuts: each the
    /// time, in seconds, of the first frame after it. <paramref name="end"/> is when the video ends, in seconds, if known.
    /// </summary>
    public static IReadOnlyList<Problem> Run(IReadOnlyList<Subtitle> subtitles, Rules rules, IReadOnlyList<double>? cuts = null, double? end = null)
    {
        ArgumentNullException.ThrowIfNull(subtitles);
        ArgumentNullException.ThrowIfNull(rules);
        if (!(rules.FrameRate > 0) || !double.IsFinite(rules.FrameRate))
            throw new ArgumentOutOfRangeException(nameof(rules), rules.FrameRate, "The frame rate must be above 0.");

        var problems = new List<Problem>();
        for (int i = 0; i < subtitles.Count; i++)
        {
            CheckOne(subtitles[i], i, rules, problems);
            if (end is double last && subtitles[i].End.TotalSeconds - Rounding > last + Epsilon)
                problems.Add(new Problem(ProblemKind.AfterTheEnd, i, subtitles[i].End.TotalSeconds, last));
        }

        if (rules.CutFrames is int near && cuts is not null)
            CheckCuts(subtitles, cuts, near, rules.FrameRate, problems);
        CheckNeighbours(subtitles, rules, problems);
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

    private static void CheckOne(Subtitle subtitle, int index, Rules rules, List<Problem> problems)
    {
        double seconds = (subtitle.End - subtitle.Start).TotalSeconds;
        var lines = LineLengths(subtitle.Text);
        int characters = lines.Sum();

        if (characters == 0)
            problems.Add(new Problem(ProblemKind.NoText, index, 0, 0));

        if (seconds <= 0)
        {
            problems.Add(new Problem(ProblemKind.EndsBeforeItStarts, index, seconds, 0));
        }
        else
        {
            if (rules.MaxCharactersPerSecond is double speed && (speed * (seconds + Rounding)) + Epsilon is var room && characters > room)
                problems.Add(new Problem(ProblemKind.TooFast, index, characters / seconds, speed, Excess: room >= 1 ? characters - (int)room : null));
            if (rules.MinSeconds is double shortest && seconds + Rounding < shortest - Epsilon)
                problems.Add(new Problem(ProblemKind.TooShort, index, seconds, shortest));
            if (rules.MaxSeconds is double longest && seconds - Rounding > longest + Epsilon)
                problems.Add(new Problem(ProblemKind.TooLong, index, seconds, longest));
        }

        if (rules.MaxLineLength is int length && lines.Max() > length)
            problems.Add(new Problem(ProblemKind.LineTooLong, index, lines.Max(), length));
        if (rules.MaxLines is int most && lines.Count > most)
            problems.Add(new Problem(ProblemKind.TooManyLines, index, lines.Count, most));
    }

    // A subtitle on screen on both sides of a cut, but only just on one of them. Under half a frame isn't on that side:
    // the file's times and the cut's are rounded.
    private static void CheckCuts(IReadOnlyList<Subtitle> subtitles, IReadOnlyList<double> cuts, int near, double frameRate, List<Problem> problems)
    {
        for (int i = 0; i < subtitles.Count; i++)
        {
            foreach (double cut in cuts)
            {
                double before = (cut - subtitles[i].Start.TotalSeconds) * frameRate;
                double after = (subtitles[i].End.TotalSeconds - cut) * frameRate;
                if (before < 0.5 || after < 0.5)
                    continue;
                if (after < near + 0.5)
                    problems.Add(new Problem(ProblemKind.HangsOverCut, i, after, near, Cut: cut));
                if (before < near + 0.5)
                    problems.Add(new Problem(ProblemKind.StartsBeforeCut, i, before, near, Cut: cut));
            }
        }
    }

    // Each subtitle against the one before it that stays longest, so one that covers several is found with each of them.
    private static void CheckNeighbours(IReadOnlyList<Subtitle> subtitles, Rules rules, List<Problem> problems)
    {
        int minGap = rules.MinGapFrames ?? 0;
        int? before = null;
        foreach (int i in Enumerable.Range(0, subtitles.Count).Where(i => subtitles[i].End > subtitles[i].Start).OrderBy(i => subtitles[i].Start))
        {
            if (before is int b)
            {
                double gap = (subtitles[i].Start - subtitles[b].End).TotalSeconds;
                if (gap < 0)
                    problems.Add(new Problem(ProblemKind.Overlap, b, -gap, 0, i));
                else if (gap + Rounding < (minGap / rules.FrameRate) - Epsilon)
                    problems.Add(new Problem(ProblemKind.GapTooSmall, b, gap * rules.FrameRate, minGap, i));
            }

            if (before is not int longest || subtitles[i].End > subtitles[longest].End)
                before = i;
        }
    }

    // SubRip's and WebVTT's, whose names can have a class (<c.yellow>), and its times inside a text (<00:01.500>).
    [GeneratedRegex(@"</?(?:i|b|u|s|font|c|v|lang|ruby|rt)(?:[\s.][^>]*)?>|<(?:[0-9]+:)?[0-9]{2}:[0-9]{2}\.[0-9]{3}>|\{\\[^}]*\}", RegexOptions.IgnoreCase)]
    internal static partial Regex Tags();
}
