using System.Text;

namespace Oocx.TfPlan2Md.MarkdownGeneration;

/// <summary>
/// Escaping of attribute paths, including name-keyed segments, for Markdown text.
/// Related feature: docs/features/158-name-matched-object-lists/design.md (section 7).
/// </summary>
internal static partial class MarkdownHelpers
{
    /// <summary>
    /// Escapes an attribute path for plain table and heading text. Outside key segments, the path is escaped as it
    /// always was: <see cref="EscapeMarkdown"/> plus <c>][</c> → <c>]\[</c>, so adjacent index brackets such as
    /// <c>matrix[1][0]</c> cannot parse as a reference link. Inside a key segment (<c>["…"]</c>), angle brackets are
    /// written as entities and <c>* _ [ ] ( ) ! # ~</c> are backslash-escaped, so an element name can never form a
    /// link, emphasis or HTML.
    /// </summary>
    /// <param name="path">The attribute path.</param>
    /// <returns>The Markdown-safe path.</returns>
    public static string EscapeAttributePath(string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return string.Empty;
        }

        if (!path.Contains("[\"", StringComparison.Ordinal))
        {
            return EscapeOutsideKey(path);
        }

        var builder = new StringBuilder(path.Length + 8);
        var position = 0;
        while (position < path.Length)
        {
            var keyStart = path.IndexOf("[\"", position, StringComparison.Ordinal);
            var keyEnd = keyStart < 0 ? -1 : FindKeyEnd(path, keyStart + 2);
            if (keyStart < 0 || keyEnd < 0)
            {
                builder.Append(EscapeOutsideKey(path[position..]));
                break;
            }

            builder.Append(EscapeOutsideKey(path[position..keyStart]));
            builder.Append(builder.Length > 0 && builder[^1] == ']' ? "\\[\"" : "[\"");
            builder.Append(EscapeKeyContent(path[(keyStart + 2)..keyEnd]));
            builder.Append("\"]");
            position = keyEnd + 2;
        }

        return builder.ToString();
    }

    /// <summary>
    /// Returns the index of the closing quote of a key segment whose content starts at <paramref name="start"/>.
    /// </summary>
    /// <param name="path">The attribute path containing key segments.</param>
    /// <param name="start">The character index immediately following the opening <c>["</c>.</param>
    /// <returns>The index of the closing quote before <c>]</c>, or <c>-1</c> if unclosed.</returns>
    private static int FindKeyEnd(string path, int start)
    {
        for (var index = start; index < path.Length; index++)
        {
            if (path[index] == '\\')
            {
                index++;
                continue;
            }

            if (path[index] == '"' && index + 1 < path.Length && path[index + 1] == ']')
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>
    /// Escapes attribute path segments outside key literals, preserving existing indexed-path escaping.
    /// </summary>
    /// <param name="text">The path segment outside key quotes.</param>
    /// <returns>The escaped path text.</returns>
    private static string EscapeOutsideKey(string text)
        => EscapeMarkdown(text).Replace("][", "]\\[", StringComparison.Ordinal);

    /// <summary>
    /// Escapes Markdown syntax and HTML angle brackets inside a key segment so element names cannot break tables or markup.
    /// </summary>
    /// <param name="content">The raw content inside <c>["..."]</c>.</param>
    /// <returns>The escaped key content.</returns>
    private static string EscapeKeyContent(string content)
    {
        var escaped = EscapeMarkdown(content);
        var builder = new StringBuilder(escaped.Length + 8);
        foreach (var character in escaped)
        {
            switch (character)
            {
                case '<':
                    builder.Append("&lt;");
                    break;
                case '>':
                    builder.Append("&gt;");
                    break;
                case '*' or '_' or '[' or ']' or '(' or ')' or '!' or '#' or '~':
                    builder.Append('\\').Append(character);
                    break;
                default:
                    builder.Append(character);
                    break;
            }
        }

        return builder.ToString();
    }

    /// <summary>
    /// Encodes a name-keyed attribute path for text that is used both inside HTML (a <c>&lt;summary&gt;</c>) and as a
    /// Markdown paragraph. Characters that HTML or Markdown would interpret are written as numeric entities, which
    /// render literally in both contexts. Paths without a key segment are returned unchanged.
    /// Related feature: docs/features/158-name-matched-object-lists/design.md (section 7).
    /// </summary>
    /// <param name="path">The attribute path.</param>
    /// <returns>The encoded path.</returns>
    public static string EncodeKeyedPathText(string? path)
    {
        if (string.IsNullOrEmpty(path) || !path.Contains("[\"", StringComparison.Ordinal))
        {
            return path ?? string.Empty;
        }

        // Inside a key segment (including its brackets and quotes) every character that HTML or Markdown could
        // interpret is an entity; outside it only HTML-significant characters are, so plain paths stay readable.
        var builder = new StringBuilder(path.Length + 16);
        var position = 0;
        while (position < path.Length)
        {
            var keyStart = path.IndexOf("[\"", position, StringComparison.Ordinal);
            var keyEnd = keyStart < 0 ? -1 : FindKeyEnd(path, keyStart + 2);
            var outsideEnd = keyStart < 0 || keyEnd < 0 ? path.Length : keyStart;
            AppendEntities(builder, path.AsSpan(position, outsideEnd - position), inKey: false);
            if (outsideEnd == path.Length)
            {
                break;
            }

            AppendEntities(builder, path.AsSpan(keyStart, keyEnd + 2 - keyStart), inKey: true);
            position = keyEnd + 2;
        }

        return builder.ToString();
    }

    /// <summary>
    /// Appends characters from <paramref name="text"/>, encoding HTML/Markdown metacharacters as numeric character references.
    /// </summary>
    /// <param name="builder">The destination string builder.</param>
    /// <param name="text">The text span to encode.</param>
    /// <param name="inKey"><c>true</c> when encoding a key segment; <c>false</c> outside key segments.</param>
    private static void AppendEntities(StringBuilder builder, ReadOnlySpan<char> text, bool inKey)
    {
        foreach (var character in text)
        {
            var encode = character is '<' or '>' or '&'
                || (inKey && character is '"' or '\'' or '[' or ']' or '(' or ')' or '*' or '_' or '|' or '`' or '\\' or '#' or '!' or '~');
            if (encode)
            {
                builder.Append("&#").Append((int)character).Append(';');
            }
            else
            {
                builder.Append(character);
            }
        }
    }
}
