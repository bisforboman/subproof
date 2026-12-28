namespace Subproof.Tests;

public class WebVttTests
{
    private const string File =
        "WEBVTT - made up\nKind: captions\n\nSTYLE\n::cue { color: lime }\n\nNOTE by someone\n\n1\n00:01.000 --> 00:02.000 line:0 align:start\n<v Bo>Tom &amp; <i>Jerry</i>\n\nNOTE\ntwo lines\n\n2\n00:03.000 --> 00:04.000\nTwo\n";

    private static Subtitle New(double start, string text) => new(TimeSpan.FromSeconds(start), TimeSpan.FromSeconds(start + 1), text);

    private static string Cue(string text) => $"WEBVTT\n\n00:01.000 --> 00:02.000\n{text}\n";

    [Fact]
    public void Reads_cues_and_passes_over_the_header_styles_and_comments()
    {
        Assert.Equal([New(1, "<v Bo>Tom & <i>Jerry</i>"), New(3, "Two")], SubtitleFile.Parse(File));
        Assert.Equal(["line:0 align:start", ""], SubtitleFile.Settings(File));
        Assert.Empty(SubtitleFile.Unreadable(File));
    }

    [Theory]
    [InlineData("WEBVTT", true)]
    [InlineData("\uFEFFWEBVTT\r\n", true)]
    [InlineData("WEBVTT\ttitle", true)]
    [InlineData("WEBVTTS", false)]
    [InlineData("\nWEBVTT", false)]
    [InlineData("webvtt", false)]
    public void Is_known_by_its_first_word(string text, bool vtt) => Assert.Equal(vtt, SubtitleFile.IsWebVtt(text));

    [Fact]
    public void Reads_times_with_hours_and_right_after_the_header() =>
        Assert.Equal([New(3601, "One")], SubtitleFile.Parse("WEBVTT\n01:00:01.000 --> 01:00:02.000\nOne"));

    [Theory]
    [InlineData("00:01,000 --> 00:02,000\nComma", 3)]
    [InlineData("name\n00:01.00 --> 00:02.000\nTwo digits", 4)]
    [InlineData("00:01.000 --> 00:02.0001\nFour digits", 3)]
    [InlineData("Only text", 3)]
    public void What_a_browser_leaves_out_cannot_be_read(string cue, int line)
    {
        string file = $"WEBVTT\n\n{cue}\n\n00:03.000 --> 00:04.000\nTwo\n";
        Assert.Equal([New(3, "Two")], SubtitleFile.Parse(file));
        Assert.Equal(new UnreadableBlock(line, 0, cue), Assert.Single(SubtitleFile.Unreadable(file)));
    }

    [Fact]
    public void Text_after_a_blank_line_is_not_the_cues()
    {
        const string file = "WEBVTT\n\n00:01.000 --> 00:02.000\nOne\n\nmore\n";
        Assert.Equal([New(1, "One")], SubtitleFile.Parse(file));
        Assert.Equal(new UnreadableBlock(6, 1, "more"), Assert.Single(SubtitleFile.Unreadable(file)));
    }

    [Fact]
    public void Times_right_after_a_text_begin_another() =>
        Assert.Equal([New(1, "One"), New(3, "Two")], SubtitleFile.Parse("WEBVTT\n\n00:01.000 --> 00:02.000\nOne\n00:03.000 --> 00:04.000\nTwo"));

    // As many characters as at the limit of 17 a second, and one more.
    [Theory]
    [InlineData("<v Someone with a name><c.yellow.bg_blue>123456789</c> <00:01.500>&amp;&lt;34567", 0)]
    [InlineData("<v Someone with a name><c.yellow.bg_blue>123456789</c> <00:01.500>&amp;&lt;345678", 1)]
    public void Tags_are_not_counted_and_an_escaped_character_is_one(string text, int problems) =>
        Assert.Equal(problems, Checks.Run(SubtitleFile.Parse(Cue(text)), new Rules()).Count);

