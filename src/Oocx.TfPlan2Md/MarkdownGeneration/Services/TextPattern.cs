namespace Oocx.TfPlan2Md.MarkdownGeneration.Services;

/// <summary>
/// Answers whether a text matches a pattern that is stored as data, in icon rules and provider registrations.
/// </summary>
/// <remarks>
/// A regular expression that is built at run time links the framework's whole parser and interpreter into the native
/// binary. This class supports the small subset the stored patterns need, with the meaning .NET gives it under
/// <c>CultureInvariant | ExplicitCapture</c>, and rejects everything else (see <see cref="TextPatternParser"/>).
/// It follows all branches of the pattern at once, so the time grows linearly with the text and needs no timeout.
/// Related decision: docs/adr-015-size-sensitive-framework-features.md.
/// </remarks>
internal sealed class TextPattern
{
    /// <summary>Patterns with at most this many states are matched without a heap allocation.</summary>
    private const int MaxStackStates = 256;

    /// <summary>The text of the pattern.</summary>
    private readonly string _text;

    /// <summary>The compiled states.</summary>
    private readonly TextPatternState[] _states;

    /// <summary>Index of the first state.</summary>
    private readonly int _start;

    /// <summary>Whether upper and lower case letters are equal.</summary>
    private readonly bool _ignoreCase;

    /// <summary>Whether a match can only begin at the start of the text, so that no later position has to be tried.</summary>
    private readonly bool _isAnchored;

    /// <summary>
    /// Initializes a new instance of the <see cref="TextPattern"/> class.
    /// </summary>
    /// <param name="pattern">The pattern.</param>
    /// <exception cref="ArgumentException">Thrown when the pattern uses syntax outside the supported subset.</exception>
    internal TextPattern(string pattern)
    {
        _text = pattern;
        var parser = new TextPatternParser(pattern);
        _start = parser.Parse();
        _states = [.. parser.States];
        _ignoreCase = parser.IgnoreCase;
        _isAnchored = IsAnchored(_start);
    }

    /// <inheritdoc />
    public override string ToString() => _text;

    /// <summary>
    /// Checks whether the pattern matches anywhere in a text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns><c>true</c> when there is a match.</returns>
    internal bool IsMatch(string text) => IsMatch(text, 0, _start, _isAnchored);

    /// <summary>
    /// Folds the case of a character like the .NET regex engine does for ASCII letters: besides <c>A-Z</c>, the Kelvin
    /// sign is the only other character that equals one.
    /// </summary>
    /// <param name="character">The character.</param>
    /// <returns>The folded character.</returns>
    internal static char Fold(char character) => character switch
    {
        >= 'A' and <= 'Z' => (char)(character | 0x20),
        '\u212A' => 'k',
        _ => character,
    };

    /// <summary>
    /// Checks whether every path from a state begins with a start-of-text assertion. A loop counts as unanchored, which
    /// is always safe; only a loop leads to a state with a higher index, so the recursion ends.
    /// </summary>
    /// <param name="index">Index of the state.</param>
    /// <returns><c>true</c> when a match can only begin at the start of the text.</returns>
    private bool IsAnchored(int index)
    {
        var state = _states[index];
        return state.Kind == TextPatternStateKind.Start
            || (state.Kind == TextPatternStateKind.Split && state.Next < index && IsAnchored(state.Next) && IsAnchored(state.Alternative));
    }

    /// <summary>
    /// Runs the states over the text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="position">The position to begin at.</param>
    /// <param name="start">Index of the first state.</param>
    /// <param name="firstPositionOnly">Whether a match has to begin at <paramref name="position"/>.</param>
    /// <returns><c>true</c> when there is a match.</returns>
    private bool IsMatch(string text, int position, int start, bool firstPositionOnly)
    {
        var size = _states.Length;
        var buffer = size <= MaxStackStates ? stackalloc int[size * 3] : new int[size * 3];
        var run = new Run
        {
            Text = text,
            Visited = buffer[..size],
            Current = buffer.Slice(size, size),
            Following = buffer[(size * 2)..],
        };
        run.Visited.Fill(-1);

        if (Enter(ref run, start, position))
        {
            return true;
        }

        while (position < text.Length)
        {
            run.Advance();
            if (run.CurrentCount == 0 && firstPositionOnly)
            {
                return false;
            }

            var character = _ignoreCase ? Fold(text[position]) : text[position];
            position++;
            for (var index = 0; index < run.CurrentCount; index++)
            {
                var state = _states[run.Current[index]];
                if (state.Contains(character) && Enter(ref run, state.Next, position))
                {
                    return true;
                }
            }

            if (!firstPositionOnly && Enter(ref run, start, position))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Enters a state and every state reachable from it without consuming a character.
    /// </summary>
    /// <param name="run">The current run. Receives the reachable states that consume a character.</param>
    /// <param name="index">Index of the state.</param>
    /// <param name="position">The position in the text.</param>
    /// <returns><c>true</c> when the pattern has matched.</returns>
    private bool Enter(ref Run run, int index, int position)
    {
        if (run.Visited[index] == position)
        {
            return false;
        }

        run.Visited[index] = position;
        var state = _states[index];
        var length = run.Text.Length;
        switch (state.Kind)
        {
            case TextPatternStateKind.Accept:
                return true;
            case TextPatternStateKind.Characters:
                run.Following[run.FollowingCount++] = index;
                return false;
            case TextPatternStateKind.Split:
                return Enter(ref run, state.Next, position) || Enter(ref run, state.Alternative, position);
            case TextPatternStateKind.Start:
                return position == 0 && Enter(ref run, state.Next, position);
            case TextPatternStateKind.End:
                return (position == length || (position == length - 1 && run.Text[position] == '\n')) && Enter(ref run, state.Next, position);
            default:
                return !IsMatch(run.Text, position, state.Alternative, firstPositionOnly: true) && Enter(ref run, state.Next, position);
        }
    }

    /// <summary>
    /// The states that are active while a text is matched.
    /// </summary>
    private ref struct Run
    {
        /// <summary>Gets the text.</summary>
        internal required string Text { get; init; }

        /// <summary>Gets the position at which each state was entered last, so that no state is entered twice per position.</summary>
        internal required Span<int> Visited { get; init; }

        /// <summary>Gets or sets the states that wait for the character at the current position.</summary>
        internal required Span<int> Current { get; set; }

        /// <summary>Gets or sets the states that wait for the character after it.</summary>
        internal required Span<int> Following { get; set; }

        /// <summary>Gets or sets the number of entries in <see cref="Current"/>.</summary>
        internal int CurrentCount { get; set; }

        /// <summary>Gets or sets the number of entries in <see cref="Following"/>.</summary>
        internal int FollowingCount { get; set; }

        /// <summary>Moves to the next position.</summary>
        internal void Advance()
        {
            var previous = Current;
            Current = Following;
            Following = previous;
            CurrentCount = FollowingCount;
            FollowingCount = 0;
        }
    }
}
