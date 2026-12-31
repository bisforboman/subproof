using System.Text.RegularExpressions;

namespace Subproof;

/// <summary>
/// Fixes that are safe to make without asking: each takes its problem away and neither makes a new one nor makes
/// another worse. Where there is none (a subtitle too fast with no room to stay longer) a person has to decide.
/// </summary>
public static partial class Fixes
{
    /// <summary>
    /// The problem's subtitle (<see cref="Problem.Index"/>) as it would be after the fix, or null if there is none. The cuts and
    /// the end are the ones it was found with.
    /// </summary>
    public static Subtitle? For(IReadOnlyList<Subtitle> subtitles, Rules rules, IReadOnlyList<double> cuts, Problem problem, double? end = null)
    {
        ArgumentNullException.ThrowIfNull(subtitles);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(cuts);
        ArgumentNullException.ThrowIfNull(problem);
        var now = subtitles[problem.Index];
        double gap = rules.Gap;
        var after = problem.Kind switch
        {
            ProblemKind.HangsOverCut or ProblemKind.EndsBeforeCut => now with { End = Down(problem.Cut!.Value - gap) },
            ProblemKind.StartsBeforeCut or ProblemKind.StartsAfterCut => now with { Start = TimeSpan.FromMilliseconds(Math.Round(problem.Cut!.Value * 1000)) },
            ProblemKind.Overlap or ProblemKind.GapTooSmall or ProblemKind.GapToClose => now with { End = Down(subtitles[problem.Next!.Value].Start.TotalSeconds - gap) },
            ProblemKind.AfterTheEnd => now with { End = Down(problem.Limit) },
            ProblemKind.TooShort => now with { End = Up(now.Start.TotalSeconds + problem.Limit) },
            ProblemKind.TooFast => now with { End = Up(now.Start.TotalSeconds + (Checks.LineLengths(now.Text).Sum() / problem.Limit)) },
            ProblemKind.LineTooLong or ProblemKind.TooManyLines => Wrap(now.Text, rules) is string text ? now with { Text = text } : null,
            _ => null,
        };
        if (after is null)
            return null;
        if (IsRight(after))
            return after;

        // One that has to stay longer, and would then end just before a cut or the next subtitle, can go on to the gap
        // before it.
        if (problem.Kind is not (ProblemKind.TooShort or ProblemKind.TooFast))
            return null;
        return new[] { (At: cuts, Limit: rules.CutLimit), (At: subtitles.Select(s => s.Start.TotalSeconds), Limit: rules.CloseGapSeconds) }
            .Select(to => (Next: to.At.Where(at => Down(at - gap) > after.End).DefaultIfEmpty(double.PositiveInfinity).Min(), to.Limit))
            .Where(to => to.Next - after.End.TotalSeconds < to.Limit)
            .Select(to => after with { End = Down(to.Next - gap) })
            .FirstOrDefault(IsRight);

        bool IsRight(Subtitle one) => one.End > one.Start && IsSafe(subtitles, rules, cuts, end, problem, one);
    }

    /// <summary>The subtitles with every problem fixed that has a fix.</summary>
    public static IReadOnlyList<Subtitle> All(IReadOnlyList<Subtitle> subtitles, Rules rules, IReadOnlyList<double> cuts, double? end = null)
    {
        ArgumentNullException.ThrowIfNull(subtitles);
        Subtitle[] fixedOnes = [.. subtitles];

        // Fixing one can make room for another. Every fix leaves fewer problems, so this ends.
        for (bool any = true; any;)
        {
            any = false;
            foreach (var problem in Checks.Run(fixedOnes, rules, cuts, end))
            {
                if (For(fixedOnes, rules, cuts, problem, end) is not Subtitle after)
                    continue;
                fixedOnes[problem.Index] = after;
                any = true;
            }
        }

        return fixedOnes;
    }

