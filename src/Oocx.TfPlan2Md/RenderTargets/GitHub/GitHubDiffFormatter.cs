using System;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.RenderTargets;
using Oocx.TfPlan2Md.Reporting.Masking;

namespace Oocx.TfPlan2Md.RenderTargets.GitHub;

/// <summary>
/// Diff formatter for GitHub Pull Request rendering using simple +/- notation.
/// </summary>
/// <remarks>
/// GitHub's markdown renderer handles simple before/after diffs well using
/// code-wrapped values with +/- prefixes separated by line breaks.
/// This format is more compact and readable in GitHub's UI.
/// Related feature: docs/features/047-provider-code-separation/specification.md.
/// </remarks>
internal sealed class GitHubDiffFormatter : IDiffFormatter
{
    /// <inheritdoc />
    public string FormatDiff(string? before, string? after)
    {
        // Resolve sensitive-value tokens first so a character diff cannot split one (docs/issues/167-rendering-fixes/analysis.md, scope D).
        var beforeValue = SensitiveValueTokens.Resolve(before) ?? string.Empty;
        var afterValue = SensitiveValueTokens.Resolve(after) ?? string.Empty;

        // Return empty when both values are null or empty
        if (string.IsNullOrEmpty(beforeValue) && string.IsNullOrEmpty(afterValue))
        {
            return string.Empty;
        }

        // Return the unchanged value wrapped in code when both are identical
        if (string.Equals(beforeValue, afterValue, StringComparison.Ordinal))
        {
            return WrapInlineCode(afterValue.EscapeMarkdown());
        }

        // Build simple diff with +/- notation
        return BuildSimpleDiffTable(beforeValue.EscapeMarkdown(), afterValue.EscapeMarkdown());
    }

    /// <summary>
    /// Wraps content in a minimal inline code HTML tag, returning an empty string when the content is empty.
    /// </summary>
    /// <param name="content">Content to wrap.</param>
    /// <returns>Inline code HTML string.</returns>
    private static string WrapInlineCode(string content)
    {
        return string.IsNullOrEmpty(content) ? string.Empty : $"<code>{content}</code>";
    }

    /// <summary>
    /// Builds a compact table-friendly diff line without code wrapping.
    /// </summary>
    /// <param name="escapedBefore">Escaped original value.</param>
    /// <param name="escapedAfter">Escaped updated value.</param>
    /// <returns>Formatted diff suitable for markdown tables.</returns>
    /// <remarks>
    /// GitHub automatically colors lines starting with - and + in markdown tables.
    /// Backticks are not needed and actually prevent proper rendering.
    /// Uses &lt;br&gt; tag for line breaks which GitHub's markdown parser accepts in table cells.
    /// The FormatChildValue helper detects this pattern and passes it through without backtick wrapping.
    /// </remarks>
    private static string BuildSimpleDiffTable(string escapedBefore, string escapedAfter)
    {
        return $"- {escapedBefore}<br>+ {escapedAfter}";
    }
}
