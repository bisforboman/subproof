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
    /// Reads and checks a SubRip file's text under the rules (a rules file's text, which must be a valid one) and against
    /// the cuts, in seconds. Answers <see cref="CheckResponse"/> as JSON; times are in seconds.
    /// </summary>
    [JSExport]
    public static string Check(string text, string rules, [JSMarshalAs<JSType.Array<JSType.Number>>] double[] cuts)
    {
        IReadOnlyList<Subtitle> subtitles;
        try
        {
            subtitles = SubRip.Parse(text);
        }
        catch (FormatException e)
        {
            return Json(new CheckResponse(e.Message, [], [], []));
        }

        var parsed = Rules.Parse(rules);
        var problems = Checks.Run(subtitles, parsed, cuts);
        return Json(new CheckResponse(null, [.. subtitles.Select(Response)], problems, [.. problems.Select(p => Fixes.For(subtitles, parsed, cuts, p) is Subtitle s ? Response(s) : null)]));
    }

    /// <summary>The file's text with one subtitle changed; times are in seconds.</summary>
    [JSExport]
    public static string Edit(string text, int index, double start, double end, string words)
    {
        Subtitle[] subtitles = [.. SubRip.Parse(text)];
        subtitles[index] = new Subtitle(TimeSpan.FromMilliseconds(Math.Round(start * 1000)), TimeSpan.FromMilliseconds(Math.Round(end * 1000)), words);
        return SubRip.Update(text, subtitles);
    }

    /// <summary>The file's text with every problem fixed that has a fix.</summary>
    [JSExport]
    public static string FixAll(string text, string rules, [JSMarshalAs<JSType.Array<JSType.Number>>] double[] cuts) =>
        SubRip.Update(text, Fixes.All(SubRip.Parse(text), Rules.Parse(rules), cuts));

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

    private static string Json(CheckResponse response) => JsonSerializer.Serialize(response, ApiJson.Default.CheckResponse);
}

/// <summary>
/// What a check answers: why the file couldn't be read, or its subtitles, their problems and for each
/// problem its subtitle as fixed, or null.
/// </summary>
internal sealed record CheckResponse(string? Error, IReadOnlyList<SubtitleResponse> Subtitles, IReadOnlyList<Problem> Problems, IReadOnlyList<SubtitleResponse?> Fixes);

/// <summary>A rules file read: why it couldn't be, or its text with every rule written out.</summary>
internal sealed record RulesResponse(string? Error, string? Rules);

/// <summary>A subtitle, its times in seconds.</summary>
internal sealed record SubtitleResponse(double Start, double End, string Text);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true)]
[JsonSerializable(typeof(RulesResponse))]
[JsonSerializable(typeof(CheckResponse))]
internal sealed partial class ApiJson : JsonSerializerContext;
