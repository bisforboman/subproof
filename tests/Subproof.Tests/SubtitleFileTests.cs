namespace Subproof.Tests;

public class SubtitleFileTests
{
    private const string TwoSubtitles = "1\n00:00:01,200 --> 00:00:03,600\nThe ferry leaves at six.\n\n2\n00:00:04,000 --> 00:00:06,640\nThen we have\ntwenty minutes.\n";

    private static readonly Subtitle[] Two =
    [
        new(TimeSpan.FromMilliseconds(1200), TimeSpan.FromMilliseconds(3600), "The ferry leaves at six."),
        new(TimeSpan.FromMilliseconds(4000), TimeSpan.FromMilliseconds(6640), "Then we have\ntwenty minutes."),
    ];

    [Fact]
    public void Reads_times_and_text() => Assert.Equal(Two, SubtitleFile.Parse(TwoSubtitles));

    [Fact]
    public void Reads_a_byte_order_mark_and_windows_line_endings() =>
        Assert.Equal(Two, SubtitleFile.Parse("\uFEFF" + TwoSubtitles.Replace("\n", "\r\n", StringComparison.Ordinal)));

    [Fact]
    public void Reads_without_numbers_with_extra_blank_lines_and_no_final_line_ending() =>
        Assert.Equal(Two, SubtitleFile.Parse("\n\n00:00:01,200 --> 00:00:03,600\nThe ferry leaves at six.\n\n\n\n00:00:04,000 --> 00:00:06,640\nThen we have\ntwenty minutes."));

    [Fact]
    public void Reads_full_stops_in_times_and_ignores_positions() =>
        Assert.Equal(Two[0], Assert.Single(SubtitleFile.Parse("1\n00:00:01.200 --> 00:00:03.600 X1:10 X2:20\nThe ferry leaves at six.")));

    [Fact]
    public void Keeps_a_line_of_digits_in_the_text() =>
        Assert.Equal("1984", Assert.Single(SubtitleFile.Parse("1\n00:00:01,000 --> 00:00:02,000\n1984")).Text);

    [Fact]
    public void Keeps_a_subtitle_without_text() =>
        Assert.Equal("", SubtitleFile.Parse("1\n00:00:01,000 --> 00:00:02,000\n\n2\n00:00:03,000 --> 00:00:04,000\nYes.")[0].Text);

    [Fact]
    public void Keeps_times_that_run_backwards()
    {
        var subtitle = Assert.Single(SubtitleFile.Parse("1\n00:00:02,000 --> 00:00:01,000\nBack."));
        Assert.True(subtitle.End < subtitle.Start);
    }

    [Theory]
    [InlineData("")]
    [InlineData("\uFEFF\r\n\r\n")]
    public void An_empty_file_has_no_subtitles(string text) => Assert.Empty(SubtitleFile.Parse(text));

    [Theory]
    [InlineData("not a subtitle", "Line 1:")]
    [InlineData("1\n00:00:01,000 -> 00:00:02,000\nOne dash.", "Line 2:")]
    [InlineData("1\n00:00:01,000 --> 00:00:02,000\nYes.\n\n2\n00:00:03,00 --> 00:00:04,000\nTwo digits.", "Line 6:")]
    [InlineData("1", "Line 1:")]
    public void Names_the_line_that_is_not_a_subtitle(string text, string line) =>
        Assert.Equal(line, $"Line {Assert.Single(SubtitleFile.Unreadable(text)).Line}:");

    private const string Broken = "1\n00:00:01,000 --> 00:00:02,000\nOne\n\n2\n00:00:03,000 -> 00:00:04,000\nTwo\n\nmore\n\n3\n00:00:05,000 --> 00:00:06,000\nThree\n";

    [Theory]
    [InlineData("One\n\nmore", "One\n\nmore")]
    [InlineData("One\n\n \n\nmore\n\nand more", "One\n\n \n\nmore\n\nand more")]
    [InlineData("\nOne", "\nOne")]
    [InlineData("One\n\n1984", "One\n\n1984")]
    [InlineData("One\n\n1984\nmore", "One\n\n1984\nmore")]
    [InlineData("One\n\n", "One")]
    public void Keeps_text_after_a_blank_line(string written, string read)
    {
        string file = $"1\n00:00:01,000 --> 00:00:02,000\n{written}\n\n2\n00:00:03,000 --> 00:00:04,000\nTwo\n";
        Assert.Equal([New(1, read), New(3, "Two")], SubtitleFile.Parse(file));
        Assert.Empty(SubtitleFile.Unreadable(file));
        Assert.Equal(file, SubtitleFile.Update(file, SubtitleFile.Parse(file)));
    }

