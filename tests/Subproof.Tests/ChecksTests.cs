namespace Subproof.Tests;

public class ChecksTests
{
    private static readonly Rules Starting = new();

    private static Subtitle At(int start, int end, string text = "Yes.") =>
        new(TimeSpan.FromMilliseconds(start), TimeSpan.FromMilliseconds(end), text);

    private static string Letters(int count) => new('a', count);

    private static ProblemKind[] Kinds(params Subtitle[] subtitles) => [.. Checks.Run(subtitles, Starting).Select(p => p.Kind)];

    [Fact]
    public void Nothing_to_check_has_no_problems() => Assert.Empty(Checks.Run([], Starting));

    [Fact]
    public void No_text_or_only_tags_is_a_problem() =>
        Assert.Equal([ProblemKind.NoText, ProblemKind.NoText], Kinds(At(0, 2000, ""), At(3000, 5000, "<i> </i>")));

    // 34 characters in 2 s are 17 a second.
    [Fact]
    public void Reading_speed_at_the_limit_passes() => Assert.Empty(Kinds(At(0, 2000, Letters(34))));

    [Fact]
    public void Reading_speed_over_the_limit_is_too_fast()
    {
        var problem = Assert.Single(Checks.Run([At(0, 2000, Letters(35))], Starting));
        Assert.Equal(new Problem(ProblemKind.TooFast, 0, 17.5, 17, Excess: 1), problem);
    }

    [Theory]
    [InlineData(2000, 50, 16)]
    [InlineData(1990, 50, 17)] // 33.8 characters, so 33
    [InlineData(1999, 50, 16)] // 34 but for the rounding
    [InlineData(58, 2, 1)] // one character, just
    public void Too_fast_says_the_fewest_characters_to_cut(int milliseconds, int characters, int excess)
    {
        Subtitle Of(int count) => At(0, milliseconds, Letters(count));
        ProblemKind[] Left(int count) => [.. Kinds(Of(count)).Where(k => k == ProblemKind.TooFast)];
        Assert.Equal(excess, Checks.Run([Of(characters)], Starting).Single(p => p.Kind == ProblemKind.TooFast).Excess);
        Assert.Empty(Left(characters - excess));
        Assert.Single(Left(characters - excess + 1));
    }

    [Fact]
    public void Too_fast_for_any_text_says_no_number() =>
        Assert.Null(Checks.Run([At(0, 57)], Starting).Single(p => p.Kind == ProblemKind.TooFast).Excess);

    [Fact]
    public void A_line_break_is_not_read_but_a_space_is()
    {
        Assert.Empty(Kinds(At(0, 2000, Letters(17) + "\n" + Letters(17))));
        Assert.Equal([ProblemKind.TooFast], Kinds(At(0, 2000, Letters(17) + " " + Letters(17))));
    }

    [Fact]
    public void Line_length_and_count_at_the_limits_pass() => Assert.Empty(Kinds(At(0, 6000, Letters(42) + "\n" + Letters(42))));

    [Fact]
    public void A_line_over_the_limit_is_too_long() =>
        Assert.Equal(new Problem(ProblemKind.LineTooLong, 0, 43, 42), Assert.Single(Checks.Run([At(0, 6000, "Yes.\n" + Letters(43))], Starting)));

    [Fact]
    public void A_third_line_is_too_many() =>
        Assert.Equal(new Problem(ProblemKind.TooManyLines, 0, 3, 2), Assert.Single(Checks.Run([At(0, 2000, "a\nb\nc")], Starting)));

    // 5/6 s is 833.33 ms, written as 833 or 834.
    [Theory]
    [InlineData(833)]
    [InlineData(7000)]
    [InlineData(7001)]
    public void Durations_at_the_limits_pass(int milliseconds) => Assert.Empty(Kinds(At(0, milliseconds)));

    [Fact]
    public void A_shorter_duration_is_too_short() => Assert.Equal([ProblemKind.TooShort], Kinds(At(0, 832)));

