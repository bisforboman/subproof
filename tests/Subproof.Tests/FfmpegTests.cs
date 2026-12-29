using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace Subproof.Tests;

/// <summary>
/// SubRip as FFmpeg reads it (docs/plan.md): the same, or different on purpose. WebVTT is compared with Chrome's reading
/// instead (tools/page-check): FFmpeg misses cues that browsers show.
/// </summary>
public class FfmpegTests
{
    private const string One = "00:00:01,000 --> 00:00:02,000", Two = "00:00:03,000 --> 00:00:04,000";

    [FfmpegTheory]
    [InlineData($"1\n{One}\nOne\nmore\n\n2\n{Two}\nTwo\n")]
    [InlineData($"\uFEFF1\r\n{One}\r\nOne\r\nmore\r\n\r\n2\r\n{Two}\r\nTwo\r\n")]
    [InlineData($"1\r{One}\rOne\r\r2\r{Two}\rTwo\r")]
    [InlineData($"1\r\n{One}\nOne\r\n\n2\n{Two}\r\nTwo")]
    [InlineData($"\n\n1\n{One}\n<i>One</i> {{\\an8}}& &amp; <b>\n\n\n\n")]
    [InlineData($"1\n{One}\n  One  \n\tmore \n \nand more\n\n2\n{Two}\nTwo\n")]
    [InlineData($"1\n{One}\nOne\u0085a\u2028b\fc\n")]
    [InlineData("1\n00:00:01.000 --> 00:00:02.000 X1:10 X2:20 Y1:1 Y2:2\nOne\n")]
    [InlineData("1\n100:00:01,000 --> 100:00:02,000\nOne\n")]
    [InlineData($"1\n{One}\nOne --> two\n\n2\n{Two}\nTwo\n")]

    // Numbers that repeat, run backwards or have spaces or a blank line around them; text that is a number.
    [InlineData($"1\n{One}\nOne\n\n1\n{Two}\nTwo\n")]
    [InlineData($"9\n{One}\nOne\n\n3\n{Two}\nTwo\n")]
    [InlineData($" 1 \n{One}\nOne\n\n 2\n\n{Two}\nTwo\n")]
    [InlineData($"1\n{One}\n1984\n\n2\n{Two}\nOne\n1984\n")]

    // No blank line between two.
    [InlineData($"1\n{One}\nOne\n2\n{Two}\nTwo\n")]
    [InlineData($"1\n{One}\nOne\n{Two}\nTwo\n")]
    [InlineData($"1\n{One}\nOne\n1984\n2\n{Two}\nTwo\n")]
    public void Reads_the_same(string file)
    {
        Assert.Equal(ByFfmpeg(file), ByUs(file));
        Assert.Empty(SubtitleFile.Unreadable(file));
        Assert.Equal(file, SubtitleFile.Update(file, SubtitleFile.Parse(file)));
    }

    [FfmpegTheory]

    // A blank line in a text is kept, so that it is counted as a line and stays in the file.
    [InlineData($"1\n{One}\nOne\n\nmore\n\n2\n{Two}\nTwo\n", "1000-2000 One\nmore|3000-4000 Two", "1000-2000 One\n\nmore|3000-4000 Two")]
    [InlineData($"1\n{One}\n\nOne\n", "1000-2000 One", "1000-2000 \nOne")]

    // One without text is a problem to report, not one to leave out.
    [InlineData($"1\n{One}\n\n2\n{Two}\nTwo\n", "3000-4000 Two", "1000-2000 |3000-4000 Two")]
    [InlineData($"1\n{One}\n2\n{Two}\nTwo\n", "3000-4000 Two", "1000-2000 |3000-4000 Two")]

    // The file's order is kept, and what is there twice.
    [InlineData($"1\n{Two}\nTwo\n\n2\n{One}\nOne\n", "1000-2000 One|3000-4000 Two", "3000-4000 Two|1000-2000 One")]
    [InlineData($"1\n{One}\nOne\n\n2\n{One}\nOne\n", "1000-2000 One", "1000-2000 One|1000-2000 One")]

