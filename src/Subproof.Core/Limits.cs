namespace Subproof;

/// <summary>What the checks hold subtitles to. Where the starting values come from: docs/plan.md.</summary>
public sealed record Limits
{
    /// <summary>The most characters a second on screen, spaces included.</summary>
    public double MaxCharactersPerSecond { get; init; } = 17;

    /// <summary>The most characters in a line, spaces included.</summary>
    public int MaxLineLength { get; init; } = 42;

    /// <summary>The most lines in a subtitle.</summary>
    public int MaxLines { get; init; } = 2;

    /// <summary>The shortest time on screen, in seconds.</summary>
    public double MinSeconds { get; init; } = 5.0 / 6;

    /// <summary>The longest time on screen, in seconds.</summary>
    public double MaxSeconds { get; init; } = 7;

    /// <summary>The smallest gap between two subtitles, in frames.</summary>
    public int MinGapFrames { get; init; } = 2;

    /// <summary>The video's frames a second, which the gap is counted in. A subtitle file doesn't say it.</summary>
    public double FrameRate { get; init; } = 25;
}
