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

        if (rules.CutLimit is double near && cuts is not null)
            CheckCuts(subtitles, cuts, near, rules, problems);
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

    // A subtitle that crosses a cut is on screen long enough on both sides of it; one that doesn't starts on it or well
    // after, and ends the gap before it or well before. Under half a frame is no distance: the file's times and the
    // cut's are rounded.
    private static void CheckCuts(IReadOnlyList<Subtitle> subtitles, IReadOnlyList<double> cuts, double limit, Rules rules, List<Problem> problems)
    {
        double half = 0.5 / rules.FrameRate;
        bool IsNear(double seconds) => seconds + Rounding < limit - Epsilon;

        for (int i = 0; i < subtitles.Count; i++)
        {
            double start = subtitles[i].Start.TotalSeconds, end = subtitles[i].End.TotalSeconds;
            if (end <= start)
                continue;

            // The cut it starts on or after, and the one it ends on or before.
            double last = double.NegativeInfinity, next = double.PositiveInfinity;
            foreach (double cut in cuts)
            {
                double before = cut - start, after = end - cut;
                if (before < half)
                    last = Math.Max(last, cut);
                if (after < half)
                    next = Math.Min(next, cut);
                if (before < half || after < half)
                    continue;
                if (IsNear(after))
                    problems.Add(new Problem(ProblemKind.HangsOverCut, i, after, limit, Cut: cut));
                if (IsNear(before))
                    problems.Add(new Problem(ProblemKind.StartsBeforeCut, i, before, limit, Cut: cut));
            }

            if (start - last >= half && IsNear(start - last))
                problems.Add(new Problem(ProblemKind.StartsAfterCut, i, start - last, limit, Cut: last));
            if (next - end >= rules.Gap + half && IsNear(next - end))
                problems.Add(new Problem(ProblemKind.EndsBeforeCut, i, next - end, limit, Cut: next));
        }
    }

    // Each subtitle against the one before it that stays longest, so one that covers several is found with each of them.
    private static void CheckNeighbours(IReadOnlyList<Subtitle> subtitles, Rules rules, List<Problem> problems)
    {
        int minGap = rules.MinGapFrames ?? 0;
        double half = 0.5 / rules.FrameRate;
        var toCut = problems.Where(p => p.Kind is ProblemKind.EndsBeforeCut or ProblemKind.StartsAfterCut).ToDictionary(p => (p.Kind, p.Index), p => p.Cut!.Value);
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
                else if (rules.CloseGapSeconds is double shortest && gap >= rules.Gap + half && gap + Rounding < shortest - Epsilon && !GoesToCut(b, i))
                    problems.Add(new Problem(ProblemKind.GapToClose, b, gap, shortest, i));
            }

            if (before is not int longest || subtitles[i].End > subtitles[longest].End)
                before = i;
        }

        // A cut in the gap that one of them is to go to: then that is the problem, and closes the gap too.
        bool GoesToCut(int first, int second) =>
            (toCut.TryGetValue((ProblemKind.EndsBeforeCut, first), out double next) && next < subtitles[second].Start.TotalSeconds + half)
            || (toCut.TryGetValue((ProblemKind.StartsAfterCut, second), out double last) && last > subtitles[first].End.TotalSeconds - half);
    }

    // SubRip's and WebVTT's, whose names can have a class (<c.yellow>), and its times inside a text (<00:01.500>).
    [GeneratedRegex(@"</?(?:i|b|u|s|font|c|v|lang|ruby|rt)(?:[\s.][^>]*)?>|<(?:[0-9]+:)?[0-9]{2}:[0-9]{2}\.[0-9]{3}>|\{\\[^}]*\}", RegexOptions.IgnoreCase)]
    internal static partial Regex Tags();
}
