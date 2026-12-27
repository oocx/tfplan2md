namespace Oocx.TfPlan2Md.MarkdownGeneration;

/// <summary>
/// Code formatting helpers for markdown and HTML contexts.
/// </summary>
internal static partial class MarkdownHelpers
{
    /// <summary>The characters that a markdown code span cannot show in every place.</summary>
    private static readonly System.Buffers.SearchValues<char> CodeLiteralSpecials = System.Buffers.SearchValues.Create("`&|\\<>\r\n");

    /// <summary>The characters that are encoded in an HTML code element inside markdown.</summary>
    private const string CodeLiteralEncoded = "`&|\\<>\r\n*_[]~\"";

    /// <summary>
    /// Formats text as HTML code for usage inside summary tags where markdown backticks are unreliable.
    /// Related feature: docs/features/024-visual-report-enhancements/specification.md.
    /// </summary>
    /// <param name="text">The raw text to wrap in a code span.</param>
    /// <returns>HTML code-wrapped text, or an empty string when input is null or empty.</returns>
    public static string FormatCodeSummary(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        return $"<code>{EscapeHtmlForCode(text)}</code>";
    }

    /// <summary>
    /// Formats text as markdown inline code for table rendering.
    /// Related feature: docs/features/024-visual-report-enhancements/specification.md.
    /// </summary>
    /// <param name="text">The raw text to wrap in inline code.</param>
    /// <returns>Markdown inline code string, or an empty string when input is null or empty.</returns>
    public static string FormatCodeTable(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        return $"`{EscapeMarkdown(text)}`";
    }

    /// <summary>
    /// Formats a resolved identity label as code for table rendering, safe for any name.
    /// </summary>
    /// <remarks>
    /// Names from the mapping file and the plan are untrusted. A markdown code span cannot escape a backtick, so the
    /// rest of such a name would become markdown or HTML, and it shows an encoded ampersand literally. A label with
    /// one of these characters is written as an HTML code element with every markdown character encoded.
    /// Related feature: docs/features/147-guid-display-name-resolution/specification.md (Sensitivity).
    /// </remarks>
    /// <param name="label">The label, which may contain a legend marker.</param>
    /// <returns>The code-formatted label.</returns>
    internal static string FormatNameCodeTable(string label)
    {
        if (!label.AsSpan().ContainsAny('`', '&'))
        {
            return FormatCodeTable(label);
        }

        var encoded = new System.Text.StringBuilder(EscapeHtmlForCode(label));
        foreach (var character in @"`\*_[]~")
        {
            encoded.Replace(character.ToString(), $"&#{(int)character};");
        }

        return $"<code>{encoded}</code>";
    }

    /// <summary>
    /// Formats a plan value as code that reads the same in a quote, in a paragraph and in a table cell, whatever
    /// characters it has. A markdown code span shows its escapes literally outside a table and cannot hold a backtick, so
    /// a value with a special character is written as an HTML code element with every such character encoded.
    /// Related feature: docs/features/171-html-output/specification-terraform-1-17.md.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The code-formatted value.</returns>
    internal static string FormatCodeLiteral(string value)
    {
        if (!value.AsSpan().ContainsAny(CodeLiteralSpecials))
        {
            return $"`{value}`";
        }

        var encoded = new System.Text.StringBuilder();
        foreach (var character in value)
        {
            encoded.Append(CodeLiteralEncoded.Contains(character, StringComparison.Ordinal) ? $"&#{(int)character};" : character.ToString());
        }

        return $"<code>{encoded}</code>";
    }

    /// <summary>
    /// Formats child resource table values, preserving HTML diffs while wrapping plain text in backticks.
    /// Related feature: docs/features/068-parent-child-resource-grouping/specification.md.
    /// </summary>
    /// <param name="value">The value from the child row extractor (may be HTML diff or plain text).</param>
    /// <returns>Formatted value suitable for markdown tables - HTML diffs pass through, plain values get backticks.</returns>
    /// <remarks>
    /// Child row extractors return two types of values:
    /// 1. HTML-formatted diffs (from FormatDiff) containing code/span tags - these pass through unchanged
    /// 2. Plain formatted values (from FormatAttributeValueTableWithRegistry) already with backticks - these pass through
    /// 3. Unformatted plain text - these need backtick wrapping
    /// This method ensures consistent backtick usage across all non-diff values.
    /// </remarks>
    public static string FormatChildValue(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value ?? string.Empty;
        }

        // If the value contains HTML tags (diff or code formatting), pass it through unchanged
        if (value.Contains("<code", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("<span", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("</code>", StringComparison.OrdinalIgnoreCase))
        {
            // Special case: FormatDiff can return <code>\`value\`</code> when values are equal
            // (escaped backticks inside code tags). Remove the escaped backticks.
            if (value.Contains(@"\`", StringComparison.Ordinal))
            {
                value = value.Replace(@"\`", string.Empty, StringComparison.Ordinal);
            }
            return value;
        }

        // If the value is a simple diff (starts with "- " and contains <br>), pass it through unchanged
        // This is the GitHub simple diff format: "- value1<br>+ value2"
        if (value.StartsWith("- ", StringComparison.Ordinal) && value.Contains("<br>", StringComparison.OrdinalIgnoreCase))
        {
            return value;
        }

        // If the value already contains balanced inline code spans (e.g., `val`, or mixed ✳️, `🌐 10.1.0.0/24`,
        // or comma-separated `👤 Alice`, `👥 Team`), pass it through without adding corrupt outer backticks.
        if (HasBalancedUnescapedCodeSpans(value))
        {
            return value;
        }

        // Plain text values without formatting need wrapping
        // Special case: bare dash should stay as-is
        if (value == "-")
        {
            return value;
        }

        // Wrap in backticks
        return $"`{value}`";
    }

    /// <summary>
    /// Determines whether a child table cell already contains one or more balanced unescaped inline code spans.
    /// </summary>
    /// <param name="value">The child cell text to inspect.</param>
    /// <returns><c>true</c> when at least two unescaped backticks form balanced code spans; otherwise <c>false</c>.</returns>
    private static bool HasBalancedUnescapedCodeSpans(string value)
    {
        var unescapedBackticks = 0;
        var backslashCount = 0;

        foreach (var ch in value)
        {
            if (ch == '\\')
            {
                backslashCount++;
                continue;
            }

            if (ch == '`' && backslashCount % 2 == 0)
            {
                unescapedBackticks++;
            }

            backslashCount = 0;
        }

        return unescapedBackticks >= 2 && unescapedBackticks % 2 == 0;
    }
}
