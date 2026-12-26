namespace Oocx.TfPlan2Md.MarkdownGeneration;

/// <summary>
/// Semantic formatting helpers for attribute values.
/// </summary>
internal static partial class MarkdownHelpers
{
    /// <summary>
    /// Non-breaking space used to keep semantic icons attached to their labels for reliable markdown rendering.
    /// Related feature: docs/features/024-visual-report-enhancements/specification.md.
    /// </summary>
    internal const string NonBreakingSpace = "\u00A0";

    /// <summary>
    /// Rendering context for semantic formatting.
    /// Related feature: docs/features/024-visual-report-enhancements/specification.md.
    /// </summary>
    private enum ValueFormatContext
    {
        /// <summary>
        /// Table rendering where markdown backticks are required.
        /// </summary>
        Table,

        /// <summary>
        /// Summary rendering where HTML code spans are required.
        /// </summary>
        Summary
    }

    /// <summary>
    /// Formats attribute values for summary context using semantic icons and HTML code spans.
    /// Related feature: docs/features/024-visual-report-enhancements/specification.md.
    /// </summary>
    /// <param name="attributeName">The attribute name driving semantic formatting.</param>
    /// <param name="value">The raw attribute value.</param>
    /// <param name="providerName">The Terraform provider name for provider-aware fallbacks.</param>
    /// <returns>Formatted value suitable for use inside &lt;summary&gt; tags.</returns>
    public static string FormatAttributeValueSummary(string? attributeName, string? value, string? providerName)
    {
        return Helpers.DisplayValueMarkdown.Summary(SummaryDisplay(attributeName, value, providerName), null);
    }

    /// <summary>
    /// Formats attribute values for table context using semantic icons and markdown code spans.
    /// Related feature: docs/features/024-visual-report-enhancements/specification.md.
    /// </summary>
    /// <param name="attributeName">The attribute name driving semantic formatting.</param>
    /// <param name="value">The raw attribute value.</param>
    /// <param name="providerName">The Terraform provider name for provider-aware fallbacks.</param>
    /// <returns>Formatted value suitable for markdown tables.</returns>
    public static string FormatAttributeValueTable(string? attributeName, string? value, string? providerName)
    {
        return Helpers.DisplayValueMarkdown.TableCell(SemanticDisplay(attributeName, value, providerName, null, null, ValueFormatContext.Table), null);
    }

    /// <summary>
    /// Formats attribute values without wrapping so callers can apply their own wrappers.
    /// Related feature: docs/features/024-visual-report-enhancements/specification.md.
    /// </summary>
    /// <param name="attributeName">The attribute name driving semantic formatting.</param>
    /// <param name="value">The raw attribute value.</param>
    /// <returns>Plain text value with semantic icons, no markdown or HTML wrapping.</returns>
    public static string FormatAttributeValuePlain(string? attributeName, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var normalizedValue = value.Trim();
        var normalizedName = attributeName ?? string.Empty;

        // Callers put the label into their own code wrapper, so it is escaped like the content of a code span.
        if (TryGetSemanticLabel(normalizedName, normalizedValue, out var label, out _))
        {
            return FormatCodeTable(label).Trim('`');
        }

        if (value.Equals("*", StringComparison.OrdinalIgnoreCase))
        {
            return WildcardIcon;
        }

        return LocatedLabel(normalizedName, normalizedValue);
    }
}
