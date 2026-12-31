namespace Subproof;

/// <summary>
/// What the checks hold subtitles to. A limit that is null isn't checked. As a file: docs/rules.md; where the starting
/// values come from: docs/limits.md.
/// </summary>
public sealed partial record Rules
{
    /// <summary>What the rules are called: a client's, a broadcaster's.</summary>
    public string? Name { get; init; }

    /// <summary>Where the numbers come from: a guide's address, or words.</summary>
    public string? Source { get; init; }

    /// <summary>The most characters a second on screen, spaces included.</summary>
    public double? MaxCharactersPerSecond { get; init; } = 17;

    /// <summary>The most characters in a line, spaces included.</summary>
    public int? MaxLineLength { get; init; } = 42;

    /// <summary>The most lines in a subtitle.</summary>
    public int? MaxLines { get; init; } = 2;

    /// <summary>The shortest time on screen, in seconds.</summary>
    public double? MinSeconds { get; init; } = 5.0 / 6;

    /// <summary>The longest time on screen, in seconds.</summary>
    public double? MaxSeconds { get; init; } = 7;

    /// <summary>The smallest gap between two subtitles, in frames.</summary>
    public int? MinGapFrames { get; init; } = 2;

    /// <summary>
    /// The gap between two subtitles, in seconds, below which it is to be closed to <see cref="MinGapFrames"/>. Exactly
    /// this long is allowed.
    /// </summary>
    public double? CloseGapSeconds { get; init; } = 0.5;

    /// <summary>
    /// How near a cut, in seconds, a subtitle may not start or end, unless it starts on the cut or ends the gap before
    /// it. Exactly this near is allowed.
    /// </summary>
    public double? CutSeconds { get; init; } = 0.5;

    /// <summary>The same in frames, for a guide that counts in them; used instead of <see cref="CutSeconds"/> when it is set.</summary>
    public int? CutFrames { get; init; }

    /// <summary>The video's frames a second, which the gap and the cuts are counted in. A subtitle file doesn't say it.</summary>
    public double FrameRate { get; init; } = 25;

    // In seconds, whichever way it is said.
    internal double? CutLimit => CutFrames is int frames ? frames / FrameRate : CutSeconds;

    internal double Gap => (MinGapFrames ?? 0) / FrameRate;
}
