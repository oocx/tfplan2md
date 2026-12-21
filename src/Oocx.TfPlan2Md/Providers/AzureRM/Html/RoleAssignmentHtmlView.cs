using System;
using System.Collections.Generic;
using System.Linq;
using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Platforms.Azure.RoleAssignmentConditions;
using Oocx.TfPlan2Md.Providers.AzureRM.Models;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Diff;
using Oocx.TfPlan2Md.Reporting.Tables;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Html;

/// <summary>
/// The HTML view of an <c>azurerm_role_assignment</c>, like the markdown view: the description as a paragraph, the
/// attribute table with scope, role and principal first, and the ABAC condition section below it, which opens the
/// resource when it warns (W6).
/// </summary>
/// <remarks>
/// The condition section reads the format-neutral <see cref="ConditionSectionModel"/>: its texts are
/// <see cref="ConditionText"/> parts, written here as encoded text and <c>code</c> elements. The view claims the
/// condition rows, which the section shows in full (the raw condition), and a description row it shows as a paragraph;
/// a changed description stays a diff row (ADR-013).
/// Related feature: docs/features/171-html-output/architecture.md (§3.3, §3.7 step 4).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins the neutral condition model, the role assignment attributes and the shared HTML views (docs/features/171-html-output/).")]
internal sealed class RoleAssignmentHtmlView(IRoleDefinitionResolver roleResolver, IPrincipalMapper principalMapper, EnrichedAzureScopeFormatter? scopeFormatter) : IHtmlResourceView
{
    /// <summary>The description attribute.</summary>
    private const string DescriptionAttribute = "description";

    /// <inheritdoc />
    public string ResourceType => "azurerm_role_assignment";

    /// <inheritdoc />
    public HtmlResourceViewParts? Prepare(HtmlReportContext context, ResourceChangeModel change)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(change);
        if (change.ResourceChange is null)
        {
            return null;
        }

        var input = RoleAssignmentConditionInput.Create(change);
        var options = new ConditionSectionOptions(context.Model.ShowSensitive, context.Model.ShowUnchangedValues, scopeFormatter?.Identity);
        var section = input.HasCondition ? ConditionSectionBuilder.Build(input, options, roleResolver, principalMapper) : null;
        var conditionRows = section is null
            ? []
            : change.AttributeChanges.Where(row => row.Name is AzureRoleAssignmentAttributes.Condition or AzureRoleAssignmentAttributes.ConditionVersion);
        var claimed = new HashSet<AttributeChangeModel>(conditionRows, ReferenceEqualityComparer.Instance);

        var description = Description(context, change, claimed);
        return new HtmlResourceViewParts
        {
            Claimed = claimed,
            RowOrder = RoleAssignmentViewModelFactory.DesiredOrder,
            Open = section?.HasWarnings == true ? true : null,
            WriteBeforeTable = description is null ? null : report => WriteDescription(report, change, description, claimed),
            WriteAfterTable = section is null ? null : report => WriteCondition(report, change, section, claimed),
        };
    }

    /// <summary>
    /// Returns the description the paragraph shows, and claims its row: a small, unmasked description that this change
    /// does not change. A changed one stays a diff row of the attribute table.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="change">The role assignment.</param>
    /// <param name="claimed">The claimed rows.</param>
    /// <returns>The description, or <c>null</c> for no paragraph.</returns>
    private static string? Description(HtmlReportContext context, ResourceChangeModel change, HashSet<AttributeChangeModel> claimed)
    {
        var useBefore = change.Action is TerraformActions.Delete or TerraformActions.Forget;
        var row = change.AttributeChanges.FirstOrDefault(row => string.Equals(row.Name, DescriptionAttribute, StringComparison.Ordinal));
        var twoSided = change.Action is not (TerraformActions.Create or TerraformActions.Delete or TerraformActions.Forget);
        if (row is not null && (row.IsLarge || context.Values.IsMasked(change, row)
            || (twoSided && !row.IsUnchanged && !string.Equals(row.Before, row.After, StringComparison.Ordinal))))
        {
            return null;
        }

        var state = useBefore ? change.MaskedBeforeJson : change.MaskedAfterJson;
        var value = ElementTableBuilder.Navigate(state, DescriptionAttribute)?.ValueKind == System.Text.Json.JsonValueKind.String
            ? ElementTableBuilder.Navigate(state, DescriptionAttribute)!.Value.GetString()
            : null;
        if (string.IsNullOrWhiteSpace(value) || ElementTableBuilder.IsMasked(value))
        {
            return null;
        }

        if (row is not null)
        {
            claimed.Add(row);
        }

        return value;
    }

    /// <summary>
    /// Writes the condition section: heading and verdict, warnings, changes, the summary table and the raw condition.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="change">The role assignment.</param>
    /// <param name="section">The section.</param>
    /// <param name="claimed">The claimed rows, whose findings and replacement markers the heading shows.</param>
    private static void WriteCondition(HtmlReportContext context, ResourceChangeModel change, ConditionSectionModel section, HashSet<AttributeChangeModel> claimed)
    {
        var html = context.Writer;
        html.Start("section", "condition").Attribute("aria-label", "Condition of " + change.Address);
        html.Start("p").Start("strong").Text(section.VersionText is null ? "Condition:" : $"Condition ({section.VersionText}):").End()
            .Text(" " + section.Verdict);
        ElementTableView.WriteMarkers(context, change, claimed.Where(row => row.Name is AzureRoleAssignmentAttributes.Condition or AzureRoleAssignmentAttributes.ConditionVersion));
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
    /// Writes the description paragraph with the markers of its row.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="change">The role assignment.</param>
    /// <param name="description">The description.</param>
    /// <param name="claimed">The claimed rows.</param>
    private static void WriteDescription(HtmlReportContext context, ResourceChangeModel change, string description, HashSet<AttributeChangeModel> claimed)
    {
        context.Writer.Start("p", "description").Text(description);
        ElementTableView.WriteMarkers(context, change, claimed.Where(row => string.Equals(row.Name, DescriptionAttribute, StringComparison.Ordinal)));
        context.Writer.End();
    }

    /// <summary>
    /// Writes the summary table of a recognised delegation condition.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="change">The role assignment.</param>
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
    /// <param name="change">The role assignment.</param>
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
