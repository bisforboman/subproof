namespace Subproof.Tests;

public class FixesTests
{
    private static readonly Rules Starting = new();

    private static Subtitle At(int start, int end, string text = "Yes.") =>
        new(TimeSpan.FromMilliseconds(start), TimeSpan.FromMilliseconds(end), text);

    private static string Letters(int count) => new('a', count);

    // The fix of the only problem there is.
    private static Subtitle? Fix(double[] cuts, params Subtitle[] subtitles) =>
        Fixes.For(subtitles, Starting, cuts, Assert.Single(Checks.Run(subtitles, Starting, cuts)));

    [Fact]
    public void One_hanging_over_a_cut_ends_the_gap_before_it() => Assert.Equal(At(1000, 2920), Fix([3], At(1000, 3200)));

    [Fact]
    public void A_cut_listed_twice_is_one_cut()
    {
        Subtitle[] one = [At(1000, 3200)];
        Assert.Equal([At(1000, 2920)], Fixes.All(one, Starting, [3, 3]));
    }

    [Fact]
    public void One_starting_before_a_cut_starts_on_it() => Assert.Equal(At(3000, 5000), Fix([3], At(2800, 5000)));

    [Fact]
    public void One_starting_after_a_cut_starts_on_it()
    {
        Assert.Equal(At(3000, 5000), Fix([3], At(3200, 5000)));
        Assert.Null(Fix([3], At(1000, 2990), At(3200, 5000)));   // no gap to the one before
    }

    [Fact]
    public void One_ending_before_a_cut_goes_on_to_the_gap_before_it() => Assert.Equal(At(1000, 2920), Fix([3], At(1000, 2700)));

    // The second moves to the cut, which makes room for the first to follow.
    [Fact]
    public void Two_beside_a_cut_are_both_mended() =>
        Assert.Equal([At(1000, 2920), At(3000, 5000)], Fixes.All([At(1000, 2600), At(2800, 5000)], Starting, [3]));

    [Fact]
    public void One_too_short_goes_on_to_a_cut_close_by()
    {
        Assert.Equal(At(1000, 1920), Fix([2], At(1000, 1400)));
        Assert.Equal(At(1000, 1834), Fix([2.4], At(1000, 1400)));
    }

    [Fact]
    public void An_overlap_or_a_small_gap_ends_the_first_one_earlier()
    {
        Assert.Equal(At(1000, 2920), Fix([], At(1000, 3400), At(3000, 5000)));
        Assert.Equal(At(1000, 2920), Fix([], At(1000, 2960), At(3000, 5000)));
    }

    [Fact]
    public void A_gap_in_between_is_closed()
    {
        Assert.Equal(At(1000, 2920), Fix([], At(1000, 2700), At(3000, 5000)));
        Assert.Null(Fix([], At(1000, 7900), At(8300, 9500)));   // would be too long
    }

    [Fact]
    public void One_too_short_goes_on_to_the_next_one_close_by()
    {
        Assert.Equal(At(1000, 1920), Fix([], At(1000, 1400), At(2000, 4000)));
        Assert.Equal(At(1000, 1834), Fix([], At(1000, 1400), At(2400, 4000)));
    }

    [Fact]
    public void One_on_screen_after_the_end_ends_with_it()
    {
        IEnumerable<Subtitle?> Fixed(params Subtitle[] subtitles) => Checks.Run(subtitles, Starting, end: 10.0104).Select(p => Fixes.For(subtitles, Starting, [], p, 10.0104));
        Assert.Equal([At(8000, 10010)], Fixed(At(8000, 11000)));
        Assert.Equal([At(8000, 10010)], Fixes.All([At(8000, 11000)], Starting, [], 10.0104));
        Assert.Equal([null], Fixed(At(11000, 12000)));   // starts after it
        Assert.Equal([null], Fixed(At(9500, 11000)));    // would be too short
        Assert.Equal([null], Fixed(At(9500, 10000)));    // too short, with no room to stay longer
    }