    [Theory]
    [InlineData("00:00:03,000 -> 00:00:04,000")]
    [InlineData("00:00:03,000 \u2192 00:00:04,000")]
    [InlineData("00:00:03,000 00:00:04,000")]
    [InlineData("00:03,000 --> 00:04,000")]
    [InlineData("00:03 --> 00:04")]
    [InlineData("00:00:03,5 --> 00:00:04,5")]
    [InlineData("x --> 00:00:04,000")]
    public void Times_that_cannot_be_read_are_not_taken_for_text(string times)
    {
        foreach (string blank in (string[])["", "\n"])
        {
            foreach (string number in (string[])["", "2\n"])
            {
                string file = $"1\n00:00:01,000 --> 00:00:02,000\nOne\n{blank}{number}{times}\nTwo\n";
                Assert.Equal([New(1, "One")], SubtitleFile.Parse(file));
                Assert.Equal($"{number}{times}\nTwo", Assert.Single(SubtitleFile.Unreadable(file)).Text);
                Assert.Equal(file, SubtitleFile.Update(file, SubtitleFile.Parse(file)));
            }
        }
    }

    [Fact]
    public void Reads_a_blank_line_between_the_number_and_the_times() =>
        Assert.Equal([New(1, "One"), New(3, "Two")], SubtitleFile.Parse("1\n00:00:01,000 --> 00:00:02,000\nOne\n\n2\n\n00:00:03,000 --> 00:00:04,000\nTwo\n"));

    // Just inside and just outside the usual way.
    [Theory]
    [InlineData("00:59:59,000 --> 01:00:00,000", null)]
    [InlineData("100:00:00.000-->100:00:01.000 X1:10", null)]
    [InlineData("00:59:60,000 --> 01:00:01,000", "01:00:00,000 --> 01:00:01,000")]
    [InlineData("00:60:00,000 --> 01:00:01,000", "01:00:00,000 --> 01:00:01,000")]
    [InlineData("00:59:59,000 --> 00:59:60,000", "00:59:59,000 --> 01:00:00,000")]
    [InlineData("0:00:01,000 --> 00:00:02,000", "00:00:01,000 --> 00:00:02,000")]
    [InlineData("00:0:01,000 --> 00:00:02,000", "00:00:01,000 --> 00:00:02,000")]
    [InlineData("00:00:01.000 --> 0:0:2.000 X1:10", "00:00:01,000 --> 00:00:02,000 X1:10")]
    public void Reads_odd_times_and_writes_them_in_the_usual_way(string times, string? usual)
    {
        string file = $"1\r\n{times}\r\nOne\r\n\r\n2\r\n0:0:99,000 --> 0:1:40,000\r\nTwo\r\n", first = file.Replace(times, usual ?? times, StringComparison.Ordinal);
        Assert.Empty(SubtitleFile.Unreadable(file));
        Assert.Equal(usual is null ? [1] : [0, 1], SubtitleFile.OddTimes(file).Select(p => p.Index));
        Assert.Equal(first, SubtitleFile.WriteOddTimes(file, 0));
        string all = SubtitleFile.WriteOddTimes(file);
        Assert.Equal(first.Replace("0:0:99,000 --> 0:1:40,000", "00:01:39,000 --> 00:01:40,000", StringComparison.Ordinal), all);
        Assert.Equal(SubtitleFile.Parse(file), SubtitleFile.Parse(all));
        Assert.Empty(SubtitleFile.OddTimes(all));
        Assert.Equal(file, SubtitleFile.Update(file, SubtitleFile.Parse(file)));
    }

    [Fact]
    public void WebVtt_has_no_odd_times()
    {
        const string file = "WEBVTT\n\n1:00:01.000 --> 1:00:02.000\nOne\n\n00:00:60.000 --> 00:01:01.000\nTwo\n";
        Assert.Empty(SubtitleFile.OddTimes(file));
        Assert.Equal(file, SubtitleFile.WriteOddTimes(file));
        Assert.Single(SubtitleFile.Unreadable(file));
    }

