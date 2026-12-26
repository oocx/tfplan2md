using System.Text;
using Oocx.TfPlan2Md.Reporting.Masking;

namespace Oocx.TfPlan2Md.HtmlGeneration;

/// <summary>
/// Encodes text for HTML content and double-quoted attribute values. Only <see cref="HtmlWriter"/> uses it.
/// Related feature: docs/features/171-html-output/architecture.md (§3.4, <c>HtmlWriter</c> and Security).
/// </summary>
internal static class HtmlEncoder
{
    /// <summary>
    /// Appends text with sensitive-value tokens resolved and the characters that HTML gives meaning encoded. Characters
    /// HTML does not allow at all (controls, lone surrogates, noncharacters in any plane) become U+FFFD, so the output
    /// always parses and validates; a value made of them cannot be shown faithfully in HTML anyway.
    /// </summary>
    /// <param name="html">The output.</param>
    /// <param name="value">The text to append.</param>
    /// <param name="attribute">Whether the text is a double-quoted attribute value, which also needs <c>"</c> encoded.</param>
    internal static void Append(StringBuilder html, string value, bool attribute)
    {
        var text = SensitiveValueTokens.Resolve(value)!;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            switch (c)
            {
                case '&':
                    html.Append("&amp;");
                    break;
                case '<':
                    html.Append("&lt;");
                    break;
                case '>':
                    html.Append("&gt;");
                    break;
                case '"' when attribute:
                    html.Append("&quot;");
                    break;
                case '\t' or '\n' or '\r':
                    html.Append(c);
                    break;
                case < ' ' or (>= '\u007F' and <= '\u009F') or (>= '\uFDD0' and <= '\uFDEF') or '\uFFFE' or '\uFFFF':
                    html.Append('\uFFFD');
                    break;
                case >= '\uD800' and <= '\uDBFF' when i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]):
                    AppendSurrogatePair(html, c, text[++i]);
                    break;
                case >= '\uD800' and <= '\uDFFF':
                    html.Append('\uFFFD');
                    break;
                default:
                    html.Append(c);
                    break;
            }
        }
    }

    /// <summary>
    /// Appends a character outside the Basic Multilingual Plane, or U+FFFD for the two noncharacters at the end of each
    /// plane (U+1FFFE, U+1FFFF, …, U+10FFFF).
    /// </summary>
    /// <param name="html">The output.</param>
    /// <param name="high">The high surrogate.</param>
    /// <param name="low">The low surrogate that follows it.</param>
    private static void AppendSurrogatePair(StringBuilder html, char high, char low)
    {
        if ((char.ConvertToUtf32(high, low) & 0xFFFE) == 0xFFFE)
        {
            html.Append('\uFFFD');
        }
        else
        {
            html.Append(high).Append(low);
        }
    }
}
