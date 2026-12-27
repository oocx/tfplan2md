using System.Collections.Generic;
using System.Linq;
using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.Platforms.Azure.RoleAssignmentConditions;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Diff;

namespace Oocx.TfPlan2Md.Providers.Shared.Html;

/// <summary>
/// Writes the ABAC condition section of a role assignment, for <c>azurerm_role_assignment</c> and for the role
/// assignment types of <c>azapi_resource</c>.
/// </summary>
/// <remarks>
/// Reads the format-neutral <see cref="ConditionSectionModel"/>, which the markdown report reads too: its texts are
/// <see cref="ConditionText"/> parts, written here as encoded text and <c>code</c> elements.
/// Related feature: docs/features/159-abac-condition-display, docs/features/171-html-output/architecture.md (§3.3).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Writes the condition model with the shared HTML views (docs/features/171-html-output/).")]
internal static class ConditionSectionHtmlView
{
    /// <summary>
    /// Writes the condition section: heading and verdict, warnings, changes, the summary table and the raw condition.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="change">The resource.</param>
    /// <param name="section">The section.</param>
    /// <param name="rows">The claimed condition rows, whose findings and replacement markers the heading shows.</param>
    internal static void Write(HtmlReportContext context, ResourceChangeModel change, ConditionSectionModel section, IEnumerable<AttributeChangeModel> rows)
    {
        var html = context.Writer;
        html.Start("section", "condition").Attribute("aria-label", "Condition of " + change.Address);
        html.Start("p").Start("strong").Text(section.VersionText is null ? "Condition:" : $"Condition ({section.VersionText}):").End()
            .Text(" " + section.Verdict);
        ElementTableView.WriteMarkers(context, change, rows);
        html.End();
        if (section.Warnings.Count > 0)
        {
            html.Start("ul", "condition-warnings");
            foreach (var warning in section.Warnings)
            {
                html.Start("li").Attribute("data-severity", warning.Severity.ToString().ToLowerInvariant())
                    .Text((warning.Severity == ConditionWarningSeverity.Low ? "ℹ️" : "⚠️") + "\u00A0")
                    .Start("strong").Text($"{warning.Severity}:").End().Text(" ");
                WriteText(html, warning.Text);
                html.End();
            }

            html.End();
        }

        if (section.Changes.Count > 0)
        {
            html.Element("p", "Changes:").Start("ul");
            foreach (var item in section.Changes)
            {
                html.Start("li");
                WriteText(html, item);
                html.End();
            }

            html.End();
        }

        if (section.Table is { } table)
        {
            WriteSummaryTable(html, change, table);
        }

        if (section.RawView is { } raw)
        {
            WriteRawView(html, change, raw);
        }

        html.End();
    }

    /// <summary>
    /// Writes the summary table of a recognised delegation condition.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="change">The resource.</param>
    /// <param name="table">The table.</param>
    private static void WriteSummaryTable(HtmlWriter html, ResourceChangeModel change, ConditionSummaryTable table)
    {
        if (table.Label is not null)
        {
            html.Element("p", table.Label);
        }

        html.Start("section", "rule-table").Attribute("aria-label", "Condition summary of " + change.Address).Attribute("tabindex", "0");
        html.Start("table").Element("caption", "Condition summary").Start("thead").Start("tr");
        foreach (var header in new[] { "Action", "Allowed roles", "Allowed principal types", "Allowed principals" })
        {
            html.Start("th").Attribute("scope", "col").Text(header).End();
        }

        html.End().End().Start("tbody");
        foreach (var row in table.Rows)
        {
            html.Start("tr").Start("th").Attribute("scope", "row");
            WriteText(html, row.Action);
            html.End();
            foreach (var cell in new[] { row.Roles, row.PrincipalTypes, row.Principals })
            {
                html.Start("td");
                WriteText(html, cell);
                html.End();
            }

            html.End();
        }

        html.End().End().End();
    }

    /// <summary>
    /// Writes the raw condition, as a line diff on update, and the IDs it references.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="change">The resource.</param>
    /// <param name="raw">The raw view.</param>
    private static void WriteRawView(HtmlWriter html, ResourceChangeModel change, ConditionRawView raw)
    {
        var before = Lines(raw.Before);
        var after = Lines(raw.After);
        var shown = after.Length > 0 ? after : before;
        var lines = before.Length == 0 || after.Length == 0
            ? shown.Select(line => new DiffLine(LineChange.Unchanged, line)).ToList()
            : LineDiff.Compute(before, after);
        html.Start("details", "raw-condition").Element("summary", "Raw condition").Start("pre").Start("code");
        DiffLinesView.Write(html, lines);
        html.End().End();
        if (raw.ReferencedIds.Count > 0)
        {
            html.Start("section", "rule-table").Attribute("aria-label", "Referenced IDs of " + change.Address).Attribute("tabindex", "0");
            html.Start("table").Element("caption", "Referenced IDs").Start("thead").Start("tr")
                .Start("th").Attribute("scope", "col").Text("Referenced ID").End()
                .Start("th").Attribute("scope", "col").Text("Resolved as").End().End().End().Start("tbody");
            foreach (var reference in raw.ReferencedIds)
            {
                html.Start("tr").Start("th").Attribute("scope", "row").Code(reference.Id).End().Start("td");
                WriteText(html, reference.ResolvedAs);
                html.End().End();
            }

            html.End().End().End();
        }

        html.End();
    }

    /// <summary>
    /// Writes a condition text: its wording and plan text encoded, its code parts as <c>code</c> elements.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="text">The text.</param>
    private static void WriteText(HtmlWriter html, ConditionText text)
    {
        foreach (var part in text.Parts)
        {
            if (part.Kind == ConditionPartKind.Code)
            {
                html.Code(part.Value);
            }
            else
            {
                html.Text(part.Value);
            }
        }
    }

    /// <summary>
    /// Splits a raw condition into lines.
    /// </summary>
    /// <param name="value">The condition, or <c>null</c>.</param>
    /// <returns>The lines.</returns>
    private static string[] Lines(string? value)
        => string.IsNullOrEmpty(value) ? [] : value.ReplaceLineEndings("\n").TrimEnd('\n').Split('\n');
}