    private const string Close = "1\n00:00:01,000 --> 00:00:02,000\nOne\n2\n00:00:03,000 --> 00:00:04,000\nTwo\n";

    [Fact]
    public void Edits_subtitles_without_a_blank_line_between_them()
    {
        Assert.Equal([New(1, "One"), New(3, "Two")], SubtitleFile.Parse(Close));
        Assert.Equal(Close, SubtitleFile.Update(Close, SubtitleFile.Parse(Close)));
        Assert.Equal(Close.Replace("One", "One\nmore", StringComparison.Ordinal), SubtitleFile.Update(Close, [New(1, "One\nmore"), New(3, "Two")]));
        Assert.Equal("1\n00:00:03,000 --> 00:00:04,000\nTwo\n", SubtitleFile.Replace(Close, 0, 1, []));
        Assert.Equal(
            "1\n00:00:01,000 --> 00:00:02,000\nOne\n\n2\n00:00:02,000 --> 00:00:03,000\nNew\n\n3\n00:00:03,000 --> 00:00:04,000\nTwo\n",
            SubtitleFile.Replace(Close, 1, 0, [New(2, "New")]));
    }

    [Theory]
    [InlineData("1\r\n[1]\r\nOne\r\n2\r\n[3]\r\nTwo\r\n3\r\n[5]\r\nThree\r\n", new[] { 1, 2 }, "1\r\n[1]\r\nOne\r\n2\r\n[3]\r\nTwo\r\n\r\n3\r\n[5]\r\nThree\r\n", "1\r\n[1]\r\nOne\r\n\r\n2\r\n[3]\r\nTwo\r\n\r\n3\r\n[5]\r\nThree\r\n")]
    [InlineData("[1]\n[3]\nTwo\n\n[5]\nThree", new[] { 1 }, "[1]\n[3]\nTwo\n\n[5]\nThree", "[1]\n\n[3]\nTwo\n\n[5]\nThree")]
    [InlineData("1\n[1]\nOne\n\n2\n[3]\nTwo\n \n3\n[5]\nThree\n", new int[0], null, null)]
    [InlineData("\uFEFF1\n[1]\nOne\n\n2\n\n[3]\nTwo\n\n\n\n3\n[5]\nThree\n", new int[0], null, null)]
    [InlineData("WEBVTT\n[1]\nOne\n[3]\nTwo\n[5]\nThree\n", new int[0], null, null)]
    public void Finds_a_missing_blank_line_and_puts_it_in(string file, int[] places, string? third, string? all)
    {
        string Times(string text) => new[] { 1, 3, 5 }.Aggregate(text, (t, s) => t.Replace($"[{s}]", $"00:00:0{s}.000 --> 00:00:0{s + 1}.000", StringComparison.Ordinal));
        file = Times(file);
        Assert.Equal(places, SubtitleFile.MissingBlankLines(file).Select(p => p.Index));
        Assert.Equal(third is null ? file : Times(third), SubtitleFile.AddBlankLines(file, 2));
        string added = SubtitleFile.AddBlankLines(file);
        Assert.Equal(all is null ? file : Times(all), added);
        Assert.Empty(SubtitleFile.MissingBlankLines(added));
        Assert.Equal(3, SubtitleFile.Parse(file).Count);
        Assert.Equal(SubtitleFile.Parse(file), SubtitleFile.Parse(added));
    }

    [Fact]
    public void Doubled_line_endings_are_one_and_are_kept()
    {
        string file = TwoSubtitles.Replace("\n", "\r\r\n", StringComparison.Ordinal);
        Assert.Equal(Two, SubtitleFile.Parse(file));
        Assert.Equal(file, SubtitleFile.Update(file, Two));
        Assert.Equal(file.Replace("six.", "six.\r\r\nmore", StringComparison.Ordinal), SubtitleFile.Update(file, [Two[0] with { Text = "The ferry leaves at six.\nmore" }, Two[1]]));
    }

    [Fact]
    public void Changing_the_times_keeps_a_blank_line_and_changing_the_text_takes_it_out()
    {
        const string file = "1\n00:00:01,000 --> 00:00:02,000\nOne\n\nmore\n";
        Assert.Equal("1\n00:00:03,000 --> 00:00:04,000\nOne\n\nmore\n", SubtitleFile.Update(file, [New(3, "One\n\nmore")]));
        Assert.Equal("1\n00:00:01,000 --> 00:00:02,000\nOne\nless\n", SubtitleFile.Update(file, [New(1, "One\n\nless")]));
    }

