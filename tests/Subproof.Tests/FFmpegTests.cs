using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Subproof.Tests;

/// <summary>
/// <see cref="SubRip.Parse"/> against FFmpeg's reading of the same files; needs ffprobe on the PATH. What differs on
/// purpose is evened out or left out here: FFmpeg drops subtitles without text and lines that are empty, keeps
/// lines of only spaces at a text's end, reads times that aren't written as they should be (",5" as 5 ms), gives a
/// subtitle that ends before it starts another end, and takes times it can't read for text.
/// </summary>
public class FFmpegTests
{
    [Theory]
    [InlineData("1\n00:00:01,000 --> 00:00:02,000\nOne\n\nmore\n\n2\n00:00:03,000 --> 00:00:04,000\nTwo\n")]
    [InlineData("1\n00:00:01,000 --> 00:00:02,000\nOne\n1984\n2\n00:00:03,000 --> 00:00:04,000\nTwo\n")]
    [InlineData("00:00:01,000 --> 00:00:02,000\nOne\n00:00:03,000 --> 00:00:04,000\nTwo")]
    [InlineData("1\n00:00:01,000 --> 00:00:02,000\nOne\n\nabc\n00:00:03,000 --> 00:00:04,000\nTwo\n")]
    [InlineData("-1\n00:00:01,000 --> 00:00:02,000\nOne\n\n0\n00:00:03,000 --> 00:00:04,000\nTwo\n")]
    [InlineData("9\n00:00:03,000 --> 00:00:04,000\nTwo\n\n9\n00:00:01,000 --> 00:00:02,000\nOne\n")]
    [InlineData("1\n00:00:01,000 --> 00:00:02,000\nOne\n\n2\n2\n00:00:03,000 --> 00:00:04,000\nTwo\n\n3\n")]
    [InlineData("By someone\n\n1\n00:00:01.000-->00:00:02.000 X1:1 X2:2\n  <i>go --> there</i> \n")]
    [InlineData("1\n100:00:01,000 --> 100:00:02,000 {\\an8}\n{\\an8}10:30:00 is when\n\n\n\n10:30:00\n")]
    [InlineData("\uFEFF1\r\n00:00:01,000 --> 00:00:02,000\r\nÅr\u2028x\u0085y\r\n\r\n2\r\n00:00:03,000 --> 00:00:04,000\r\nTwo\r\n")]
    [InlineData("1\r00:00:01,000 --> 00:00:02,000\rOne\r\r2\r00:00:03,000 --> 00:00:04,000\rTwo\r")]
    public void Reads_what_FFmpeg_reads(string file) => Compare(file);

    /// <summary>Made-up files put together at random, the same ones each time, from what makes readers differ.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Reads_random_files_as_FFmpeg_does(int seed)
    {
        // Not for security: the same files each time.
        var random = new Random(seed);
        for (int i = 0; i < 15; i++)
        {
            var file = new StringBuilder("1\n00:00:00,100 --> 00:00:00,900\nStart\n");
            for (int n = 2; n < 12; n++)
            {
                // A text whose last line is digits, then a blank line and times without a number: Subproof keeps the
                // digits as text and FFmpeg doesn't, so what has no blank line or no number is never both.
                file.Append(random.Next(5) switch { 0 => "", 1 => $"{n}\n", 2 => $"\n{n}\n\n", 3 => "\n\n", _ => $"\n{n}\n" });
                file.Append(CultureInfo.InvariantCulture, $"00:00:{n:00},000 --> 00:00:{n:00},500\n");
                for (int line = random.Next(5); line > 0; line--)
                    file.Append(random.GetItems(["Yes.\n", "- No.\n", "1984\nor so\n", "\nMore.\n", "\n\n7\nof them\n"], 1)[0]);
            }

            Compare(file.ToString());
        }
    }

    private static void Compare(string file)
    {
        var ours = SubRip.Parse(file)
            .Select(s => (Start: s.Start.TotalMilliseconds, End: s.End.TotalMilliseconds, Text: string.Join('\n', s.Text.Split('\n').Where(l => l.Length > 0))))
            .Where(s => s.Text.Length > 0)
            .OrderBy(s => s.Start);
        Assert.Equal(FFmpeg(file), ours);
    }

    private static List<(double Start, double End, string Text)> FFmpeg(string file)
    {
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, file);
            using var probe = Process.Start(new ProcessStartInfo("ffprobe", ["-v", "error", "-f", "srt", "-show_entries", "packet=pts,duration,data", "-show_data", "-of", "json", path])
            {
                RedirectStandardOutput = true,
            })!;
            using var read = JsonDocument.Parse(probe.StandardOutput.ReadToEnd());
            probe.WaitForExit();
            Assert.Equal(0, probe.ExitCode);
            return [.. read.RootElement.GetProperty("packets").EnumerateArray().Select(p =>
            {
                double start = p.GetProperty("pts").GetDouble();
                return (start, start + p.GetProperty("duration").GetDouble(), Text(p.GetProperty("data").GetString()!));
            })];
        }
        finally
        {
            File.Delete(path);
        }
    }

    // A dump's line: "00000000: 4f6e 650a 6d6f 7265                      One.more".
    private static string Text(string dump) =>
        Encoding.UTF8.GetString(Convert.FromHexString(string.Concat(dump.Split('\n').Where(l => l.Length > 10).Select(l => l[10..49])).Replace(" ", "", StringComparison.Ordinal)));
}
