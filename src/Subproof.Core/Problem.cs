namespace Subproof;

/// <summary>What is wrong with a subtitle.</summary>
public enum ProblemKind
{
    /// <summary>It ends when it starts, or before. Value: its seconds on screen.</summary>
    EndsBeforeItStarts,

    /// <summary>It has no text. Neither value says anything.</summary>
    NoText,

    /// <summary>Too little time to read it. Value: characters a second.</summary>
    TooFast,

    /// <summary>On screen too briefly. Value: seconds.</summary>
    TooShort,

    /// <summary>On screen too long. Value: seconds.</summary>
    TooLong,

    /// <summary>A line has too many characters. Value: the longest line's.</summary>
    LineTooLong,

    /// <summary>Too many lines. Value: how many.</summary>
    TooManyLines,

    /// <summary>Still on screen when another starts. Value: the overlap in seconds.</summary>
    Overlap,

    /// <summary>Another starts too soon after it. Value: the gap in frames.</summary>
    GapTooSmall,

    /// <summary>
    /// Another starts soon after it, but not as soon as it should: the gap is to be closed, or longer. Value: the gap in
    /// seconds.
    /// </summary>
    GapToClose,

    /// <summary>It ends just after a cut. Value: how many seconds after.</summary>
    HangsOverCut,

    /// <summary>It starts just before a cut. Value: how many seconds before.</summary>
    StartsBeforeCut,

    /// <summary>It starts just after a cut, not on it. Value: how many seconds after.</summary>
    StartsAfterCut,

    /// <summary>It ends just before a cut, but sooner than the gap before it. Value: how many seconds before.</summary>
    EndsBeforeCut,

    /// <summary>
    /// Still on screen after the video's end, or not on screen before it. Value: when it ends, in seconds. Limit:
    /// when the video does.
    /// </summary>
    AfterTheEnd,

    /// <summary>Its times aren't written in the usual way (<see cref="SubtitleFile.OddTimes"/>). Neither value says anything.</summary>
    OddTimes,

    /// <summary>
    /// There is no blank line before it in the file (<see cref="SubtitleFile.MissingBlankLines"/>). Neither value says
    /// anything.
    /// </summary>
    NoBlankLine,
}

/// <summary>One problem: the subtitle's place in the list checked (from 0), what was measured and the limit it breaks.</summary>
/// <param name="Next">For an overlap or a gap, the place of the subtitle that starts too soon.</param>
/// <param name="Cut">For a cut, when it is, in seconds.</param>
/// <param name="Excess">For one too fast, the fewest characters to take out for it to pass as long as it is on screen now;
/// null if that leaves none.</param>
public sealed record Problem(ProblemKind Kind, int Index, double Value, double Limit, int? Next = null, double? Cut = null, int? Excess = null);
