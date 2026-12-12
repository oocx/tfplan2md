using System.Globalization;
using System.Text;

namespace Oocx.TfPlan2Md.Parsing;

/// <summary>
/// Writes element names in Terraform's key form, for example <c>["app-private-http"]</c>, so a name-matched list
/// element can be identified in an attribute path.
/// Related feature: docs/features/158-name-matched-object-lists/design.md (section 1),
/// docs/adr-012-name-keyed-attribute-paths.md.
/// </summary>
internal static class TerraformKeyPath
{
    /// <summary>
    /// Formats an element name as a Terraform key segment. Quotes, backslashes, control characters and template
    /// sequences are escaped, so the key cannot end early or be confused with another segment.
    /// </summary>
    /// <param name="name">The raw element name.</param>
    /// <returns>The key segment including brackets and quotes.</returns>
    internal static string FormatKey(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        var builder = new StringBuilder(name.Length + 4);
        builder.Append("[\"");
        for (var index = 0; index < name.Length; index++)
        {
            var character = name[index];
            var next = index + 1 < name.Length ? name[index + 1] : '\0';
            switch (character)
            {
                case '\\':
                    builder.Append("\\\\");
                    break;
                case '"':
                    builder.Append("\\\"");
                    break;
                case '\n':
                    builder.Append("\\n");
                    break;
                case '\r':
                    builder.Append("\\r");
                    break;
                case '\t':
                    builder.Append("\\t");
                    break;
                case '$' when next == '{':
                    builder.Append("$$");
                    break;
                case '%' when next == '{':
                    builder.Append("%%");
                    break;
                default:
                    if (char.IsControl(character) && character < ' ')
                    {
                        builder.Append("\\u").Append(((int)character).ToString("x4", CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        builder.Append(character);
                    }

                    break;
            }
        }

        builder.Append("\"]");
        return builder.ToString();
    }

    /// <summary>
    /// Unescapes the content inside a <see cref="FormatKey(string)"/> literal (<c>["..."]</c> without the enclosing
    /// brackets and quotes).
    /// </summary>
    /// <param name="rawInsideQuotes">The escaped characters between <c>["</c> and <c>"]</c>.</param>
    /// <param name="unescaped">The restored raw key when well formed; otherwise <c>null</c>.</param>
    /// <returns><c>true</c> when every escape sequence was valid.</returns>
    internal static bool TryUnescapeKey(string rawInsideQuotes, out string unescaped)
    {
        ArgumentNullException.ThrowIfNull(rawInsideQuotes);

        var builder = new StringBuilder(rawInsideQuotes.Length);
        for (var index = 0; index < rawInsideQuotes.Length; index++)
        {
            var character = rawInsideQuotes[index];
            if (character == '\\')
            {
                if (!TryReadEscapeSequence(rawInsideQuotes, ref index, out var decoded))
                {
                    unescaped = string.Empty;
                    return false;
                }

                builder.Append(decoded);
                continue;
            }

            if (IsTemplateEscape(rawInsideQuotes, index))
            {
                builder.Append(character);
                index++;
                continue;
            }

            builder.Append(character);
        }

        unescaped = builder.ToString();
        return true;
    }

    /// <summary>
    /// Determines whether the current character starts an escaped template opener (<c>$${</c> or <c>%%{</c>).
    /// </summary>
    /// <param name="text">The escaped key text.</param>
    /// <param name="index">The current index.</param>
    /// <returns><c>true</c> when the next two characters double a template prefix before <c>{</c>.</returns>
    private static bool IsTemplateEscape(string text, int index)
    {
        if (index + 2 >= text.Length || text[index + 2] != '{')
        {
            return false;
        }

        var ch = text[index];
        return (ch == '$' && text[index + 1] == '$') || (ch == '%' && text[index + 1] == '%');
    }

    /// <summary>
    /// Reads one backslash escape sequence at <paramref name="index"/> and advances <paramref name="index"/> to the
    /// final character consumed.
    /// </summary>
    /// <param name="text">The escaped key text.</param>
    /// <param name="index">The index of the leading backslash; updated on return.</param>
    /// <param name="decoded">The decoded character when valid.</param>
    /// <returns><c>true</c> when the escape sequence is valid.</returns>
    private static bool TryReadEscapeSequence(string text, ref int index, out char decoded)
    {
        index++;
        if (index >= text.Length)
        {
            decoded = '\0';
            return false;
        }

        switch (text[index])
        {
            case '\\':
                decoded = '\\';
                return true;
            case '"':
                decoded = '"';
                return true;
            case 'n':
                decoded = '\n';
                return true;
            case 'r':
                decoded = '\r';
                return true;
            case 't':
                decoded = '\t';
                return true;
            case 'u' when index + 4 < text.Length
                && ushort.TryParse(text.AsSpan(index + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var code):
                index += 4;
                decoded = (char)code;
                return true;
            default:
                decoded = '\0';
                return false;
        }
    }
}
