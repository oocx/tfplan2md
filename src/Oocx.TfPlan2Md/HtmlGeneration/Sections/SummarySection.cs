using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.HtmlGeneration.Sections;

/// <summary>
/// Writes the change summary with its resource type breakdown, the code analysis summary and the change map.
/// </summary>
/// <remarks>
/// Related feature: docs/features/004 (summary with type breakdown), 056/037/039 (static analysis summary and tools),
/// docs/features/171-html-output/specification.md (§2.4 report frame).
/// </remarks>
internal static class SummarySection
{
    /// <summary>
    /// Writes the summary section.
    /// </summary>
    /// <param name="context">The report context.</param>
    internal static void Write(HtmlReportContext context)
    {
        var html = context.Writer;
        var summary = context.Model.Summary;
        html.Start("section", "summary").Attribute("aria-labelledby", "summary-heading");
        html.Heading(2, "summary-heading", "Summary");

        var rows = new (string Label, ActionSummary Summary)[]
        {
            (ActionLabels.Label(TerraformActions.Create), summary.ToAdd),
            (ActionLabels.Label(TerraformActions.Update), summary.ToChange),
            (ActionLabels.Label(TerraformActions.Replace), summary.ToReplace),
            (ActionLabels.Label(TerraformActions.ReplaceKeep), summary.ToReplaceKeep),
            (ActionLabels.Label(TerraformActions.Delete), summary.ToDestroy),
            (ActionLabels.Label(TerraformActions.Forget), summary.ToForget),
            ("📥\u00A0Import", summary.Imports),
            ("🔀\u00A0Move", summary.Moves),
        };

        var visible = rows.Where(row => row.Summary.Count > 0).ToList();
        if (visible.Count == 0)
        {
            html.Element("p", "No changes");
        }
        else
        {
            WriteCountTable(html, "Changes by action", "Action", visible, summary.Total);
        }

        CodeAnalysisSummaryView.Write(context);
        ChangeMapView.Write(context);
        html.End();
    }

    /// <summary>
    /// Writes a table of counts with a resource type breakdown per row.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="caption">The table caption.</param>
    /// <param name="firstHeader">The header of the first column.</param>
    /// <param name="rows">The rows.</param>
    /// <param name="total">The total for the footer, or <c>null</c> for none.</param>
    internal static void WriteCountTable(HtmlWriter html, string caption, string firstHeader, IReadOnlyList<(string Label, ActionSummary Summary)> rows, int? total)
    {
        html.Start("table", "counts");
        html.Element("caption", caption);
        html.Start("thead").Start("tr");
        html.Start("th").Attribute("scope", "col").Text(firstHeader).End();
        html.Start("th").Attribute("scope", "col").Text("Count").End();
        html.Start("th").Attribute("scope", "col").Text("Resource types").End();
        html.End().End();
        html.Start("tbody");
        foreach (var (label, actionSummary) in rows)
        {
            html.Start("tr");
            html.Start("th").Attribute("scope", "row").Text(label).End();
            html.Start("td").Count(actionSummary.Count).End();
            html.Start("td");
            WriteBreakdown(html, actionSummary.Breakdown);
            html.End();
            html.End();
        }

        html.End();
        if (total is { } totalCount)
        {
            html.Start("tfoot").Start("tr");
            html.Start("th").Attribute("scope", "row").Text("Total").End();
            html.Start("td").Count(totalCount).End();
            html.Start("td").End();
            html.End().End();
        }

        html.End();
    }

    /// <summary>
    /// Writes a resource type breakdown as a list.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="breakdown">The breakdown.</param>
    private static void WriteBreakdown(HtmlWriter html, IReadOnlyList<ResourceTypeBreakdown> breakdown)
    {
        if (breakdown.Count == 0)
        {
            return;
        }

        html.Start("ul");
        foreach (var entry in breakdown)
        {
            html.Start("li").Count(entry.Count).Text(" ").Code(entry.Type).End();
        }

        html.End();
    }

}