    [Fact]
    public void Leaves_out_what_it_cannot_read_and_reads_the_rest()
    {
        Assert.Equal([New(1, "One"), New(5, "Three")], SubtitleFile.Parse(Broken));
        Assert.Equal(new UnreadableBlock(6, 1, "2\n00:00:03,000 -> 00:00:04,000\nTwo\n\nmore"), Assert.Single(SubtitleFile.Unreadable(Broken)));
        Assert.Equal(new UnreadableBlock(1, 0, "By someone"), Assert.Single(SubtitleFile.Unreadable("By someone\n\n" + TwoSubtitles)));
        Assert.Equal(Two, SubtitleFile.Parse("By someone\n\n" + TwoSubtitles));
    }

    [Fact]
    public void Editing_keeps_what_it_cannot_read()
    {
        const string one = "1\n00:00:01,000 --> 00:00:02,000\nOne\n", two = "00:00:03,000 -> 00:00:04,000\nTwo\n\nmore\n", three = "00:00:05,000 --> 00:00:06,000\nThree\n";
        Assert.Equal(Broken, SubtitleFile.Update(Broken, SubtitleFile.Parse(Broken)));
        Assert.Equal("1\n" + two + "\n2\n" + three, SubtitleFile.Replace(Broken, 0, 1, []));
        Assert.Equal(one + "\n2\n" + two, SubtitleFile.Replace(Broken, 1, 1, []));
        Assert.Equal("1\n00:00:01,000 --> 00:00:02,000\nBoth\n\n2\n" + two, SubtitleFile.Replace(Broken, 0, 2, [New(1, "Both")]));
        Assert.Equal("1\n" + two, SubtitleFile.Replace(Broken, 0, 2, []));
        Assert.Equal(one + "\n2\n" + two + "\n3\n00:00:04,000 --> 00:00:05,000\nNew\n\n4\n" + three, SubtitleFile.Replace(Broken, 1, 0, [New(4, "New")]));
        string end = one + "\n2\n" + two;
        Assert.Equal(end + "\n3\n00:00:07,000 --> 00:00:08,000\nNew\n", SubtitleFile.Replace(end, 1, 0, [New(7, "New")]));
        Assert.Equal("By someone\n\n1\n00:00:07,000 --> 00:00:08,000\nNew\n", SubtitleFile.Replace("By someone\n", 0, 0, [New(7, "New")]).TrimEnd('\n') + "\n");
    }

    [Fact]
    public void Writing_the_same_subtitles_changes_nothing()
    {
        const string odd = "\r\n7\r\n00:00:01.200 --> 00:00:03.600 X1:10 X2:20\r\nOne \r\n\r\n\r\n0:00:04,000-->0:00:06,640\r\nTwo";
        Assert.Equal(odd, SubtitleFile.Update(odd, SubtitleFile.Parse(odd)));
    }

    [Fact]
    public void Writes_only_what_differs()
    {
        const string file = "7\r\n00:00:01.200 --> 00:00:03.600 X1:10 X2:20\r\nOne\r\n\r\n8\r\n00:00:04.000 --> 00:00:06.640\r\nTwo\r\n";
        Subtitle[] changed = [new(TimeSpan.FromMilliseconds(1200), TimeSpan.FromMilliseconds(3599.6), "One"), new(TimeSpan.FromMilliseconds(4000), TimeSpan.FromMilliseconds(6640), "Two\n\n \nand three\n")];
        Assert.Equal(
            "7\r\n00:00:01,200 --> 00:00:03,600 X1:10 X2:20\r\nOne\r\n\r\n8\r\n00:00:04.000 --> 00:00:06.640\r\nTwo\r\nand three\r\n",
            SubtitleFile.Update(file, changed));
    }

    [Fact]
    public void Writes_hours_above_99_and_never_before_the_start()
    {
        string written = SubtitleFile.Update(TwoSubtitles, [new(TimeSpan.FromSeconds(-1), TimeSpan.FromHours(100), ""), Two[1]]);
        Assert.StartsWith("1\n00:00:00,000 --> 100:00:00,000\n\n2\n", written, StringComparison.Ordinal);
        Assert.Equal(2, SubtitleFile.Parse(written).Count);
    }

