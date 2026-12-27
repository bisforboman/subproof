namespace Subproof.Tests;

public class SubRipTests
{
    private const string TwoSubtitles = "1\n00:00:01,200 --> 00:00:03,600\nThe ferry leaves at six.\n\n2\n00:00:04,000 --> 00:00:06,640\nThen we have\ntwenty minutes.\n";

    private static readonly Subtitle[] Two =
    [
        new(TimeSpan.FromMilliseconds(1200), TimeSpan.FromMilliseconds(3600), "The ferry leaves at six."),
        new(TimeSpan.FromMilliseconds(4000), TimeSpan.FromMilliseconds(6640), "Then we have\ntwenty minutes."),
    ];

    [Fact]
    public void Reads_times_and_text() => Assert.Equal(Two, SubRip.Parse(TwoSubtitles));

    [Fact]
    public void Reads_a_byte_order_mark_and_windows_line_endings() =>
        Assert.Equal(Two, SubRip.Parse("\uFEFF" + TwoSubtitles.Replace("\n", "\r\n", StringComparison.Ordinal)));

    [Fact]
    public void Reads_without_numbers_with_extra_blank_lines_and_no_final_line_ending() =>
        Assert.Equal(Two, SubRip.Parse("\n\n00:00:01,200 --> 00:00:03,600\nThe ferry leaves at six.\n\n\n\n00:00:04,000 --> 00:00:06,640\nThen we have\ntwenty minutes."));

    [Fact]
    public void Reads_full_stops_in_times_and_ignores_positions() =>
        Assert.Equal(Two[0], Assert.Single(SubRip.Parse("1\n00:00:01.200 --> 00:00:03.600 X1:10 X2:20\nThe ferry leaves at six.")));

    [Fact]
    public void Keeps_a_line_of_digits_in_the_text() =>
        Assert.Equal("1984", Assert.Single(SubRip.Parse("1\n00:00:01,000 --> 00:00:02,000\n1984")).Text);

    [Fact]
    public void Keeps_a_subtitle_without_text() =>
        Assert.Equal("", SubRip.Parse("1\n00:00:01,000 --> 00:00:02,000\n\n2\n00:00:03,000 --> 00:00:04,000\nYes.")[0].Text);

    [Fact]
    public void Keeps_times_that_run_backwards()
    {
        var subtitle = Assert.Single(SubRip.Parse("1\n00:00:02,000 --> 00:00:01,000\nBack."));
        Assert.True(subtitle.End < subtitle.Start);
    }

    [Theory]
    [InlineData("")]
    [InlineData("\uFEFF\r\n\r\n")]
    public void An_empty_file_has_no_subtitles(string text) => Assert.Empty(SubRip.Parse(text));

    [Theory]
    [InlineData("not a subtitle", "Line 1:")]
    [InlineData("1\n00:00:01,000 -> 00:00:02,000\nOne dash.", "Line 2:")]
    [InlineData("1\n00:00:01,000 --> 00:00:02,000\nYes.\n\n2\n00:61:00,000 --> 00:62:00,000\nMinutes past 59.", "Line 6:")]
    [InlineData("1", "Line 1:")]
    public void Names_the_line_that_is_not_a_subtitle(string text, string line) =>
        Assert.StartsWith(line, Assert.Throws<FormatException>(() => SubRip.Parse(text)).Message, StringComparison.Ordinal);

    [Fact]
    public void Writing_the_same_subtitles_changes_nothing()
    {
        const string odd = "\r\n7\r\n00:00:01.200 --> 00:00:03.600 X1:10 X2:20\r\nOne \r\n\r\n\r\n0:00:04,000-->0:00:06,640\r\nTwo";
        Assert.Equal(odd, SubRip.Update(odd, SubRip.Parse(odd)));
    }

    [Fact]
    public void Writes_only_what_differs()
    {
        const string file = "7\r\n00:00:01.200 --> 00:00:03.600 X1:10 X2:20\r\nOne\r\n\r\n8\r\n00:00:04.000 --> 00:00:06.640\r\nTwo\r\n";
        Subtitle[] changed = [new(TimeSpan.FromMilliseconds(1200), TimeSpan.FromMilliseconds(3599.6), "One"), new(TimeSpan.FromMilliseconds(4000), TimeSpan.FromMilliseconds(6640), "Two\n\n \nand three\n")];
        Assert.Equal(
            "7\r\n00:00:01,200 --> 00:00:03,600 X1:10 X2:20\r\nOne\r\n\r\n8\r\n00:00:04.000 --> 00:00:06.640\r\nTwo\r\nand three\r\n",
            SubRip.Update(file, changed));
    }

    [Fact]
    public void Writes_hours_above_99_and_never_before_the_start()
    {
        string written = SubRip.Update(TwoSubtitles, [new(TimeSpan.FromSeconds(-1), TimeSpan.FromHours(100), ""), Two[1]]);
        Assert.StartsWith("1\n00:00:00,000 --> 100:00:00,000\n\n2\n", written, StringComparison.Ordinal);
        Assert.Equal(2, SubRip.Parse(written).Count);
    }

    [Fact]
    public void Another_number_of_subtitles_is_refused() => Assert.Throws<ArgumentException>(() => SubRip.Update(TwoSubtitles, [Two[0]]));
}