    // A line of spaces between two is no text.
    [InlineData($"1\n{One}\nOne\n \n2\n{Two}\nTwo\n", "1000-2000 One\n |3000-4000 Two", "1000-2000 One|3000-4000 Two")]

    // Files it doesn't know as SubRip.
    [InlineData($"{One}\nOne\n", "", "1000-2000 One")]
    [InlineData("1\n00:00:01,000-->00:00:02,000\nOne\n", "", "1000-2000 One")]
    [InlineData($"By someone\n\n1\n{One}\nOne\n", "", "1000-2000 One")]
    [InlineData($"By someone\n1\n{One}\nOne\n", "", "1000-2000 One")]
    public void Reads_otherwise_on_purpose(string file, string ffmpeg, string us)
    {
        Assert.Equal(ffmpeg, ByFfmpeg(file));
        Assert.Equal(us, ByUs(file));
        Assert.Equal(file, SubtitleFile.Update(file, SubtitleFile.Parse(file)));
    }

    // It guesses at these, and 0:0:1,5 becomes 1.005 s. They are said instead, for a person to correct.
    [FfmpegTheory]
    [InlineData("0:0:1,5 --> 0:0:2,50", "1005-2050 Wrong")]
    [InlineData("00:00:01,0000 --> 00:00:02,0000", "1000-2000 Wrong")]
    [InlineData("00:00:01, 000 --> 00:00:02, 000", "1000-2000 Wrong")]
    [InlineData("00:00:61,000 --> 00:00:62,000", "61000-62000 Wrong")]
    [InlineData("-00:00:01,000 --> 00:00:02,000", "1000-2000 Wrong")]
    public void Says_times_that_are_not_as_the_format_has_them(string times, string ffmpeg)
    {
        string file = $"1\n{times}\nWrong\n";
        Assert.Equal(ffmpeg, ByFfmpeg(file));
        Assert.Empty(SubtitleFile.Parse(file));
        Assert.Equal(2, Assert.Single(SubtitleFile.Unreadable(file)).Line);
    }

    private static string ByUs(string file) =>
        string.Join('|', SubtitleFile.Parse(file).Select(s => $"{s.Start.TotalMilliseconds}-{s.End.TotalMilliseconds} {s.Text}"));

    // Its packets: what it read, before it makes anything of the text. Nothing if it doesn't open the file.
    private static string ByFfmpeg(string file)
    {
        string path = Path.Combine(Path.GetTempPath(), $"subproof-{Guid.NewGuid()}.srt");
        File.WriteAllText(path, file);
        try
        {
            using var probe = Process.Start(new ProcessStartInfo("ffprobe", ["-v", "quiet", "-show_packets", "-show_data", "-of", "json", path]) { RedirectStandardOutput = true })!;
            using var read = JsonDocument.Parse(probe.StandardOutput.ReadToEnd());
            probe.WaitForExit();
            return !read.RootElement.TryGetProperty("packets", out var packets) ? "" : string.Join('|', packets.EnumerateArray().Select(p =>
            {
                long start = p.GetProperty("pts").GetInt64();
                return $"{start}-{start + p.GetProperty("duration").GetInt64()} {Data(p.GetProperty("data").GetString()!)}";
            }));
        }
        finally
        {
            File.Delete(path);
        }
    }

    // Lines such as "00000000: 4f6e 650a                                One.".
    private static string Data(string dump) => Encoding.UTF8.GetString(Convert.FromHexString(
        string.Concat(dump.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l[10..49].Replace(" ", "", StringComparison.Ordinal)))));
}

/// <summary>Skipped where there is no ffprobe, but not in CI, where it has to be.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class FfmpegTheoryAttribute : TheoryAttribute
{
    private static readonly bool Missing = Environment.GetEnvironmentVariable("CI") is null
        && !(Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator)
            .Any(folder => File.Exists(Path.Combine(folder, "ffprobe")) || File.Exists(Path.Combine(folder, "ffprobe.exe")));

    public FfmpegTheoryAttribute()
    {
        if (Missing)
            Skip = "Needs FFmpeg's ffprobe on the PATH.";
    }
}
