using System.Text;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Services;

/// <summary>
/// Compiles the text of a <see cref="TextPattern"/> into states.
/// </summary>
/// <remarks>
/// Supported syntax: <c>(?i)</c> at the start, literals, <c>\</c> before ASCII punctuation, <c>\d</c>, <c>.</c>,
/// <c>[...]</c> and <c>[^...]</c> with ranges, <c>^</c>, <c>$</c>, <c>|</c>, <c>(...)</c>, <c>(?:...)</c>,
/// <c>(?!...)</c>, <c>?</c>, <c>*</c>, <c>+</c>, <c>{n}</c>, <c>{n,}</c> and <c>{n,m}</c>.
/// Everything else is rejected instead of being read as something else, so a new pattern either works like a .NET
/// regular expression or fails when it is registered.
/// Each parsed part is a function that receives the state that follows and returns its own first state. A repeated part
/// is compiled once per repetition.
/// </remarks>
/// <param name="pattern">The pattern.</param>
internal sealed class TextPatternParser(string pattern)
{
    /// <summary>Marks a quantifier without an upper limit.</summary>
    private const int Unlimited = -1;

    /// <summary>The next character to read.</summary>
    private int _position;

    /// <summary>Gets the compiled states.</summary>
    internal List<TextPatternState> States { get; } = [];

    /// <summary>Gets a value indicating whether the pattern ignores case.</summary>
    internal bool IgnoreCase { get; private set; }

    /// <summary>
    /// Compiles the pattern.
    /// </summary>
    /// <returns>Index of the first state.</returns>
    /// <exception cref="ArgumentException">Thrown when the pattern uses unsupported syntax.</exception>
    internal int Parse()
    {
        IgnoreCase = TryRead("(?i)");
        var compile = ParseAlternatives();
        if (_position < pattern.Length)
        {
            throw Unsupported();
        }

        return compile(Add(new() { Kind = TextPatternStateKind.Accept }));
    }

    /// <summary>Parses parts separated by <c>|</c>.</summary>
    private Func<int, int> ParseAlternatives()
    {
        var first = ParseSequence();
        if (!TryRead("|"))
        {
            return first;
        }

        var others = ParseAlternatives();
        return next => Add(new() { Kind = TextPatternStateKind.Split, Alternative = others(next), Next = first(next) });
    }

    /// <summary>Parses consecutive parts up to <c>|</c>, <c>)</c> or the end.</summary>
    private Func<int, int> ParseSequence()
    {
        var parts = new List<Func<int, int>>();
        while (_position < pattern.Length && pattern[_position] is not ('|' or ')'))
        {
            parts.Add(ParseRepetition());
        }

        return next =>
        {
            for (var index = parts.Count - 1; index >= 0; index--)
            {
                next = parts[index](next);
            }

            return next;
        };
    }

    /// <summary>Parses one part with an optional quantifier.</summary>
    private Func<int, int> ParseRepetition()
    {
        var canRepeat = pattern[_position] is not ('^' or '$') && string.CompareOrdinal(pattern, _position, "(?!", 0, 3) != 0;
        var part = ParsePart();
        if (!TryReadQuantifier(out var minimum, out var maximum))
        {
            return part;
        }

        // A second quantifier would be a lazy or possessive one.
        if (!canRepeat || (_position < pattern.Length && pattern[_position] is '?' or '*' or '+' or '{'))
        {
            throw Unsupported();
        }

        return next => Repeat(part, minimum, maximum, next);
    }

    /// <summary>Compiles a part <paramref name="minimum"/> to <paramref name="maximum"/> times.</summary>
    private int Repeat(Func<int, int> part, int minimum, int maximum, int next)
    {
        var start = next;
        if (maximum == Unlimited)
        {
            var loop = new TextPatternState { Kind = TextPatternStateKind.Split, Alternative = next };
            start = Add(loop);
            loop.Next = part(start);
        }

        for (var count = minimum; count < maximum; count++)
        {
            start = Add(new() { Kind = TextPatternStateKind.Split, Next = part(start), Alternative = next });
        }

        for (var count = 0; count < minimum; count++)
        {
            start = part(start);
        }

        return start;
    }

    /// <summary>Reads a quantifier when there is one.</summary>
    private bool TryReadQuantifier(out int minimum, out int maximum)
    {
        (minimum, maximum) = (0, Unlimited);
        if (TryRead("*"))
        {
            return true;
        }

        if (TryRead("+"))
        {
            minimum = 1;
            return true;
        }

        if (TryRead("?"))
        {
            maximum = 1;
            return true;
        }

        if (!TryRead("{"))
        {
            return false;
        }

        minimum = ReadNumber();
        if (!TryRead(","))
        {
            maximum = minimum;
        }
        else if (_position < pattern.Length && pattern[_position] != '}')
        {
            maximum = ReadNumber();
        }

        if (!TryRead("}") || (maximum != Unlimited && maximum < minimum))
        {
            throw Unsupported();
        }

        return true;
    }

