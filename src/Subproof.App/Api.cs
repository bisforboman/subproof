using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Subproof.App;

/// <summary>What the page calls.</summary>
[SupportedOSPlatform("browser")]
public static partial class Api
{
    /// <summary>
    /// Reads and checks a subtitle file's text under the rules (a rules file's text, which must be a valid one) and against
    /// the cuts and the video's end, in seconds; the end is below 0 when it isn't known. Answers <see cref="CheckResponse"/> as JSON; times are in seconds.
    /// </summary>
    [JSExport]
    public static string Check(string text, string rules, [JSMarshalAs<JSType.Array<JSType.Number>>] double[] cuts, double end)
    {
        var subtitles = SubtitleFile.Parse(text);
        var unreadable = SubtitleFile.Unreadable(text);
        bool vtt = SubtitleFile.IsWebVtt(text);
        string times = vtt ? "00:00:01.000 --> 00:00:02.500" : "00:00:01,000 --> 00:00:02,500";
        if (subtitles.Count == 0 && unreadable.Count > 0)
            return Json(new CheckResponse($"Line {unreadable[0].Line}: expected times such as {times}.", times, [], [], [], []));

        var parsed = Rules.Parse(rules);
        double? last = end < 0 ? null : end;
        Problem[] problems = [.. SubtitleFile.MissingBlankLines(text).Concat(SubtitleFile.OddTimes(text)).Concat(Checks.Run(subtitles, parsed, cuts, last)).OrderBy(p => p.Index)];
        return Json(new CheckResponse(null, times, [.. subtitles.Zip(SubtitleFile.Settings(text), (s, settings) => Response(s) with { Settings = vtt ? settings : null })], problems, [.. problems.Select(p => (p.Kind is ProblemKind.OddTimes or ProblemKind.NoBlankLine ? subtitles[p.Index] : Fixes.For(subtitles, parsed, cuts, p, last)) is Subtitle s ? Response(s) : null)], unreadable));
    }

    /// <summary>The file's text with one subtitle changed; times are in seconds.</summary>
    [JSExport]
    public static string Edit(string text, int index, double start, double end, string words)
    {
        Subtitle[] subtitles = [.. SubtitleFile.Parse(text)];
        subtitles[index] = new Subtitle(TimeSpan.FromMilliseconds(Math.Round(start * 1000)), TimeSpan.FromMilliseconds(Math.Round(end * 1000)), words);
        return SubtitleFile.Update(text, subtitles);
    }

    /// <summary>The file's text with one subtitle's times, the same ones, written in the usual way.</summary>
    [JSExport]
    public static string WriteTimes(string text, int index) => SubtitleFile.WriteOddTimes(text, index);

    /// <summary>The file's text with a blank line before one subtitle.</summary>
    [JSExport]
    public static string AddBlankLine(string text, int index) => SubtitleFile.AddBlankLines(text, index);

    /// <summary>Puts an empty subtitle in at a time, in seconds. Answers <see cref="EditResponse"/> as JSON, as do the next three.</summary>
    [JSExport]
    public static string Add(string text, string rules, double at) =>
        Edits.Add(SubtitleFile.Parse(text), Rules.Parse(rules), at) is var (place, subtitle)
            ? Json(new EditResponse(SubtitleFile.Replace(text, place, 0, [subtitle]), place, null))
            : Json(new EditResponse(null, 0, "No room for a new subtitle there: the next one starts too soon."));

    /// <summary>Splits a subtitle in two; <paramref name="caret"/> and <paramref name="at"/> are below 0 when there is none.</summary>
    [JSExport]
    public static string Split(string text, int index, string rules, [JSMarshalAs<JSType.Array<JSType.Number>>] double[] cuts, int caret, double at) =>
        Edits.Split(SubtitleFile.Parse(text)[index], Rules.Parse(rules), cuts, caret < 0 ? null : caret, at < 0 ? null : at) is var (first, second)
            ? Json(new EditResponse(SubtitleFile.Replace(text, index, 1, [first, second]), index, null))
            : Json(new EditResponse(null, index, "It can't be split: it is one word, or too short."));

    /// <summary>Merges a subtitle with the next one in the file.</summary>
    [JSExport]
    public static string Merge(string text, int index, string rules)
    {
        var subtitles = SubtitleFile.Parse(text);
        return Json(new EditResponse(SubtitleFile.Replace(text, index, 2, [Edits.Merge(subtitles[index], subtitles[index + 1], Rules.Parse(rules))]), index, null));
    }

    /// <summary>Takes a subtitle out. The place answered is the one that follows it, or the last.</summary>
    [JSExport]
    public static string Remove(string text, int index)
    {
        string left = SubtitleFile.Replace(text, index, 1, []);
        return Json(new EditResponse(left, Math.Min(index, SubtitleFile.Parse(left).Count - 1), null));
    }

    /// <summary>The file's text with every problem fixed that has a fix.</summary>
    [JSExport]
    public static string FixAll(string text, string rules, [JSMarshalAs<JSType.Array<JSType.Number>>] double[] cuts, double end) =>
        SubtitleFile.Update(SubtitleFile.AddBlankLines(SubtitleFile.WriteOddTimes(text)), Fixes.All(SubtitleFile.Parse(text), Rules.Parse(rules), cuts, end < 0 ? null : end));

    /// <summary>Reads a rules file's text. Answers <see cref="RulesResponse"/> as JSON.</summary>
    [JSExport]
    public static string ReadRules(string text)
    {
        RulesResponse response;
        try
        {
            response = new RulesResponse(null, Rules.Parse(text).ToJson());
        }
        catch (FormatException e)
        {
            response = new RulesResponse(e.Message, null);
        }

        return JsonSerializer.Serialize(response, ApiJson.Default.RulesResponse);
    }

    private static SubtitleResponse Response(Subtitle s) => new(s.Start.TotalSeconds, s.End.TotalSeconds, s.Text);

    private static string Json(EditResponse response) => JsonSerializer.Serialize(response, ApiJson.Default.EditResponse);

    private static string Json(CheckResponse response) => JsonSerializer.Serialize(response, ApiJson.Default.CheckResponse);
}

/// <summary>
/// What a check answers: why the file couldn't be read, how its format writes times, its subtitles, their problems, for each
/// problem its subtitle as fixed, or null, and the parts that couldn't be read.
/// </summary>
internal sealed record CheckResponse(string? Error, string Times, IReadOnlyList<SubtitleResponse> Subtitles, IReadOnlyList<Problem> Problems, IReadOnlyList<SubtitleResponse?> Fixes, IReadOnlyList<UnreadableBlock> Unreadable);

/// <summary>A file changed: its text and the place to go on from, or why it couldn't be.</summary>
internal sealed record EditResponse(string? Text, int Place, string? Error);

/// <summary>A rules file read: why it couldn't be, or its text with every rule written out.</summary>
internal sealed record RulesResponse(string? Error, string? Rules);

/// <summary>A subtitle, its times in seconds, and where WebVTT places it.</summary>
internal sealed record SubtitleResponse(double Start, double End, string Text, string? Settings = null);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true)]
[JsonSerializable(typeof(RulesResponse))]
[JsonSerializable(typeof(CheckResponse))]
[JsonSerializable(typeof(EditResponse))]
internal sealed partial class ApiJson : JsonSerializerContext;
