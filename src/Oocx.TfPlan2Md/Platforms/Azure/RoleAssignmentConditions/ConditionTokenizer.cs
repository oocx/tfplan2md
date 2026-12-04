using System.Text;

namespace Oocx.TfPlan2Md.Platforms.Azure.RoleAssignmentConditions;

/// <summary>
/// Kinds of tokens in an ABAC condition.
/// </summary>
internal enum ConditionTokenKind
{
    /// <summary>Opening parenthesis.</summary>
    OpenParen,

    /// <summary>Closing parenthesis.</summary>
    CloseParen,

    /// <summary>Opening brace of a value list or function argument list.</summary>
    OpenBrace,

    /// <summary>Closing brace.</summary>
    CloseBrace,

    /// <summary>Comma between values.</summary>
    Comma,

    /// <summary>Single-quoted string; the token text excludes the quotes.</summary>
    String,

    /// <summary>Attribute reference; the token carries source and key.</summary>
    Attribute,

    /// <summary><c>AND</c> or <c>&amp;&amp;</c>.</summary>
    And,

    /// <summary><c>OR</c> or <c>||</c>.</summary>
    Or,

    /// <summary><c>NOT</c> or <c>!</c>.</summary>
    Not,

    /// <summary>Any other run of characters: identifiers, operators, GUIDs, numbers.</summary>
    Word,
}

/// <summary>
/// One token of an ABAC condition.
/// </summary>
/// <param name="Kind">The token kind.</param>
/// <param name="Text">The token text (string content, word, or attribute source).</param>
/// <param name="Key">The attribute key for <see cref="ConditionTokenKind.Attribute"/> tokens.</param>
internal sealed record ConditionToken(ConditionTokenKind Kind, string Text, string? Key = null);

/// <summary>
/// Splits ABAC condition text into tokens. Returns <c>null</c> for anything it cannot tokenize,
/// because a condition that is not fully understood must not be summarised (spec D3).
/// Related feature: docs/features/159-abac-condition-display/design.md (section 2.1).
/// </summary>
internal static class ConditionTokenizer
{
    /// <summary>Characters that end a word because they have their own meaning.</summary>
    private const string Delimiters = "(){}[],'\"@!&|";

    /// <summary>
    /// Tokenizes the condition text.
    /// </summary>
    /// <param name="text">The condition text.</param>
    /// <returns>The tokens, or <c>null</c> when the text contains an unterminated string, a stray character or a malformed attribute.</returns>
    internal static IReadOnlyList<ConditionToken>? Tokenize(string text)
    {
        List<ConditionToken> tokens = [];
        var index = 0;
        while (index < text.Length)
        {
            var current = text[index];
            if (char.IsWhiteSpace(current))
            {
                index++;
                continue;
            }

            var token = ReadToken(text, ref index);
            if (token is null)
            {
                return null;
            }

            tokens.Add(token);
        }

        return tokens;
    }

    /// <summary>
    /// Reads the token that starts at <paramref name="index"/>.
    /// </summary>
    /// <param name="text">The condition text.</param>
    /// <param name="index">The start position; advanced past the token.</param>
    /// <returns>The token, or <c>null</c> when the input is malformed.</returns>
    private static ConditionToken? ReadToken(string text, ref int index)
    {
        var current = text[index];
        var next = index + 1 < text.Length ? text[index + 1] : '\0';
        switch (current)
        {
            case '(':
                index++;
                return new(ConditionTokenKind.OpenParen, "(");
            case ')':
                index++;
                return new(ConditionTokenKind.CloseParen, ")");
            case '{':
                index++;
                return new(ConditionTokenKind.OpenBrace, "{");
            case '}':
                index++;
                return new(ConditionTokenKind.CloseBrace, "}");
            case ',':
                index++;
                return new(ConditionTokenKind.Comma, ",");
            case '!':
                index++;
                return new(ConditionTokenKind.Not, "!");
            case '&' when next == '&':
                index += 2;
                return new(ConditionTokenKind.And, "&&");
            case '|' when next == '|':
                index += 2;
                return new(ConditionTokenKind.Or, "||");
            case '\'':
                return ReadString(text, ref index);
            case '@':
                index++;
                return ReadAttributeOrNull(text, ref index);
            default:
                return Delimiters.Contains(current, StringComparison.Ordinal) ? null : ReadWord(text, ref index);
        }
    }

    /// <summary>
    /// Reads a single-quoted string.
    /// </summary>
    /// <param name="text">The condition text.</param>
    /// <param name="index">The position of the opening quote; advanced past the closing quote.</param>
    /// <returns>The string token, or <c>null</c> when the string is unterminated.</returns>
    private static ConditionToken? ReadString(string text, ref int index)
    {
        var end = text.IndexOf('\'', index + 1, StringComparison.Ordinal);
        if (end < 0)
        {
            return null;
        }

        var content = text[(index + 1)..end];
        index = end + 1;
        return new(ConditionTokenKind.String, content);
    }

    /// <summary>
    /// Reads a word; a word directly followed by <c>[</c> is an attribute reference without <c>@</c>.
    /// </summary>
    /// <param name="text">The condition text.</param>
    /// <param name="index">The start of the word; advanced past it.</param>
    /// <returns>The word, keyword or attribute token, or <c>null</c> for a malformed attribute.</returns>
    private static ConditionToken? ReadWord(string text, ref int index)
    {
        var start = index;
        var builder = new StringBuilder();
        while (index < text.Length && !char.IsWhiteSpace(text[index]) && !Delimiters.Contains(text[index], StringComparison.Ordinal))
        {
            builder.Append(text[index]);
            index++;
        }

        if (index < text.Length && text[index] == '[')
        {
            index = start;
            return ReadAttributeOrNull(text, ref index);
        }

        var word = builder.ToString();
        return word.ToUpperInvariant() switch
        {
            "AND" => new(ConditionTokenKind.And, word),
            "OR" => new(ConditionTokenKind.Or, word),
            "NOT" => new(ConditionTokenKind.Not, word),
            _ => new(ConditionTokenKind.Word, word),
        };
    }

    /// <summary>
    /// Reads <c>Source[key]</c>. The key ends at the first <c>]</c>, so markers such as
    /// <c>&lt;$key_case_sensitive$&gt;</c> stay inside it.
    /// </summary>
    /// <param name="text">The condition text.</param>
    /// <param name="index">The start of the source name; advanced past the closing bracket.</param>
    /// <returns>The attribute token, or <c>null</c> when the source or the brackets are missing.</returns>
    private static ConditionToken? ReadAttributeOrNull(string text, ref int index)
    {
        var start = index;
        while (index < text.Length && char.IsLetter(text[index]))
        {
            index++;
        }

        var source = text[start..index];
        if (source.Length == 0 || index >= text.Length || text[index] != '[')
        {
            return null;
        }

        var end = text.IndexOf(']', index + 1, StringComparison.Ordinal);
        if (end < 0)
        {
            return null;
        }

        var key = text[(index + 1)..end];
        index = end + 1;
        return new(ConditionTokenKind.Attribute, source, key);
    }
}