    // Checks the subtitle's surroundings as they are and as they would be. Only what is within the gaps' limits of it can have a
    // problem with it, or with one that has; and only a cut within its own limit.
    private static bool IsSafe(IReadOnlyList<Subtitle> subtitles, Rules rules, IReadOnlyList<double> cuts, double? end, Problem problem, Subtitle after)
    {
        var now = subtitles[problem.Index];
        var margin = TimeSpan.FromSeconds(Math.Max(2 * rules.Gap, rules.CloseGapSeconds ?? 0) + 0.01);
        var from = (now.Start < after.Start ? now.Start : after.Start) - margin;
        var to = (now.End > after.End ? now.End : after.End) + margin;
        int[] near = [.. Enumerable.Range(0, subtitles.Count).Where(i => i == problem.Index || (subtitles[i].End >= from && subtitles[i].Start <= to))];
        double beside = rules.CutLimit ?? 0;
        double[] nearCuts = [.. cuts.Where(c => c >= from.TotalSeconds - beside && c <= to.TotalSeconds + beside).Distinct()];

        Dictionary<(ProblemKind Kind, int Index, int? Next, double? Cut), double> Problems(Subtitle one) =>
            Checks.Run([.. near.Select(i => i == problem.Index ? one : subtitles[i])], rules, nearCuts, end)
                .ToDictionary(p => (p.Kind, near[p.Index], p.Next is int n ? near[n] : (int?)null, p.Cut), p => Math.Abs(p.Value - p.Limit));

        var before = Problems(now);
        var left = Problems(after);
        var key = (problem.Kind, problem.Index, problem.Next, problem.Cut);
        return before.ContainsKey(key) && !left.ContainsKey(key)
            && left.All(p => before.TryGetValue(p.Key, out double by) && p.Value <= by + 1e-6);
    }

    // The text on as few lines as it fits on, as even as they get; null if it doesn't fit, or if it is a dialogue, whose
    // lines are each somebody's.
    internal static string? Wrap(string text, Rules rules)
    {
        if (text.Split('\n').Any(line => Dash().IsMatch(line)) || Voice().IsMatch(text))
            return null;
        string[] words = [.. Words().Matches(text).Select(m => m.Value)];
        int[] lengths = [.. words.Select(w => Checks.LineLengths(w).Sum())];
        int longest = rules.MaxLineLength ?? (lengths.Sum() + words.Length);
        int most = rules.MaxLines ?? words.Length;
        for (int lines = rules.MaxLineLength is null ? most : 1; lines <= most; lines++)
        {
            for (int width = 1; width <= longest; width++)
            {
                if (Fill(words, lengths, width) is { } filled && filled.Count <= lines)
                    return string.Join('\n', filled);
            }
        }

        return null;
    }

    private static List<string>? Fill(string[] words, int[] lengths, int width)
    {
        var lines = new List<string>();
        int used = 0;
        for (int i = 0; i < words.Length; i++)
        {
            if (lengths[i] > width)
                return null;
            if (lines.Count > 0 && used + 1 + lengths[i] <= width)
            {
                lines[^1] += " " + words[i];
                used += 1 + lengths[i];
            }
            else
            {
                lines.Add(words[i]);
                used = lengths[i];
            }
        }

        return lines;
    }

    private static TimeSpan Down(double seconds) => TimeSpan.FromMilliseconds(Math.Floor((seconds * 1000) + 1e-6));

    private static TimeSpan Up(double seconds) => TimeSpan.FromMilliseconds(Math.Ceiling((seconds * 1000) - 1e-6));

    // A tag's own spaces (<font color="red">) don't end a word.
    [GeneratedRegex(@"(?:<[^>\n]*>|\{\\[^}\n]*\}|\S)+")]
    internal static partial Regex Words();

    [GeneratedRegex(@"^\s*(?:<[^>]*>|\{\\[^}]*\}|\s)*[-\u2010-\u2015]")]
    private static partial Regex Dash();

    // WebVTT's way to say who speaks, on another line than the first.
    [GeneratedRegex(@"\n\s*<v[\s.]", RegexOptions.IgnoreCase)]
    private static partial Regex Voice();
}