    [Fact]
    public void A_longer_duration_is_too_long() => Assert.Equal([ProblemKind.TooLong], Kinds(At(0, 7002)));

    [Theory]
    [InlineData(1000)]
    [InlineData(500)]
    public void Ending_at_or_before_the_start_is_the_only_timing_problem(int end) =>
        Assert.Equal([ProblemKind.EndsBeforeItStarts], Kinds(At(1000, end), At(1200, 3000)));

    // 2 frames at 25 a second are 80 ms.
    [Fact]
    public void A_gap_at_the_limit_passes() => Assert.Empty(Kinds(At(0, 1000), At(1080, 2080)));

    [Fact]
    public void A_smaller_gap_is_too_small()
    {
        var problem = Assert.Single(Checks.Run([At(0, 1000), At(1040, 2040)], Starting));
        Assert.Equal((ProblemKind.GapTooSmall, 0, 1), (problem.Kind, problem.Index, problem.Next));
        Assert.Equal(1, problem.Value, 6);
    }

    [Fact]
    public void Touching_subtitles_have_too_small_a_gap() => Assert.Equal([ProblemKind.GapTooSmall], Kinds(At(0, 1000), At(1000, 2000)));

    // 2 frames at 24 a second are 83.33 ms, written as 83.
    [Theory]
    [InlineData(83, 0)]
    [InlineData(82, 1)]
    public void A_gap_is_counted_in_the_videos_frames(int gap, int problems) =>
        Assert.Equal(problems, Checks.Run([At(0, 1000), At(1000 + gap, 3000)], Starting with { FrameRate = 24 }).Count);

    [Fact]
    public void An_overlap_names_both_subtitles()
    {
        var problem = Assert.Single(Checks.Run([At(0, 1400), At(1000, 3000)], Starting));
        Assert.Equal((ProblemKind.Overlap, 0, 1), (problem.Kind, problem.Index, problem.Next));
        Assert.Equal(0.4, problem.Value, 6);
    }

    [Fact]
    public void A_subtitle_that_covers_several_overlaps_each() =>
        Assert.Equal([1, 2], Checks.Run([At(0, 6000), At(1000, 2000), At(3000, 4000)], Starting).Select(p => p.Next!.Value));

    [Fact]
    public void Subtitles_out_of_order_are_compared_in_order_of_time()
    {
        Assert.Empty(Kinds(At(3000, 4000), At(0, 1000)));
        Assert.Equal((1, 0), Checks.Run([At(900, 2000), At(0, 1000)], Starting).Select(p => (p.Index, p.Next!.Value)).Single());
    }

    [Fact]
    public void Other_rules_are_followed() =>
        Assert.Equal([ProblemKind.TooFast], Checks.Run([At(0, 2000, Letters(34))], Starting with { MaxCharactersPerSecond = 13 }).Select(p => p.Kind));

    // Two frames are 80 ms, and under half a frame more is rounding.
    [Theory]
    [InlineData(2080, true)]
    [InlineData(2099, true)]
    [InlineData(2101, false)]
    [InlineData(2498, false)]
    [InlineData(2499, true)]
    [InlineData(2500, true)]
    public void A_gap_is_two_frames_or_half_a_second(int next, bool passes)
    {
        Problem[] expected = passes ? [] : [new Problem(ProblemKind.GapToClose, 0, (next - 2000) / 1000.0, 0.5, 1)];
        Assert.Equal(expected, Checks.Run([At(0, 2000), At(next, 4000)], Starting));
        Assert.Empty(Checks.Run([At(0, 2000), At(next, 4000)], Starting with { CloseGapSeconds = null }));
    }

    // Never 3 to 11 frames at 24 a second, as the guide says it.
    [Theory]
    [InlineData(2, true)]
    [InlineData(3, false)]
    [InlineData(11, false)]
    [InlineData(12, true)]
    public void Gaps_at_24_frames_a_second(int frames, bool passes) =>
        Assert.Equal(passes, Checks.Run([At(0, 2000), At((int)Math.Round(2000 + (frames * 1000 / 24.0)), 4000)], Starting with { FrameRate = 24 }).Count == 0);

