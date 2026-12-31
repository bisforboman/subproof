using System.Runtime.CompilerServices;

namespace Subproof.Tests;

public class RulesTests
{
    [Fact]
    public void Rules_left_out_keep_their_starting_values() => Assert.Equal(new Rules { MaxLineLength = 37 }, Rules.Parse("{ \"maxLineLength\": 37 }"));

    [Fact]
    public void Null_turns_a_check_off() => Assert.Equal(new Rules { MaxSeconds = null }, Rules.Parse("{ \"maxSeconds\": null }"));

    [Theory]
    [InlineData("{ \"cutSeconds\": 0.4 }", 0.4, null)]
    [InlineData("{ \"cutFrames\": 12 }", null, 12)]
    [InlineData("{ \"cutFrames\": null }", null, null)]
    [InlineData("{ \"cutSeconds\": null }", null, null)]
    [InlineData("{ \"cutFrames\": null, \"cutSeconds\": 0.4 }", 0.4, null)]
    [InlineData("{ \"cutSeconds\": null, \"cutFrames\": 12 }", null, 12)]
    public void The_limit_at_a_cut_is_in_seconds_or_in_frames(string json, double? seconds, int? frames)
    {
        var rules = Rules.Parse(json);
        Assert.Equal((seconds, frames), (rules.CutSeconds, rules.CutFrames));
        Assert.Equal(rules, Rules.Parse(rules.ToJson()));
    }

    [Fact]
    public void What_is_written_reads_back_the_same()
    {
        var rules = new Rules { Name = "Påhittad \"kund\"", Source = "https://example.com/?a=1&b=2", MaxCharactersPerSecond = 12.5, MaxLines = null, MinGapFrames = 0, CloseGapSeconds = 0.3, FrameRate = 23.976 };
        Assert.Equal(rules, Rules.Parse(rules.ToJson()));
        Assert.Contains("Påhittad", rules.ToJson(), StringComparison.Ordinal);
        Assert.Equal(new Rules(), Rules.Parse(new Rules().ToJson()));
    }

    [Fact]
    public void The_example_in_the_docs_is_a_rules_file()
    {
        var rules = Rules.Parse(File.ReadAllText(Path.Combine(Path.GetDirectoryName(ThisFile())!, "..", "..", "docs", "rules-example.json")));
        Assert.Equal(new Rules { Name = "Example client", Source = "Their delivery guide, version 3, page 12", MaxCharactersPerSecond = 15, MaxLineLength = 37, MaxSeconds = null, FrameRate = 24 }, rules);
    }

    [Theory]
    [InlineData("", "valid JSON")]
    [InlineData("{\n\"maxLines\": 2\n\"maxSeconds\": 7 }", "line 3")]
    [InlineData("{ \"maxLines\": 1, \"maxLines\": 2 }", "twice")]
    [InlineData("[]", "JSON object")]
    [InlineData("{ \"maxLineLenght\": 37 }", "\"maxLineLenght\" isn't a rule")]
    [InlineData("{ \"maxLineLength\": \"37\" }", "\"maxLineLength\" must be a whole number")]
    [InlineData("{ \"maxLineLength\": 37.5 }", "\"maxLineLength\" must be a whole number")]
    [InlineData("{ \"maxLines\": 0 }", "\"maxLines\" must be a whole number, 1 or more")]
    [InlineData("{ \"minGapFrames\": -1 }", "\"minGapFrames\" must be a whole number, 0 or more")]
    [InlineData("{ \"maxCharactersPerSecond\": 0 }", "\"maxCharactersPerSecond\" must be a number above 0")]
    [InlineData("{ \"frameRate\": null }", "\"frameRate\" can't be null")]
    [InlineData("{ \"name\": 5 }", "\"name\" must be text")]
    [InlineData("{ \"cutSeconds\": 0.5, \"cutFrames\": 12 }", "only one of them")]
    [InlineData("{ \"cutSeconds\": 0 }", "\"cutSeconds\" must be a number above 0")]
    [InlineData("{ \"minSeconds\": 8 }", "\"minSeconds\" is more than \"maxSeconds\"")]
    public void Says_what_is_wrong(string json, string message) =>
        Assert.Contains(message, Assert.Throws<FormatException>(() => Rules.Parse(json)).Message, StringComparison.Ordinal);

    private static string ThisFile([CallerFilePath] string path = "") => path;
}
