using System.Text;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Services;

/// <summary>
/// Reads single characters and character sets, and folds their case.
/// </summary>
internal sealed partial class TextPatternParser
{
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
}
