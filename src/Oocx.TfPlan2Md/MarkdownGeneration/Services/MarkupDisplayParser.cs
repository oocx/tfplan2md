using System.Net;
using System.Text;
using Oocx.TfPlan2Md.MarkdownGeneration.Identity;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Services;

/// <summary>
/// Turns the output of the markdown value formatters back into plain display parts: code spans, plain text and the
/// identifiers behind resolved names.
/// </summary>
/// <remarks>
/// A bridge while the formatters return markdown (strangler, 171 architecture §2): it reads only the markup the
/// formatters write, which is code spans, <c>&lt;code&gt;</c>, <c>&lt;b&gt;</c>, <c>&lt;br&gt;</c>, character
/// references and backslash escapes. Anything else returns <c>null</c>, so the caller shows the raw value instead of a
/// guess. Related feature: docs/features/171-html-output/architecture.md (§3.4, structured values).
/// </remarks>
internal static class MarkupDisplayParser
{
    /// <summary>The tags whose content is plain text; the tags themselves are dropped.</summary>
    private static readonly string[] DroppedTags = ["<b>", "</b>", "<strong>", "</strong>", "<em>", "</em>"];

    /// <summary>The characters that the markdown formatters escape or that start markup.</summary>
    private static readonly System.Buffers.SearchValues<char> MarkupCharacters = System.Buffers.SearchValues.Create("<>&`\\|\n\r");

    /// <summary>The line break tags.</summary>
    private static readonly string[] BreakTags = ["<br/>", "<br />", "<br>"];

    /// <summary>The line break inside a markdown code span, as the markdown escaping writes it.</summary>
    private static readonly string[] CodeBreakTags = ["<br/>"];

    /// <summary>
    /// Returns whether the formatted text of a value can be read back exactly: the value has no character that the
    /// markdown formatters escape or that starts markup.
    /// </summary>
    /// <param name="value">The raw value.</param>
    /// <returns><c>true</c> when the value can be formatted.</returns>
    internal static bool CanReadBack(string value) => value.AsSpan().IndexOfAny(MarkupCharacters) < 0;

    /// <summary>
    /// Parses a markdown table cell or an inline HTML fragment.
    /// </summary>
    /// <param name="markup">The formatter output.</param>
    /// <param name="markers">The identity markers of the run, or <c>null</c> when names are not resolved.</param>
    /// <returns>The display value, or <c>null</c> when the markup holds something this parser does not read.</returns>
    internal static DisplayValue? Parse(string markup, IdentityMarkerTable? markers)
    {
        var identities = IdentityMarkerReader.Identities(markup, markers);
        var text = IdentityMarkers.Strip(markup) ?? string.Empty;
        var parts = new List<DisplayPart>();
        var plain = new StringBuilder();
        var position = 0;
        while (position < text.Length)
        {
            if (!TryReadNext(text, ref position, plain, parts))
            {
                return null;
            }
        }

        Flush(plain, parts);
        return parts.Count == 0 ? null : new DisplayValue(parts, identities);
    }

    /// <summary>
    /// Reads the next character, escape, code span or tag.
    /// </summary>
    /// <param name="text">The markup without identity markers.</param>
    /// <param name="position">The read position; advanced past what was read.</param>
    /// <param name="plain">The plain text read so far.</param>
    /// <param name="parts">The parts read so far.</param>
    /// <returns><c>false</c> when the markup holds something this parser does not read.</returns>
    private static bool TryReadNext(string text, ref int position, StringBuilder plain, List<DisplayPart> parts)
    {
        var character = text[position];
        switch (character)
        {
            case '\\' when position + 1 < text.Length:
                plain.Append(text[position + 1]);
                position += 2;
                return true;
            case '`':
                Flush(plain, parts);
                return TryReadCodeSpan(text, ref position, parts);
            case '<':
                return TryReadTag(text, ref position, plain, parts);
            case '&':
                plain.Append(ReadCharacterReference(text, ref position));
                return true;
            case '*':
                // Emphasis is not part of a value; a formatter that writes it is not read here.
                return false;
            default:
                plain.Append(character);
                position++;
                return true;
        }
    }