    [Fact]
    public void Writes_only_what_differs()
    {
        Assert.Equal(File, SubtitleFile.Update(File, SubtitleFile.Parse(File)));
        Assert.Equal(
            File.Replace("00:02.000", "00:02.500", StringComparison.Ordinal).Replace("\nTwo\n", "\n1 &lt; 2 &amp; <b>3 --&gt; 4</b>\n", StringComparison.Ordinal),
            SubtitleFile.Update(File, [New(1, "<v Bo>Tom & <i>Jerry</i>") with { End = TimeSpan.FromSeconds(2.5) }, New(3, "1 < 2 & <b>3 --> 4</b>")]));
    }

    [Fact]
    public void Writes_hours_from_the_first_hour_and_where_the_file_has_them()
    {
        Assert.Contains("\n01:00:00.000 --> 01:00:01.000\n", SubtitleFile.Update(Cue("One"), [New(3600, "One")]), StringComparison.Ordinal);
        Assert.Contains("\n00:00:05.000 --> 00:00:06.000\n", SubtitleFile.Update("WEBVTT\n\n00:00:01.000 --> 00:00:02.000\nOne\n", [New(5, "One")]), StringComparison.Ordinal);
    }

    [Fact]
    public void Puts_in_and_takes_out_with_numbers_that_follow_and_comments_that_stay()
    {
        string with = SubtitleFile.Replace(File, 1, 0, [New(2.5, "New")]);
        Assert.Equal(File.Replace("\n2\n", "\n2\n00:02.500 --> 00:03.500\nNew\n\n3\n", StringComparison.Ordinal), with);
        Assert.Equal(File, SubtitleFile.Replace(with, 1, 1, []));
        Assert.Contains("NOTE\ntwo lines\n\n1\n00:03.000", SubtitleFile.Replace(File, 0, 1, []), StringComparison.Ordinal);
        Assert.Contains("\n00:01.000 --> 00:02.000 line:0 align:start\nBoth\n\nNOTE\ntwo lines\n", SubtitleFile.Replace(File, 0, 2, [New(1, "Both")]), StringComparison.Ordinal);
        Assert.StartsWith("WEBVTT\n\n00:00:01.000 --> 00:00:02.000\nNew", SubtitleFile.Replace("WEBVTT\n", 0, 0, [New(1, "New")]), StringComparison.Ordinal);
    }

    [Fact]
    public void Names_stay_with_their_cues()
    {
        const string named = "WEBVTT\n\nintro\n00:01.000 --> 00:02.000\nOne\n\n7\n00:03.000 --> 00:04.000\nTwo\n";
        Assert.Equal(
            named.Replace("\nOne\n", "\nA\n\n00:02.000 --> 00:03.000\nB\n", StringComparison.Ordinal),
            SubtitleFile.Replace(named, 0, 1, [New(1, "A"), New(2, "B")]));
    }

    [Fact]
    public void Voices_on_their_own_lines_are_not_joined()
    {
        var one = New(1, "<v Bo>Yes.\nNo, " + new string('a', 40));
        var problem = Checks.Run([one], new Rules { MaxCharactersPerSecond = null })[0];
        Assert.NotNull(Fixes.For([one], new Rules { MaxCharactersPerSecond = null }, [], problem));
        Assert.Null(Fixes.For([one with { Text = one.Text.Replace("\n", "\n<v Al>", StringComparison.Ordinal) }], new Rules { MaxCharactersPerSecond = null }, [], problem));
    }

    [Fact]
    public void A_split_closes_a_voice_or_class_and_opens_it_again()
    {
        var (first, second) = Edits.Split(new Subtitle(TimeSpan.Zero, TimeSpan.FromSeconds(4), "<v Bo><c.loud>Yes\nNo.</c>"), new Rules(), [])!.Value;
        Assert.Equal(("<v Bo><c.loud>Yes</c></v>", "<v Bo><c.loud>No.</c>"), (first.Text, second.Text));
    }
}
