using System.Text.RegularExpressions;

namespace Subproof;

/// <summary>Adding, splitting and merging subtitles, with times and lines that keep to the rules where they can.</summary>
public static partial class Edits
{
    // How long a new subtitle is where there is room, and the least it is where the rules don't say.
    private const double NewSeconds = 2;
    private const double LeastSeconds = 0.5;

    /// <summary>
    /// An empty subtitle from a time, in seconds, or from the gap after the one on screen then; and its place in the
    /// list. Null if the next one leaves no room.
    /// </summary>
    public static (int Place, Subtitle Subtitle)? Add(IReadOnlyList<Subtitle> subtitles, Rules rules, double at)
    {
        ArgumentNullException.ThrowIfNull(subtitles);
        ArgumentNullException.ThrowIfNull(rules);
        double gap = Gap(rules), start = Math.Max(0, at);
        foreach (var s in subtitles.OrderBy(s => s.Start))
        {
            if (s.Start.TotalSeconds <= start)
                start = Math.Max(start, s.End.TotalSeconds + gap);
        }

        double next = subtitles.Select(s => s.Start.TotalSeconds).Where(s => s > start).DefaultIfEmpty(double.PositiveInfinity).Min();
        double end = Math.Min(start + NewSeconds, next - gap);
        if (end - start < (rules.MinSeconds ?? LeastSeconds) - 0.001)
            return null;

        int place = 0;
        while (place < subtitles.Count && subtitles[place].Start.TotalSeconds <= start)
            place++;
        return (place, new Subtitle(Ms(start), Ms(end), ""));
    }

    /// <summary>
    /// The subtitle as two, or null if it is a single word or too short. The text parts at the space nearest
    /// <paramref name="caret"/> when that is inside it, else at a line break, else in the middle. The time parts at
    /// <paramref name="at"/> when that leaves both long enough, else as the text does, and goes to a cut close by.
    /// </summary>
    public static (Subtitle First, Subtitle Second)? Split(Subtitle subtitle, Rules rules, IReadOnlyList<double> cuts, int? caret = null, double? at = null)
    {
        ArgumentNullException.ThrowIfNull(subtitle);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(cuts);
        string text = subtitle.Text;
        Match[] words = [.. Fixes.Words().Matches(text).Cast<Match>()];
        var spaces = new List<(int From, int To, double Share)>();
        double total = words.Sum(w => Letters(w.Value)), read = 0;
        for (int i = 0; i + 1 < words.Length; i++)
        {
            read += Letters(words[i].Value);
            if (read > 0 && read < total)
                spaces.Add((words[i].Index + words[i].Length, words[i + 1].Index, read / total));
        }

        if (spaces.Count == 0)
            return null;
        var breaks = spaces.Where(s => text[s.From..s.To].Contains('\n', StringComparison.Ordinal)).ToList();
        var (from, to, share) = caret is int c && c > 0 && c < text.Length
            ? spaces.MinBy(s => Math.Min(Math.Abs(s.From - c), Math.Abs(s.To - c)))
            : (breaks.Count > 0 ? breaks : spaces).MinBy(s => Math.Abs(s.Share - 0.5));

        double start = subtitle.Start.TotalSeconds, end = subtitle.End.TotalSeconds, least = rules.MinSeconds ?? LeastSeconds;
        double when = at is double a && a - start >= least && end - a >= least ? a : start + ((end - start) * share);
        double near = (rules.CutFrames ?? 0) / rules.FrameRate;
        when = cuts.Where(cut => cut > start && cut < end && Math.Abs(cut - when) <= near).DefaultIfEmpty(when).MinBy(cut => Math.Abs(cut - when));
        var (one, two) = Part(text[..from].TrimEnd(), text[to..]);
        var first = new Subtitle(subtitle.Start, Ms(when - Gap(rules)), one);
        var second = new Subtitle(Ms(when), subtitle.End, two);
        return first.End > first.Start && second.End > second.Start ? (first, second) : null;
    }

    /// <summary>Two subtitles as one, its lines broken again if they don't keep to the rules.</summary>
    public static Subtitle Merge(Subtitle first, Subtitle second, Rules rules)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        ArgumentNullException.ThrowIfNull(rules);
        string placed = Placing().Match(first.Text).Value, rest = second.Text;
        if (placed.Length > 0 && rest.StartsWith(placed, StringComparison.Ordinal))
            rest = rest[placed.Length..];
        string text = Reopened().Replace(string.Join('\n', new[] { first.Text, rest }.Where(t => t.Length > 0)), "\n");
        var lines = Checks.LineLengths(text);
        if (lines.Count > rules.MaxLines || lines.Max() > rules.MaxLineLength)
            text = Fixes.Wrap(text, rules) ?? text;
        return new Subtitle(first.Start < second.Start ? first.Start : second.Start, first.End > second.End ? first.End : second.End, text);
    }

    // A tag open where the text parts is closed there and opened again; a placing at the start ({\an8}) is for both.
    private static (string One, string Two) Part(string one, string two)
    {
        var open = new List<Match>();
        foreach (Match tag in Tag().Matches(one))
        {
            if (tag.Groups[1].Length == 0)
                open.Add(tag);
            else if (open.FindLastIndex(t => t.Groups[2].Value.Equals(tag.Groups[2].Value, StringComparison.OrdinalIgnoreCase)) is >= 0 and int i)
                open.RemoveAt(i);
        }

        string close = string.Concat(open.AsEnumerable().Reverse().Select(t => $"</{t.Groups[2].Value}>"));
        return (one + close, Placing().Match(one).Value + string.Concat(open.Select(t => t.Value)) + two);
    }

    private static int Letters(string text) => Checks.LineLengths(text).Sum();

    private static double Gap(Rules rules) => (rules.MinGapFrames ?? 0) / rules.FrameRate;

    private static TimeSpan Ms(double seconds) => TimeSpan.FromMilliseconds(Math.Round(seconds * 1000));

    [GeneratedRegex(@"<(/?)(i|b|u|s|font|c|v|lang|ruby|rt)(?:[\s.][^>]*)?>", RegexOptions.IgnoreCase)]
    private static partial Regex Tag();

    [GeneratedRegex(@"^(?:\{\\[^}]*\})+")]
    private static partial Regex Placing();

    // Italics that end one line and begin the next.
    [GeneratedRegex(@"</(i|b|u|s)>\n<\1>", RegexOptions.IgnoreCase)]
    private static partial Regex Reopened();
}