    [Fact]
    public void One_too_short_or_too_fast_stays_longer()
    {
        Assert.Equal(At(1000, 1834), Fix([], At(1000, 1500)));
        Assert.Equal(At(1000, 3000, Letters(34)), Fix([], At(1000, 2500, Letters(34))));
    }

    [Fact]
    public void One_without_room_to_stay_longer_has_no_fix()
    {
        Assert.Equal(At(1000, 1834), Fix([], At(1000, 1400), At(1914, 4000)));
        Assert.Null(Fix([], At(1000, 1400), At(1900, 4000)));
    }

    [Fact]
    public void A_fix_that_makes_another_problem_is_not_offered()
    {
        Assert.Null(Fix([1.5], At(1000, 1980)));                    // too short before the cut
        Assert.Null(Fix([3], At(1000, 3200, Letters(36))));         // too fast before the cut
        Assert.Null(Fix([1.7], At(1000, 1650)));                    // would hang over the cut
    }

    [Fact]
    public void A_fix_that_makes_another_problem_worse_is_not_offered()
    {
        Subtitle[] both = [At(1000, 3400, Letters(42)), At(3000, 5000)];
        var problems = Checks.Run(both, Starting);
        Assert.Equal([ProblemKind.TooFast, ProblemKind.Overlap], problems.Select(p => p.Kind));
        Assert.All(problems, p => Assert.Null(Fixes.For(both, Starting, [], p)));
    }

    [Fact]
    public void A_later_overlap_with_one_that_covers_several_is_seen()
    {
        Subtitle[] several = [At(0, 6000), At(1000, 2000), At(3000, 5000)];
        Assert.Equal([At(0, 920), At(1000, 2000), At(3000, 5000)], Fixes.All(several, Starting, []));
    }

    [Theory]
    [InlineData("Except the lighthouse keeper and his old dog.", "Except the lighthouse\nkeeper and his old dog.")]
    [InlineData("One\ntwo\nthree", "One two three")]
    [InlineData("<font color=\"dark red\">Except the lighthouse keeper</font> and his old dog.", "<font color=\"dark red\">Except the lighthouse\nkeeper</font> and his old dog.")]
    public void Lines_are_broken_again(string text, string expected) => Assert.Equal(At(0, 6000, expected), Fix([], At(0, 6000, text)));

    [Theory]
    [InlineData("- Is anyone there?\n<i>- Nobody but the lighthouse keeper and his dog.</i>")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public void Dialogue_and_what_does_not_fit_are_left(string text) => Assert.Null(Fix([], At(0, 6000, text)));

    [Fact]
    public void What_only_a_person_can_decide_has_no_fix()
    {
        Assert.Null(Fix([], At(0, 8000)));
        Assert.Null(Fix([], At(2000, 1000)));
    }

    // Any subtitles: what is left has no fix, is no more than there was, and the texts still say the same.
    [Fact]
    public void Fixing_all_never_adds_a_problem()
    {
        var random = new Random(1);
        for (int run = 0; run < 300; run++)
        {
            Subtitle[] subtitles = [.. Enumerable.Range(0, 12).Select(i =>
            {
                int start = (i * 2500) + random.Next(1500);
                return At(start, start + random.Next(200, 4000), string.Join(' ', Enumerable.Range(0, random.Next(1, 12)).Select(_ => Letters(random.Next(1, 9)))));
            })];
            double[] cuts = [.. Enumerable.Range(0, 8).Select(_ => random.Next(0, 30000) / 1000.0)];
            var before = Checks.Run(subtitles, Starting, cuts);
            var after = Fixes.All(subtitles, Starting, cuts);
            var left = Checks.Run(after, Starting, cuts);
            Assert.True(left.Count <= before.Count);
            Assert.Empty(left.Select(p => (p.Kind, p.Index, p.Next, p.Cut)).Except(before.Select(p => (p.Kind, p.Index, p.Next, p.Cut))));
            Assert.All(left, p => Assert.Null(Fixes.For(after, Starting, cuts, p)));
            Assert.Equal(subtitles.Select(s => s.Text), after.Select(s => s.Text.Replace('\n', ' ')));
        }
    }
}
