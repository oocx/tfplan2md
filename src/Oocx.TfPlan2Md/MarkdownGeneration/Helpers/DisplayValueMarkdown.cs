using System.Text;
using Oocx.TfPlan2Md.MarkdownGeneration.Identity;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// Writes display values as markdown: table cells with code spans, and summary lines with <c>&lt;code&gt;</c> elements.
/// </summary>
/// <remarks>
/// The value formatters and summary builders return parts without markup; this is the only place that turns them into
/// markdown. An identity becomes a legend marker, which the identity scope replaces later (ADR-014).
/// Related feature: docs/features/171-html-output/architecture.md (§3.4, structured values).
/// </remarks>
internal static class DisplayValueMarkdown
{
    /// <summary>
    /// Writes a value for a markdown table cell.
    /// </summary>
    /// <param name="value">The value, or <c>null</c>.</param>
    /// <param name="markers">The marker table of the run, or <c>null</c> to write no legend markers.</param>
    /// <returns>The cell text; empty for no value.</returns>
    internal static string TableCell(DisplayValue? value, IdentityMarkerTable? markers)
        => Write(value, markers, static text => MarkdownHelpers.EscapeMarkdownTableCell(text), static (part, text) => part switch
        {
            { IsName: true } => MarkdownHelpers.FormatNameCodeTable(text),
            { IsVerbatimInMarkdown: true } => $"`{text}`",
            _ => MarkdownHelpers.FormatCodeTable(text),
        });

    /// <summary>
    /// Writes a value for a <c>&lt;summary&gt;</c> line.
    /// </summary>
    /// <param name="value">The value, or <c>null</c>.</param>
    /// <param name="markers">The marker table of the run, or <c>null</c> to write no legend markers.</param>
    /// <returns>The summary HTML; empty for no value.</returns>
    internal static string Summary(DisplayValue? value, IdentityMarkerTable? markers)
        => Write(value, markers, static text => MarkdownHelpers.EscapeMarkdown(text), static (part, text) => part switch
        {
            // A mapped name in a scope has always been written without backticks here.
            { IsName: true, IsVerbatimInMarkdown: true } => MarkdownHelpers.FormatCodeSummary(text).Replace("`", "&#96;", StringComparison.Ordinal),
            _ => MarkdownHelpers.FormatCodeSummary(text),
        });

    /// <summary>
    /// Writes the summary line of a role assignment, whose names are escaped as markdown inside the code element.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="markers">The marker table of the run, or <c>null</c> to write no legend markers.</param>
    /// <returns>The summary HTML.</returns>
    internal static string RoleAssignmentSummary(DisplayValue value, IdentityMarkerTable? markers)
        => Write(value, markers, static text => MarkdownHelpers.EscapeMarkdown(text), static (part, text) =>
            part is { IsName: true, IsVerbatimInMarkdown: false } ? $"<code>{MarkdownHelpers.EscapeMarkdown(text)}</code>" : MarkdownHelpers.FormatCodeSummary(text));

    /// <summary>
    /// Writes the parts.
    /// </summary>
    /// <param name="value">The value, or <c>null</c>.</param>
    /// <param name="markers">The marker table, or <c>null</c>.</param>
    /// <param name="escapeText">Escapes a plain text.</param>
    /// <param name="writeCode">Writes the text of a code part, with its marker.</param>
    /// <returns>The markdown.</returns>
    private static string Write(DisplayValue? value, IdentityMarkerTable? markers, Func<string, string> escapeText, Func<DisplayPart, string, string> writeCode)
    {
        if (value is null)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        foreach (var part in value.Parts)
        {
            var marker = part.Identity is null ? null : markers?.Intern(part.Identity);

            // The marker of a name stands behind the name, where a colliding name shows its identifier.
            var text = part.Identity?.Name is null ? part.Text : part.Text.Insert(part.Text.Length - part.AfterName, marker ?? string.Empty);
            builder.Append(part.Kind switch
            {
                DisplayPartKind.Code => writeCode(part, text),
                DisplayPartKind.Text when !part.IsVerbatimInMarkdown => escapeText(text),
                _ => text,
            });
            if (part.Identity is { Name: null })
            {
                builder.Append(marker);
            }
        }

        return builder.ToString();
    }
}
