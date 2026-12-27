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
            return Json(new CheckResponse(e.Message, [], []));
        }

        var problems = Checks.Run(subtitles, Rules.Parse(rules), cuts);
        return Json(new CheckResponse(null, [.. subtitles.Select(s => new SubtitleResponse(s.Start.TotalSeconds, s.End.TotalSeconds, s.Text))], problems));
    }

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

    private static string Json(CheckResponse response) => JsonSerializer.Serialize(response, ApiJson.Default.CheckResponse);
}

/// <summary>What a check answers: why the file couldn't be read, or its subtitles and their problems.</summary>
internal sealed record CheckResponse(string? Error, IReadOnlyList<SubtitleResponse> Subtitles, IReadOnlyList<Problem> Problems);

/// <summary>A rules file read: why it couldn't be, or its text with every rule written out.</summary>
internal sealed record RulesResponse(string? Error, string? Rules);

/// <summary>A subtitle, its times in seconds.</summary>
internal sealed record SubtitleResponse(double Start, double End, string Text);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true)]
[JsonSerializable(typeof(RulesResponse))]
[JsonSerializable(typeof(CheckResponse))]
internal sealed partial class ApiJson : JsonSerializerContext;
