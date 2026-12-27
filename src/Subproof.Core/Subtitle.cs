namespace Subproof;

/// <summary>One subtitle: when it is on screen, and its text, lines separated by '\n', as written (tags included).</summary>
public sealed record Subtitle(TimeSpan Start, TimeSpan End, string Text);