    /// <summary>Reads the number of a quantifier.</summary>
    private int ReadNumber()
    {
        var start = _position;
        while (_position < pattern.Length && char.IsAsciiDigit(pattern[_position]))
        {
            _position++;
        }

        return int.TryParse(pattern.AsSpan(start, _position - start), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var number)
            ? number
            : throw Unsupported();
    }

    /// <summary>Parses a literal, an assertion, a character set or a group.</summary>
    private Func<int, int> ParsePart()
    {
        var character = pattern[_position++];
        switch (character)
        {
            case '^':
                return next => Add(new() { Kind = TextPatternStateKind.Start, Next = next });
            case '$':
                return next => Add(new() { Kind = TextPatternStateKind.End, Next = next });
            case '.':
                return Characters("\n\n", isNegated: true);
            case '(':
                return ParseGroup();
            case '[':
                return ParseSet();
            case '\\' when TryRead("d"):
                return Characters(null, isNegated: false);
            case '\\':
                character = ReadEscaped();
                return Characters(new string(character, 2), isNegated: false);
            case '?' or '*' or '+' or '{' or '}' or ']':
                throw Unsupported();
            default:
                character = Accepted(character);
                return Characters(new string(character, 2), isNegated: false);
        }
    }

    /// <summary>Parses the rest of a group after its opening parenthesis.</summary>
    private Func<int, int> ParseGroup()
    {
        var isNotAhead = TryRead("?!");
        if (!isNotAhead && !TryRead("?:") && TryRead("?"))
        {
            throw Unsupported();
        }

        var body = ParseAlternatives();
        if (!TryRead(")"))
        {
            throw Unsupported();
        }

        return isNotAhead
            ? next => Add(new()
            {
                Kind = TextPatternStateKind.NotAhead,
                Alternative = body(Add(new() { Kind = TextPatternStateKind.Accept })),
                Next = next,
            })
            : body;
    }

    /// <summary>Parses the rest of a character set after its opening bracket.</summary>
    private Func<int, int> ParseSet()
    {
        var isNegated = TryRead("^");
        var ranges = new StringBuilder();
        do
        {
            var first = ReadSetCharacter();
            var last = first;
            if (_position + 1 < pattern.Length && pattern[_position] == '-' && pattern[_position + 1] != ']')
            {
                _position++;
                last = ReadSetCharacter();
            }

            if (last < first || (IgnoreCase && first != last && !(IsSameCase(first, last) || last < 'A')))
            {
                throw Unsupported();
            }

            ranges.Append(first).Append(last);
        }
        while (!TryRead("]"));

        return Characters(ranges.ToString(), isNegated);
    }

    /// <summary>Reads one character of a set. An unescaped bracket would be an empty set, a subtraction or a POSIX class.</summary>
    private char ReadSetCharacter()
    {
        if (_position >= pattern.Length || pattern[_position] is '[' or ']')
        {
            throw Unsupported();
        }

        var character = pattern[_position++];
        return character == '\\' ? ReadEscaped() : Accepted(character);
    }

    /// <summary>Reads the character after a backslash. An escaped letter or digit has a meaning of its own.</summary>
    private char ReadEscaped()
        => _position < pattern.Length && char.IsAscii(pattern[_position]) && !char.IsAsciiLetterOrDigit(pattern[_position]) && pattern[_position] != '_'
            ? pattern[_position++]
            : throw Unsupported();

    /// <summary>Checks a literal. Case folding is only known to equal .NET for ASCII characters.</summary>
    private char Accepted(char character)
        => !IgnoreCase || char.IsAscii(character) ? character : throw Unsupported();

    /// <summary>Checks whether a range stays within the upper case or the lower case letters, so that it can be folded.</summary>
    private static bool IsSameCase(char first, char last)
        => (char.IsAsciiLetterLower(first) && char.IsAsciiLetterLower(last)) || (char.IsAsciiLetterUpper(first) && char.IsAsciiLetterUpper(last));

    /// <summary>Creates a part that consumes one character.</summary>
    private Func<int, int> Characters(string? ranges, bool isNegated)
    {
        if (IgnoreCase && ranges is not null)
        {
            var folded = ranges.ToCharArray();
            for (var index = 0; index < folded.Length; index++)
            {
                folded[index] = TextPattern.Fold(folded[index]);
            }

            ranges = new string(folded);
        }

        return next => Add(new() { Kind = TextPatternStateKind.Characters, Ranges = ranges, IsNegated = isNegated, Next = next });
    }

    /// <summary>Adds a state.</summary>
    private int Add(TextPatternState state)
    {
        States.Add(state);
        return States.Count - 1;
    }

    /// <summary>Reads a fixed text when it comes next.</summary>
    private bool TryRead(string text)
    {
        if (string.CompareOrdinal(pattern, _position, text, 0, text.Length) != 0)
        {
            return false;
        }

        _position += text.Length;
        return true;
    }

    /// <summary>Creates the exception for syntax outside the subset.</summary>
    private ArgumentException Unsupported() => new($"Unsupported pattern syntax near position {_position}.", nameof(pattern));
}
