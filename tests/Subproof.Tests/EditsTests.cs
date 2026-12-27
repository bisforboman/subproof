namespace Subproof.Tests;

public class EditsTests
{
    private static readonly Rules Starting = new();

    private static Subtitle At(int start, int end, string text = "Yes.") =>
        new(TimeSpan.FromMilliseconds(start), TimeSpan.FromMilliseconds(end), text);

    [Fact]
    public void A_new_one_starts_where_asked_and_keeps_the_gap_to_the_next()
    {
        Assert.Equal((0, At(1000, 3000, "")), Edits.Add([], Starting, 1));
        Assert.Equal((1, At(4000, 4920, "")), Edits.Add([At(1000, 3000), At(5000, 6000)], Starting, 4));
        Assert.Equal((2, At(7000, 9000, "")), Edits.Add([At(1000, 3000), At(5000, 6000)], Starting, 7));
    }

    [Fact]
    public void A_new_one_asked_for_during_another_comes_after_it() =>
        Assert.Equal((1, At(3080, 5080, "")), Edits.Add([At(1000, 3000), At(9000, 9900)], Starting, 2));

    [Fact]
    public void A_new_one_needs_room() => Assert.Null(Edits.Add([At(1000, 3000), At(3900, 6000)], Starting, 2));

    // 6 of 8 letters: three quarters of the time.
    [Fact]
    public void Splits_at_the_line_break_and_shares_the_time_by_length() =>
        Assert.Equal((At(0, 2920, "aaaaaa"), At(3000, 4000, "bb")), Edits.Split(At(0, 4000, "aaaaaa\nbb"), Starting, [], at: 0.1));

    [Theory]
    [InlineData("one two three four", null, "one two", "three four")]
    [InlineData("one two three four", 1, "one", "two three four")]
    [InlineData("one two three four", 13, "one two three", "four")]
    [InlineData("one two\nthree four", 18, "one two", "three four")]
    [InlineData("{\\an8}<i>one two</i>", null, "{\\an8}<i>one</i>", "{\\an8}<i>two</i>")]
    [InlineData("<font color=\"dark red\">one <b>two</b></font>", 25, "<font color=\"dark red\">one</font>", "<font color=\"dark red\"><b>two</b></font>")]
    public void Splits_the_text_between_words(string text, int? caret, string first, string second)
    {
        var parts = Edits.Split(At(0, 4000, text), Starting, [], caret);
        Assert.Equal((first, second), (parts!.Value.First.Text, parts.Value.Second.Text));
    }

    [Fact]
    public void Splits_the_time_at_the_moment_shown_if_both_are_long_enough()
    {
        Assert.Equal((At(0, 2920, "one"), At(3000, 4000, "two")), Edits.Split(At(0, 4000, "one two"), Starting, [], at: 3));
        Assert.Equal((At(0, 1920, "one"), At(2000, 4000, "two")), Edits.Split(At(0, 4000, "one two"), Starting, [], at: 3.5));
    }

    [Fact]
    public void Splits_the_time_at_a_cut_close_by()
    {
        Assert.Equal((At(0, 2220, "one"), At(2300, 4000, "two")), Edits.Split(At(0, 4000, "one two"), Starting, [0.5, 2.3]));
        Assert.Equal((At(0, 1920, "one"), At(2000, 4000, "two")), Edits.Split(At(0, 4000, "one two"), Starting, [0.5, 2.6]));
    }

    [Fact]
    public void One_word_or_no_time_is_not_split()
    {
        Assert.Null(Edits.Split(At(0, 4000, "<i>one</i>"), Starting, []));
        Assert.Null(Edits.Split(At(0, 100, "one two"), Starting, []));
    }

    [Theory]
    [InlineData("One.", "Two.", "One.\nTwo.")]
    [InlineData("<i>One.</i>", "<i>Two.</i>", "<i>One.\nTwo.</i>")]
    [InlineData("{\\an8}One.", "{\\an8}Two.", "{\\an8}One.\nTwo.")]
    [InlineData("One\ntwo", "three.", "One two three.")]
    [InlineData("- One\n- two", "- three.", "- One\n- two\n- three.")]
    [InlineData("", "Two.", "Two.")]
    public void Merges_the_text(string first, string second, string expected) =>
        Assert.Equal(At(0, 3000, expected), Edits.Merge(At(0, 1000, first), At(2000, 3000, second), Starting));

    [Fact]
    public void Merging_what_was_split_gives_it_back()
    {
        var whole = At(0, 4000, "{\\an8}<i>That is not\nthe wind.</i>");
        var (first, second) = Edits.Split(whole, Starting, [])!.Value;
        Assert.Equal(whole, Edits.Merge(first, second, Starting));
    }
}