    // The cut is what is wrong where one of them is to go to it.
    [Fact]
    public void A_gap_with_a_cut_in_it_is_said_once()
    {
        Assert.Equal([ProblemKind.EndsBeforeCut], Checks.Run([At(0, 1800), At(2000, 4000)], Starting, [2]).Select(p => p.Kind));
        Assert.Equal([ProblemKind.StartsAfterCut], Checks.Run([At(0, 1920), At(2200, 4000)], Starting, [2]).Select(p => p.Kind));
        Assert.Equal([ProblemKind.EndsBeforeCut, ProblemKind.StartsAfterCut], Checks.Run([At(0, 1800), At(2120, 4000)], Starting, [2]).Select(p => p.Kind));
        Assert.Equal([ProblemKind.GapToClose], Checks.Run([At(0, 1800), At(2000, 4000)], Starting with { CutSeconds = null }, [2]).Select(p => p.Kind));
    }

    // A frame at 25 a second is 40 ms; the cut is at 2 s.
    [Theory]
    [InlineData(1000, 2000)]
    [InlineData(1000, 2019)]
    [InlineData(1000, 2500)]
    [InlineData(1000, 2499)]   // rounding
    [InlineData(1000, 1920)]   // the gap before it
    [InlineData(1000, 1901)]
    [InlineData(600, 1500)]
    [InlineData(600, 1501)]
    [InlineData(2000, 3000)]
    [InlineData(1981, 3000)]
    [InlineData(1500, 3000)]
    [InlineData(1501, 3000)]
    [InlineData(2019, 3000)]
    [InlineData(2500, 4000)]
    [InlineData(2499, 4000)]
    public void Ending_or_starting_on_a_cut_or_well_across_it_passes(int start, int end) =>
        Assert.Empty(Checks.Run([At(start, end)], Starting, [2]));

    [Theory]
    [InlineData(2040, 0.04)]
    [InlineData(2498, 0.498)]
    public void Ending_just_after_a_cut_hangs_over_it(int end, double seconds)
    {
        var problem = Assert.Single(Checks.Run([At(1000, end)], Starting, [0.5, 2, 5]));
        Assert.Equal((ProblemKind.HangsOverCut, 0, 2.0), (problem.Kind, problem.Index, problem.Cut));
        Assert.Equal(seconds, problem.Value, 6);
    }

    [Theory]
    [InlineData(1960, 0.04)]
    [InlineData(1502, 0.498)]
    public void Starting_just_before_a_cut_is_too_early(int start, double seconds)
    {
        var problem = Assert.Single(Checks.Run([At(start, 3000)], Starting, [2]));
        Assert.Equal((ProblemKind.StartsBeforeCut, 0, 2.0), (problem.Kind, problem.Index, problem.Cut));
        Assert.Equal(seconds, problem.Value, 6);
    }

    [Theory]
    [InlineData(2021, 0.021)]
    [InlineData(2498, 0.498)]
    public void Starting_just_after_a_cut_is_too_late(int start, double seconds)
    {
        var problem = Assert.Single(Checks.Run([At(start, 4000)], Starting, [2]));
        Assert.Equal((ProblemKind.StartsAfterCut, 0, 2.0), (problem.Kind, problem.Index, problem.Cut));
        Assert.Equal(seconds, problem.Value, 6);
    }

    // The gap before the cut is 80 ms.
    [Theory]
    [InlineData(1899, 0.101)]
    [InlineData(1502, 0.498)]
    public void Ending_just_before_a_cut_is_too_early(int end, double seconds)
    {
        var problem = Assert.Single(Checks.Run([At(500, end)], Starting, [2]));
        Assert.Equal((ProblemKind.EndsBeforeCut, 0, 2.0), (problem.Kind, problem.Index, problem.Cut));
        Assert.Equal(seconds, problem.Value, 6);
    }

