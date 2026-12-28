using System.Globalization;
using System.Text.RegularExpressions;

namespace Subproof;

/// <summary>What <see cref="SubtitleFile"/> needs to know of a format.</summary>
internal abstract class FileFormat
{
    /// <summary>The file's subtitles, and what is between them, in order.</summary>
    public abstract List<Block> Blocks(string[] lines);

    /// <summary>A time as written in the file; without hours only where the format can leave them out and there are none.</summary>
    public abstract string Clock(TimeSpan time, bool hours);

    /// <summary>Whether times that can be read aren't written in the format's usual way.</summary>
    public virtual bool IsOdd(Match times) => false;

    /// <summary>Whether the subtitles are numbered, so that one put in gets a number and the others follow.</summary>
    public abstract bool Numbers(IReadOnlyList<Block> subtitles);

    /// <summary>A text in the file as <see cref="Subtitle.Text"/>.</summary>
    public virtual string Read(string written) => written;

    /// <summary>The other way.</summary>
    public virtual string Write(string text) => text;

    protected static string Clock(TimeSpan time, bool hours, char point)
    {
        long ms = (long)Math.Round(Math.Max(0, time.TotalMilliseconds));
        string start = hours || ms >= 3600000 ? string.Create(CultureInfo.InvariantCulture, $"{ms / 3600000:00}:") : "";
        return string.Create(CultureInfo.InvariantCulture, $"{start}{ms / 60000 % 60:00}:{ms / 1000 % 60:00}{point}{ms % 1000:000}");
    }

    protected static bool IsNumber(string line) => !string.IsNullOrWhiteSpace(line) && line.Trim().All(char.IsAsciiDigit);
}

/// <summary>
/// A part of a file: a subtitle's times' match (null if they can't be read), its first line, whether that is its number,
/// and its text's lines, from First up to End. Expected is false for what isn't meant as a subtitle, such as a comment.
/// </summary>
internal sealed record Block(Match? Times, int Start, bool Numbered, int First, int End, bool Expected = true);
