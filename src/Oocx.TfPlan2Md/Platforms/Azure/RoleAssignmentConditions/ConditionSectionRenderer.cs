using System.Linq;
using System.Text;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Rendering;

namespace Oocx.TfPlan2Md.Platforms.Azure.RoleAssignmentConditions;

/// <summary>
/// Writes the condition section markup of design section 4: heading line, warnings, change list,
/// summary table and the collapsed raw view, each only when it applies.
/// Related feature: docs/features/159-abac-condition-display/design.md (section 4).
/// </summary>
internal static class ConditionSectionRenderer
{
    /// <summary>
    /// Writes the section.
    /// </summary>
    /// <param name="writer">The markdown writer.</param>
    /// <param name="model">The section model.</param>
    /// <param name="context">The render context, for the large-value diff format.</param>
    internal static void Render(MarkdownWriter writer, ConditionSectionModel model, IRenderContext context)
    {
        var label = model.VersionText is null ? "**Condition:**" : $"**Condition ({ConditionCellFormatter.EscapeText(model.VersionText)}):**";
        writer.Raw($"{label} {model.Verdict}\n\n");

        if (model.Warnings.Count > 0)
        {
            foreach (var warning in model.Warnings)
            {
                writer.Raw($"- {SeverityIcon(warning.Severity)}{MarkdownHelpers.NonBreakingSpace}**{warning.Severity}:** {ConditionCellFormatter.Markdown(warning.Text)}\n");
            }

            writer.BlankLine();
        }

        if (model.Changes.Count > 0)
        {
            writer.Raw("Changes:\n\n");
            foreach (var change in model.Changes)
            {
                writer.Raw($"- {ConditionCellFormatter.Markdown(change)}\n");
            }

            writer.BlankLine();
        }

        if (model.Table is { } table)
        {
            RenderTable(writer, table);
        }

        if (model.RawView is { } rawView)
        {
            RenderRawView(writer, rawView, context);
        }
    }

    /// <summary>
    /// Writes the summary table with its optional label.
    /// </summary>
    /// <param name="writer">The markdown writer.</param>
    /// <param name="table">The table.</param>
    private static void RenderTable(MarkdownWriter writer, ConditionSummaryTable table)
    {
        if (table.Label is not null)
        {
            writer.Raw($"{table.Label}\n\n");
        }

        writer.Raw("| Action | Allowed roles | Allowed principal types | Allowed principals |\n");
        writer.Raw("| ------ | ------------- | ----------------------- | ------------------ |\n");
        foreach (var row in table.Rows)
        {
            writer.Raw(Row(ConditionCellFormatter.Markdown(row.Action), ConditionCellFormatter.Markdown(row.Roles), ConditionCellFormatter.Markdown(row.PrincipalTypes), ConditionCellFormatter.Markdown(row.Principals)));
        }

        writer.BlankLine();
    }

    /// <summary>
    /// Writes the nested raw view with the exact text and the Referenced IDs table.
    /// </summary>
    /// <param name="writer">The markdown writer.</param>
    /// <param name="rawView">The raw view.</param>
    /// <param name="context">The render context.</param>
    private static void RenderRawView(MarkdownWriter writer, ConditionRawView rawView, IRenderContext context)
    {
        var format = ReportModelBuilder.ConvertRenderTargetToLargeValueFormat(context.RenderTarget) == LargeValueFormat.SimpleDiff
            ? "simple-diff"
            : "inline-diff";

        writer.Raw("<details>\n<summary>Raw condition</summary>\n\n");
        writer.Raw(MarkdownHelpers.FormatLargeValue(rawView.Before, rawView.After, format));
        writer.BlankLine();

        if (rawView.ReferencedIds.Count > 0)
        {
            writer.BlankLine();
            writer.Raw("| Referenced ID | Resolved as |\n");
            writer.Raw("| ------------- | ----------- |\n");
            foreach (var reference in rawView.ReferencedIds)
            {
                writer.Raw(Row(MarkdownHelpers.FormatCodeTable(reference.Id), ConditionCellFormatter.Markdown(reference.ResolvedAs)));
            }

            writer.BlankLine();
        }

        writer.Raw("</details>\n\n");
    }

    /// <summary>
    /// Formats a table row of already escaped cells; an empty cell is written as <c>| |</c>.
    /// </summary>
    /// <param name="cells">The cells.</param>
    /// <returns>The row line.</returns>
    private static string Row(params string[] cells)
    {
        var line = new StringBuilder("|");
        foreach (var cell in cells)
        {
            line.Append(cell.Length == 0 ? " |" : $" {cell} |");
        }

        return line.Append('\n').ToString();
    }

    /// <summary>
    /// Returns the icon of a severity, following the code-analysis mapping.
    /// </summary>
    /// <param name="severity">The severity.</param>
    /// <returns>The icon.</returns>
    private static string SeverityIcon(ConditionWarningSeverity severity)
        => severity == ConditionWarningSeverity.Low ? "ℹ️" : "⚠️";
}
