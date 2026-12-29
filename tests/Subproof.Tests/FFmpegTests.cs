using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Subproof.Tests;

/// <summary>
/// The same made-up files read here and by FFmpeg (docs/plan.md). In them, [1], [3] and [5] are times: from that second to
/// the next. A reading is written as each subtitle's start in ms, its length and its text, with " | " between subtitles.
/// </summary>
public class FFmpegTests
{
    [FFmpegTheory]
    [InlineData("1\n[1]\nOne\n\n2\n[3]\nTwo\nlines\n")]
    [InlineData("\uFEFF1\r\n[1]\r\nOne\r\nmore\r\n\r\n2\r\n[3]\r\nTwo")]
    [InlineData("1\r[1]\rOne\rmore\r\r2\r[3]\rTwo\r")]
    [InlineData("1\r\r\n[1]\r\r\nOne\r\r\nmore\r\r\n\r\r\n2\r\r\n[3]\r\r\nTwo\r\r\n")]
    [InlineData("\n\n[1]\nOne\n\n\n\n[3]\nTwo\n")]
    [InlineData("7\n[1]\nOne\n\n7\n[3]\nTwo\n\n 3 \n[5]\nThree\n")]
    [InlineData("1\n\n[1]\nOne\n\n2\n\n[3]\nTwo\n")]
    [InlineData("1\n[1]\nOne\n2\n[3]\nTwo\n3\n[5]\nThree\n")]
    [InlineData("[1]\nOne\n[3]\nTwo\n")]
    [InlineData("[1]\nIn\n1984\n[3]\nTwo\n")]
    [InlineData("1\n[1]\n1984\n\n2\n[3]\nIn\n1984\n\n3\n[5]\nThree\n")]
    [InlineData("1\n[1] X1:10 X2:20\n  <i>One</i> {\\an8} \n")]
    [InlineData("1\n00:00:01.000-->00:00:02.000\nOne\n\n2\n100:00:00,000\t-->\t100:00:01,000\nTwo\n")]
    [InlineData("1\n[1]\nOne --> two\n12:30:15 now\n\n2\n[3]\nTwo\n")]
    [InlineData("1\n[1]\ngo --> there\n10:30:00 is when\nOpen 10:00 -> 18:00\n\n2\n[3]\nTwo\n")]
    [InlineData("1\n[1]\nOne\fmore\u0085and\u2028more\n")]
    [InlineData("WEBVTT\n\n[1]\nOne\n\n[3]\nTwo\nlines\n")]
    [InlineData("\uFEFFWEBVTT - title\r\nKind: captions\r\n\r\nintro\r\n[1] line:0\r\nOne\r\n\r\n2\r\n[3]\r\nTwo")]
    [InlineData("WEBVTT\n\nNOTE by someone\nmore\n\n00:01.000 --> 00:02.000\nOne\n \nmore\n\nNOTE\n\n[3]\n\n[5]\nThree\n")]
    [InlineData("WEBVTT\n\n[1]\nOne\fmore\u0085and\u2028more\n")]
    [InlineData("1\n0:0:1,000 --> 0:0:2,000\nOne\n\n2\n00:00:59,000 --> 00:00:60,000\nTwo\n\n3\n00:61:00,000 --> 00:62:00,000\nThree\n")]
    public void Reads_as_FFmpeg_does(string file)
    {
        file = WithTimes(file);
        Assert.NotEmpty(Here(file));
        Assert.Equal(FFmpeg(file), Here(file));
        Assert.Empty(SubtitleFile.Unreadable(file));
    }

    [FFmpegTheory]

    // A blank line in a text is kept: it is one more line on screen in some players.
    [InlineData("1\n[1]\nOne\n\nmore\n\n2\n[3]\nTwo\n", "1000+1000 One\n\nmore | 3000+1000 Two", "1000+1000 One\nmore | 3000+1000 Two")]
    [InlineData("1\n[1]\nOne\n\ngo --> there\n\n2\n[3]\nTwo\n", "1000+1000 One\n\ngo --> there | 3000+1000 Two", "1000+1000 One\ngo --> there | 3000+1000 Two")]
    [InlineData("1\n[1]\nOne\n\n10:30:00 is when\n\n2\n[3]\nTwo\n", "1000+1000 One\n\n10:30:00 is when | 3000+1000 Two", "1000+1000 One\n10:30:00 is when | 3000+1000 Two")]
    [InlineData("1\n[1]\nOne\n\nOpen 10:00 -> 18:00\n\n2\n[3]\nTwo\n", "1000+1000 One\n\nOpen 10:00 -> 18:00 | 3000+1000 Two", "1000+1000 One\nOpen 10:00 -> 18:00 | 3000+1000 Two")]

    // Spaces alone are a blank line.
    [InlineData("1\n[1]\nOne\n  \n2\n[3]\nTwo\n", "1000+1000 One | 3000+1000 Two", "1000+1000 One\n   | 3000+1000 Two")]

    // A subtitle without text is a problem to show, not to leave out.
    [InlineData("1\n[1]\n\n2\n[3]\nTwo\n", "1000+1000  | 3000+1000 Two", "3000+1000 Two")]
    [InlineData("1\n[1]\n2\n[3]\nTwo\n", "1000+1000  | 3000+1000 Two", "3000+1000 Two")]
    [InlineData("[1]\n1984\n\n[3]\nTwo\n", "1000+1000 1984 | 3000+1000 Two", "3000+1000 Two")]

