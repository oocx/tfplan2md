namespace Oocx.TfPlan2Md.MarkdownGeneration.Services;

/// <summary>
/// The kinds of states in a compiled <see cref="TextPattern"/>.
/// </summary>
internal enum TextPatternStateKind
{
    /// <summary>The pattern has matched.</summary>
    Accept,

    /// <summary>Consumes one character of a set.</summary>
    Characters,

    /// <summary>Continues in two states at once, without consuming a character.</summary>
    Split,

    /// <summary>Continues only at the start of the text.</summary>
    Start,

    /// <summary>Continues only at the end of the text, or before a line break at its end.</summary>
    End,

    /// <summary>Continues only when the alternative state does not lead to a match from here.</summary>
    NotAhead,
}

/// <summary>
/// One state of a compiled <see cref="TextPattern"/>.
/// </summary>
internal sealed class TextPatternState
{
    /// <summary>Gets what this state does.</summary>
    internal required TextPatternStateKind Kind { get; init; }

    /// <summary>Gets or sets the index of the state that follows.</summary>
    internal int Next { get; set; }

    /// <summary>Gets the index of the second branch of a split, or of the start of a lookahead.</summary>
    internal int Alternative { get; init; }

    /// <summary>
    /// Gets the character set as pairs of first and last character. <c>null</c> stands for all Unicode digits.
    /// </summary>
    internal string? Ranges { get; init; } = string.Empty;

    /// <summary>Gets a value indicating whether the set contains every character that is not in <see cref="Ranges"/>.</summary>
    internal bool IsNegated { get; init; }

    /// <summary>
    /// Checks whether the character set contains a character.
    /// </summary>
    /// <param name="character">The character, already folded when the pattern ignores case.</param>
    /// <returns><c>true</c> when the state accepts the character.</returns>
    internal bool Contains(char character)
    {
        if (Ranges is null)
        {
            return char.IsDigit(character);
        }

        for (var index = 0; index < Ranges.Length; index += 2)
        {
            if (character >= Ranges[index] && character <= Ranges[index + 1])
            {
                return !IsNegated;
            }
        }

        return IsNegated;
    }
}
