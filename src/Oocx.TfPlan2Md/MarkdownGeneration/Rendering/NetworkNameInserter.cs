using System.Globalization;
using System.Text;
using Oocx.TfPlan2Md.Reporting.Networks;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Rendering;

/// <summary>
/// Adds the names of networks and addresses to finished markdown.
/// </summary>
/// <remarks>
/// Every formatter marks an address with the same icon, so the names need no change in any of them. A comparison of two
/// values can put tags inside an address (<c>10.0.&lt;span&gt;1&lt;/span&gt;.0/24</c>), which are skipped here.
/// Related feature: docs/features/171-html-output/specification-network-names.md (§5).
/// </remarks>
internal static class NetworkNameInserter
{
    private const string Marker = "🌐\u00A0";
    private const string EndTag = "</span>";
    private const string StartTag = "<span";

    /// <summary>
    /// Adds the names.
    /// </summary>
    /// <param name="markdown">The markdown.</param>
    /// <param name="names">The names.</param>
    /// <param name="card">The resources whose names the text shows anyway, or <c>null</c>.</param>
    /// <returns>The markdown with names.</returns>
    internal static string Insert(string markdown, NetworkNames names, IReadOnlySet<string>? card)
    {
        var next = names.IsEmpty ? -1 : markdown.IndexOf(Marker, StringComparison.Ordinal);
        if (next < 0)
        {
            return markdown;
        }

        var result = new StringBuilder(markdown.Length + 256);
        var copied = 0;
        while (next >= 0)
        {
            var (address, end) = ReadAddress(markdown, next + Marker.Length);
            if (address.Length > 0 && names.Find(address, card) is { } name)
            {
                var isCode = next > 0 && markdown[next - 1] == '`';
                result.Append(markdown, copied, end - copied).Append("\u00A0(").Append(isCode ? InCode(name.Text) : InText(name.Text)).Append(')');
                copied = end;
            }

            next = markdown.IndexOf(Marker, end, StringComparison.Ordinal);
        }

        return result.Append(markdown, copied, markdown.Length - copied).ToString();
    }

    /// <summary>
    /// Reads the address after the icon.
    /// </summary>
    /// <returns>The address, empty if the text is something else, and the position after it and its tags.</returns>
    private static (string Address, int End) ReadAddress(string text, int start)
    {
        var address = new StringBuilder();
        var position = start;
        var end = start;
        var open = 0;
        while (position < text.Length)
        {
            var character = text[position];
            if (char.IsAsciiHexDigit(character) || character is '.' or ':' or '/')
            {
                address.Append(character);
                position++;
                end = position;
            }
            else if (open > 0 && string.CompareOrdinal(text, position, EndTag, 0, EndTag.Length) == 0)
            {
                open--;
                position += EndTag.Length;
                end = position;
            }
            else if (string.CompareOrdinal(text, position, StartTag, 0, StartTag.Length) == 0 && text.AsSpan(position).IndexOf('>') is var length and > 0)
            {
                open++;
                position += length + 1;
            }
            else
            {
                break;
            }
        }

        // A range from one address to another, or a word that only starts like an address.
        var isOther = position < text.Length && (char.IsLetterOrDigit(text[position]) || text[position] is '-' or '_' or '%');
        return (isOther ? string.Empty : address.ToString(), end);
    }

    /// <summary>
    /// Writes a name inside a code span, where markdown knows no character references.
    /// </summary>
    private static string InCode(string name) => name.Replace('`', '\'').Replace('|', '¦');

    /// <summary>
    /// Writes a name outside a code span, so that no character of it can start a tag, a link, a mention or emphasis.
    /// </summary>
    private static string InText(string name)
    {
        var text = new StringBuilder(name.Length);
        foreach (var character in name)
        {
            var isPlain = char.IsLetterOrDigit(character) || char.IsSurrogate(character) || character is ' ' or '-' or '/' or ',' or '.';
            if (isPlain)
            {
                text.Append(character);
            }
            else
            {
                text.Append(CultureInfo.InvariantCulture, $"&#{(int)character};");
            }

            // Platforms look for mentions and references in the finished text, so the reference alone does not help.
            if (character is '@' or '#' or '!')
            {
                text.Append('\u2060');
            }
        }

        return text.Replace("www.", "www&#46;").ToString();
    }
}