    // Times and order are kept as written.
    [InlineData("1\n00:00:02,000 --> 00:00:01,000\nOne\n\n2\n[3]\nTwo\n", "2000-1000 One | 3000+1000 Two", "2000+1000 One | 3000+1000 Two")]
    [InlineData("1\n[3]\nTwo\n\n2\n[1]\nOne\n", "3000+1000 Two | 1000+1000 One", "1000+1000 One | 3000+1000 Two")]

    // A byte order mark in the middle, from files put together, isn't text.
    [InlineData("1\n[1]\nOne\n\n\uFEFF1\n[3]\nTwo\n", "1000+1000 One | 3000+1000 Two", "1000+1000 One\n\uFEFF1 | 3000+1000 Two")]

    // WebVTT is read as browsers do: characters by their names, and an arrow begins the next cue.
    [InlineData("WEBVTT\n\n[1]\nA &amp; B\n", "1000+1000 A & B", "1000+1000 A &amp; B")]
    [InlineData("WEBVTT\n\n[1]\nOne\n[3]\nTwo\n", "1000+1000 One | 3000+1000 Two", "1000+1000 One\n00:00:03.000 --> 00:00:04.000\nTwo")]
    public void Reads_otherwise_than_FFmpeg_on_purpose(string file, string here, string ffmpeg)
    {
        file = WithTimes(file);
        Assert.Equal(here, Here(file));
        Assert.Equal(ffmpeg, FFmpeg(file));
        Assert.Empty(SubtitleFile.Unreadable(file));
    }

    // FFmpeg guesses, or takes it for the text of the subtitle before.
    [FFmpegTheory]
    [InlineData("1\n[1]\nOne\n\n2\n00:00:03,000 -> 00:00:04,000\nTwo\n", "1000+1000 One", "1000+1000 One\n2\n00:00:03,000 -> 00:00:04,000\nTwo", "2\n00:00:03,000 -> 00:00:04,000\nTwo")]
    [InlineData("1\n[1]\nOne\n\n2.\n[3]\nTwo\n", "1000+1000 One | 3000+1000 Two", "1000+1000 One | 3000+1000 Two", "2.")]
    [InlineData("1\n[1]\nOne\n\n#2\n[3]\nTwo\n", "1000+1000 One | 3000+1000 Two", "1000+1000 One\n#2 | 3000+1000 Two", "#2")]
    [InlineData("By someone\n\n1\n[1]\nOne\n", "1000+1000 One", "1000+1000 One", "By someone")]
    [InlineData("1\n00:00:01,5 --> 00:00:02,5\nOne\n", "", "1005+1000 One", "1\n00:00:01,5 --> 00:00:02,5\nOne")]
    [InlineData("WEBVTT\n\n[1]\nOne\n\nmore\n", "1000+1000 One", "1000+1000 One", "more")]
    public void Says_what_it_cannot_read_where_FFmpeg_does_not(string file, string here, string ffmpeg, string unreadable)
    {
        file = WithTimes(file);
        Assert.Equal(here, Here(file));
        Assert.Equal(ffmpeg, FFmpeg(file));
        Assert.Equal(unreadable, Assert.Single(SubtitleFile.Unreadable(file)).Text);
    }

    private static string WithTimes(string file)
    {
        string point = SubtitleFile.IsWebVtt(file) ? "." : ",";
        foreach (int second in (int[])[1, 3, 5])
            file = file.Replace($"[{second}]", $"00:00:0{second}{point}000 --> 00:00:0{second + 1}{point}000", StringComparison.Ordinal);
        return file;
    }

    private static string Here(string file) =>
        string.Join(" | ", SubtitleFile.Parse(file).Select(s => Reading((long)s.Start.TotalMilliseconds, (long)(s.End - s.Start).TotalMilliseconds, s.Text)));

    private static string Reading(long start, long length, string text) => string.Create(CultureInfo.InvariantCulture, $"{start}{length:+0;-0;+0} {text}");

    // The packets as FFmpeg's reader gives them, before any decoding of their text.
    private static string FFmpeg(string file)
    {
        var start = new ProcessStartInfo("ffprobe", ["-v", "error", "-f", SubtitleFile.IsWebVtt(file) ? "webvtt" : "srt", "-show_packets", "-show_data", "-of", "json", "-i", "-"])
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
        };
        using var process = Process.Start(start)!;
        process.StandardInput.BaseStream.Write(new UTF8Encoding(false).GetBytes(file));
        process.StandardInput.Close();
        using var json = JsonDocument.Parse(process.StandardOutput.ReadToEnd());
        process.WaitForExit();
        return string.Join(" | ", json.RootElement.GetProperty("packets").EnumerateArray()
            .Select(p => Reading(p.GetProperty("pts").GetInt64(), p.GetProperty("duration").GetInt64(), Text(p.GetProperty("data").GetString()!))));
    }

    // Lines such as "00000000: 4f6e 65                                  One".
    private static string Text(string dump) => Encoding.UTF8.GetString(
        [.. dump.Split('\n', StringSplitOptions.RemoveEmptyEntries).SelectMany(l => Convert.FromHexString(l[10..49].Replace(" ", "", StringComparison.Ordinal)))]);
}

/// <summary>Skipped where there is no ffprobe, but never in CI.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class FFmpegTheoryAttribute : TheoryAttribute
{
    public FFmpegTheoryAttribute()
    {
        string[] names = ["ffprobe", "ffprobe.exe"];
        bool there = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator).Any(folder => names.Any(n => File.Exists(Path.Combine(folder, n))));
        if (!there && Environment.GetEnvironmentVariable("CI") is null)
            Skip = "Needs ffprobe, a part of FFmpeg, on the PATH.";
    }
}