    [Fact]
    public void Another_number_of_subtitles_is_refused() => Assert.Throws<ArgumentException>(() => SubtitleFile.Update(TwoSubtitles, [Two[0]]));

    private const string Mixed = "\uFEFF1\r\n00:00:01,000 --> 00:00:02,000\nOne\r\n\n2\r00:00:03,000 --> 00:00:04,000\r\nTwo\r\n\r\n";

    [Fact]
    public void Update_keeps_the_byte_order_mark_and_each_lines_own_ending()
    {
        var subtitles = SubtitleFile.Parse(Mixed);
        Assert.Equal(Mixed, SubtitleFile.Update(Mixed, subtitles));
        Assert.Equal(
            Mixed.Replace("02,000\nOne", "02,500\nOne\r\nmore", StringComparison.Ordinal),
            SubtitleFile.Update(Mixed, [subtitles[0] with { End = TimeSpan.FromSeconds(2.5), Text = "One\nmore" }, subtitles[1]]));
    }

    [Fact]
    public void Replace_keeps_the_byte_order_mark_and_the_other_lines_endings()
    {
        var added = new Subtitle(TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(3), "New");
        string with = SubtitleFile.Replace(Mixed, 1, 0, [added]);
        Assert.Equal(Mixed.Replace("2\r00", "2\r\n00:00:02,000 --> 00:00:03,000\r\nNew\r\n\r\n3\r00", StringComparison.Ordinal), with);
        Assert.Equal(Mixed, SubtitleFile.Replace(with, 1, 1, []));
    }

    private const string Three = "1\r\n00:00:01.000 --> 00:00:02,000 X1:10\r\nOne\r\n\r\n\r\n2\r\n00:00:03,000 --> 00:00:04,000\r\nTwo\r\n\r\n3\r\n00:00:05,000 --> 00:00:06,000\r\nThree\r\n";

    private static Subtitle New(int start, string text) => new(TimeSpan.FromSeconds(start), TimeSpan.FromSeconds(start + 1), text);

    [Theory]
    [InlineData(0, 1, "1\n00:00:03,000 --> 00:00:04,000\nTwo\n\n2\n00:00:05,000 --> 00:00:06,000\nThree\n")]
    [InlineData(1, 1, "1\n00:00:01.000 --> 00:00:02,000 X1:10\nOne\n\n\n2\n00:00:05,000 --> 00:00:06,000\nThree\n")]
    [InlineData(2, 1, "1\n00:00:01.000 --> 00:00:02,000 X1:10\nOne\n\n\n2\n00:00:03,000 --> 00:00:04,000\nTwo\n")]
    public void Takes_one_out_and_numbers_the_rest(int place, int count, string expected) =>
        Assert.Equal(expected.Replace("\n", "\r\n", StringComparison.Ordinal), SubtitleFile.Replace(Three, place, count, []));

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public void Puts_one_in_and_takes_it_out_again(int place)
    {
        string with = SubtitleFile.Replace(Three, place, 0, [New(8, "New")]);
        List<Subtitle> expected = [.. SubtitleFile.Parse(Three)];
        expected.Insert(place, New(8, "New"));
        Assert.Equal(expected, SubtitleFile.Parse(with));
        Assert.Contains("\r\n4\r\n", with, StringComparison.Ordinal);
        Assert.Equal(Three, SubtitleFile.Replace(with, place, 1, []));
    }

    [Fact]
    public void Two_for_one_keep_its_position() =>
        Assert.StartsWith(
            "1\r\n00:00:01,000 --> 00:00:02,000 X1:10\r\nA\r\n\r\n2\r\n00:00:02,000 --> 00:00:03,000 X1:10\r\nB\r\n\r\n\r\n3\r\n",
            SubtitleFile.Replace(Three, 0, 1, [New(1, "A"), New(2, "B")]),
            StringComparison.Ordinal);

    [Fact]
    public void A_file_without_numbers_gets_none() =>
        Assert.Equal("00:00:01,000 --> 00:00:02,000\nA\n\n00:00:03,000 --> 00:00:04,000\n", SubtitleFile.Replace("00:00:01,000 --> 00:00:02,000\nA\n", 1, 0, [New(3, "")]));
}