    /// <summary>
    /// Reads a markdown code span: backslash escapes, character references and line break tags inside it.
    /// </summary>
    /// <param name="text">The markup.</param>
    /// <param name="position">The position of the opening backtick; advanced past the closing one.</param>
    /// <param name="parts">The parts to add the code to.</param>
    /// <returns><c>false</c> when the code span is not closed.</returns>
    private static bool TryReadCodeSpan(string text, ref int position, List<DisplayPart> parts)
    {
        var code = new StringBuilder();
        var index = position + 1;
        while (index < text.Length && text[index] != '`')
        {
            if (text[index] == '\\' && index + 1 < text.Length)
            {
                code.Append(text[index + 1]);
                index += 2;
            }
            else if (text[index] == '&')
            {
                code.Append(ReadCharacterReference(text, ref index));
            }
            else if (StartsWithAny(text, index, CodeBreakTags) is { } breakTag)
            {
                code.Append('\n');
                index += breakTag.Length;
            }
            else
            {
                code.Append(text[index]);
                index++;
            }
        }

        if (index >= text.Length)
        {
            return false;
        }

        parts.Add(new DisplayPart(DisplayPartKind.Code, code.ToString()));
        position = index + 1;
        return true;
    }

    /// <summary>
    /// Reads a tag: an HTML code element, a line break, or a dropped emphasis tag.
    /// </summary>
    /// <param name="text">The markup.</param>
    /// <param name="position">The position of <c>&lt;</c>; advanced past the tag, or past the code element.</param>
    /// <param name="plain">The plain text read so far.</param>
    /// <param name="parts">The parts read so far.</param>
    /// <returns><c>false</c> for any other tag.</returns>
    private static bool TryReadTag(string text, ref int position, StringBuilder plain, List<DisplayPart> parts)
    {
        if (string.CompareOrdinal(text, position, "<code>", 0, 6) == 0)
        {
            var end = text.IndexOf("</code>", position + 6, StringComparison.Ordinal);
            if (end < 0)
            {
                return false;
            }

            Flush(plain, parts);
            var inner = text[(position + 6)..end];
            if (inner.Contains('<', StringComparison.Ordinal))
            {
                return false;
            }

            parts.Add(new DisplayPart(DisplayPartKind.Code, WebUtility.HtmlDecode(inner)));
            position = end + 7;
            return true;
        }

        if (StartsWithAny(text, position, BreakTags) is { } breakTag)
        {
            plain.Append('\n');
            position += breakTag.Length;
            return true;
        }

        if (StartsWithAny(text, position, DroppedTags) is { } dropped)
        {
            position += dropped.Length;
            return true;
        }

        return false;
    }

    /// <summary>
    /// Reads a character reference such as <c>&amp;amp;</c> or <c>&amp;#124;</c>; a lone ampersand stays as it is.
    /// </summary>
    /// <param name="text">The markup.</param>
    /// <param name="position">The position of the ampersand; advanced past the reference.</param>
    /// <returns>The decoded text.</returns>
    private static string ReadCharacterReference(string text, ref int position)
    {
        var length = text.AsSpan(position).IndexOf(';');
        var end = length < 0 ? -1 : position + length;
        if (end > position && end - position <= 10)
        {
            var reference = text[position..(end + 1)];
            var decoded = WebUtility.HtmlDecode(reference);
            if (!string.Equals(decoded, reference, StringComparison.Ordinal))
            {
                position = end + 1;
                return decoded;
            }
        }

        position++;
        return "&";
    }

    /// <summary>
    /// Returns the first of <paramref name="candidates"/> that starts at <paramref name="position"/>.
    /// </summary>
    /// <param name="text">The markup.</param>
    /// <param name="position">The position.</param>
    /// <param name="candidates">The candidates.</param>
    /// <returns>The candidate, or <c>null</c>.</returns>
    private static string? StartsWithAny(string text, int position, string[] candidates)
    {
        foreach (var candidate in candidates)
        {
            if (string.CompareOrdinal(text, position, candidate, 0, candidate.Length) == 0)
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>
    /// Adds the plain text read so far as a part.
    /// </summary>
    /// <param name="plain">The plain text; cleared.</param>
    /// <param name="parts">The parts.</param>
    private static void Flush(StringBuilder plain, List<DisplayPart> parts)
    {
        if (plain.Length > 0)
        {
            parts.Add(new DisplayPart(DisplayPartKind.Text, plain.ToString()));
            plain.Clear();
        }
    }
}