    // On the second of two cuts close together, and the gap before the first.
    [Fact]
    public void Only_the_nearest_cut_counts_for_one_that_crosses_none()
    {
        Assert.Empty(Checks.Run([At(2000, 4000)], Starting, [1.7, 2]));
        Assert.Empty(Checks.Run([At(500, 1920)], Starting, [2, 2.3]));
        Assert.Equal(2, Assert.Single(Checks.Run([At(2100, 4000)], Starting, [2, 1.7])).Cut);
    }

    // Half a second is 12 frames at 24 a second, 15 at 30, and between 12 and 13 at 25.
    [Theory]
    [InlineData(24, 12, true)]
    [InlineData(24, 11, false)]
    [InlineData(24000 / 1001.0, 12, true)]
    [InlineData(24000 / 1001.0, 11, false)]
    [InlineData(25, 13, true)]
    [InlineData(25, 12, false)]
    [InlineData(30, 15, true)]
    [InlineData(30, 14, false)]
    public void The_limit_at_a_cut_is_in_seconds_at_any_frame_rate(double rate, int frames, bool passes) =>
        Assert.Equal(passes, Checks.Run([At(1000, (int)Math.Round(2000 + (frames * 1000 / rate)))], Starting with { FrameRate = rate }, [2]).Count == 0);

    [Theory]
    [InlineData(24, 12, true)]
    [InlineData(24, 11, false)]
    [InlineData(30, 12, true)]
    [InlineData(30, 11, false)]
    public void The_limit_at_a_cut_can_be_in_frames(double rate, int frames, bool passes) =>
        Assert.Equal(passes, Checks.Run([At(1000, (int)Math.Round(2000 + (frames * 1000 / rate)))], Starting with { FrameRate = rate, CutSeconds = null, CutFrames = 12 }, [2]).Count == 0);

    // 1 ms past it is rounding.
    [Theory]
    [InlineData(10000, true)]
    [InlineData(10001, true)]
    [InlineData(10002, false)]
    public void Nothing_is_on_screen_after_the_end(int end, bool passes)
    {
        Problem[] expected = passes ? [] : [new Problem(ProblemKind.AfterTheEnd, 1, end / 1000.0, 10)];
        Assert.Equal(expected, Checks.Run([At(0, 2000), At(8000, end)], Starting, end: 10));
        Assert.Empty(Checks.Run([At(0, 2000), At(8000, end)], Starting));
    }

    [Fact]
    public void What_is_turned_off_is_not_checked_but_impossible_times_are()
    {
        var off = new Rules { MaxCharactersPerSecond = null, MaxLineLength = null, MaxLines = null, MinSeconds = null, MaxSeconds = null, MinGapFrames = null, CloseGapSeconds = null, CutSeconds = null };
        Assert.Empty(Checks.Run([At(0, 100, Letters(50) + "\nb\nc"), At(100, 9000)], off, [0.12]));
        Assert.Equal([ProblemKind.Overlap, ProblemKind.EndsBeforeItStarts], Checks.Run([At(0, 200), At(100, 300), At(500, 400)], off).Select(p => p.Kind));
    }

    [Theory]
    [InlineData("<i>Yes.</i>", 4)]
    [InlineData("{\\an8}Yes.", 4)]
    [InlineData("<font color=\"#ffff00\">Yes.</font> ", 4)]
    [InlineData("2 < 3", 5)]
    [InlineData("a\u030A", 1)]
    [InlineData("", 0)]
    public void Counts_what_a_viewer_sees(string text, int characters) => Assert.Equal([characters], Checks.LineLengths(text));

    [Theory]
    [InlineData(0)]
    [InlineData(double.NaN)]
    public void A_frame_rate_must_be_above_0(double rate) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Checks.Run([], Starting with { FrameRate = rate }));
}
