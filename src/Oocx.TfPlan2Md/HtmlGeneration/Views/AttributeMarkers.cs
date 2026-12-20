using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Writes the markers after an attribute name: the attribute forces replacement, or a finding names it (the worst
/// severity, with a popover that gives each finding's rule, severity and message).
/// </summary>
/// <remarks>
/// Related feature: docs/features/011 (replacement reasons), 056 (attribute finding indicator).
/// </remarks>
internal static class AttributeMarkers
{
    /// <summary>
    /// Writes the markers of a row.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="table">The table context.</param>
    /// <param name="row">The attribute row.</param>
    /// <param name="label">The attribute name the row shows.</param>
    internal static void Write(HtmlWriter html, AttributeTableContext table, AttributeChangeModel row, string label)
    {
        var change = table.Change;
        if (change.ReplacePaths is { Count: > 0 } paths
            && paths.Any(path => string.Equals(ResourceNotes.FormatPath(path), row.SourcePath, StringComparison.Ordinal)))
        {
            html.Text(" ").Element("small", "♻️\u00A0forces replacement");
        }

        var findings = change.CodeAnalysisFindings
            .Where(finding => string.Equals(finding.AttributePath, row.SourcePath, StringComparison.Ordinal))
            .OrderByDescending(finding => finding.SeverityRank)
            .ToList();
        if (findings.Count > 0)
        {
            WriteFindings(html, table.Report.Ids.Create("fnd", table.Report.ResourceId(change) + " " + row.SourcePath), findings, label);
        }
    }

    /// <summary>
    /// Writes the findings marker: the worst severity, as a button that opens the rule, severity and message of each
    /// finding on hover, keyboard focus or click. The popover sits in the row header, next to its button; the
    /// resource's findings section stays complete without it.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="id">The popover id.</param>
    /// <param name="findings">The row's findings, worst first.</param>
    /// <param name="label">The attribute name the row shows.</param>
    private static void WriteFindings(HtmlWriter html, string id, List<CodeAnalysisFindingModel> findings, string label)
    {
        var worst = findings[0];
        var count = findings.Count == 1 ? "1 finding" : HtmlWriterExtensions.Number(findings.Count) + " findings";
        html.Text(" ");
        ValuePopovers.Invoker(html, id, $"{worst.Severity}, {count} on {label}, show details");
        html.Element("small", $"{worst.SeverityIcon}\u00A0{worst.Severity}").End();

        html.Start("div", "value-popover").Attribute("popover", "hint").Attribute("id", id).Attribute("role", "tooltip")
            .Attribute("aria-label", "Findings on " + label);
        foreach (var finding in findings)
        {
            html.Start("p").Start("strong").Text(finding.SeverityIcon + "\u00A0" + finding.Severity).End();
            if (!string.IsNullOrWhiteSpace(finding.RuleId))
            {
                html.Text(" ").Code(finding.RuleId);
            }

            if (!string.IsNullOrWhiteSpace(finding.ToolName))
            {
                html.Text(" (" + finding.ToolName + ")");
            }

            html.End();
            html.Element("p", finding.Message);
        }

        html.End();
    }
}
