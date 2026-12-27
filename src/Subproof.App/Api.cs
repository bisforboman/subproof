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
    /// Reads and checks a SubRip file's text under the limits (<see cref="Limits"/> as JSON, the ones left out at their
    /// starting values). Answers <see cref="CheckResponse"/> as JSON; times are in seconds.
    /// </summary>
    [JSExport]
    public static string Check(string text, string limits)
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

        var problems = Checks.Run(subtitles, JsonSerializer.Deserialize(limits, ApiJson.Default.Limits)!);
        return Json(new CheckResponse(null, [.. subtitles.Select(s => new SubtitleResponse(s.Start.TotalSeconds, s.End.TotalSeconds, s.Text))], problems));
    }

    private static string Json(CheckResponse response) => JsonSerializer.Serialize(response, ApiJson.Default.CheckResponse);
}

/// <summary>What a check answers: why the file couldn't be read, or its subtitles and their problems.</summary>
internal sealed record CheckResponse(string? Error, IReadOnlyList<SubtitleResponse> Subtitles, IReadOnlyList<Problem> Problems);

/// <summary>A subtitle, its times in seconds.</summary>
internal sealed record SubtitleResponse(double Start, double End, string Text);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true)]
[JsonSerializable(typeof(Limits))]
[JsonSerializable(typeof(CheckResponse))]
internal sealed partial class ApiJson : JsonSerializerContext;
