using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.Providers.AzureRM.Models;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Tables;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Html;

/// <summary>
/// The HTML view of an Azure Firewall rule collection (<c>azurerm_firewall_network_rule_collection</c>,
/// <c>azurerm_firewall_application_rule_collection</c>): the unchanged header fields above the attribute table, and a
/// rule table with one row per rule below it, like the markdown view.
/// </summary>
/// <remarks>
/// The view claims the rule rows its columns show and the header rows it shows; changed header fields and rule
/// attributes without a column stay in the generic attribute table (ADR-013). A collection whose rules are not matched
/// by name falls back to the generic view, as in markdown.
/// Related feature: docs/features/002 and 040 (firewall rules), docs/features/171-html-output/architecture.md (§3.3,
/// §3.7 step 4).
/// </remarks>
/// <param name="resourceType">The resource type.</param>
/// <param name="columns">The rule table's columns.</param>
/// <param name="createHeading">The rule table's heading on create.</param>
/// <param name="read">Reads a rule attribute's values from the masked state.</param>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins the neutral firewall model, the element table and the shared HTML views (docs/features/171-html-output/).")]
internal sealed class FirewallRuleCollectionHtmlView(
    string resourceType,
    IReadOnlyList<ElementColumn> columns,
    string createHeading,
    Func<JsonElement?, string, IReadOnlyList<string>> read) : IHtmlResourceView
{
    /// <summary>The header labels, by header attribute.</summary>
    private static readonly (string Attribute, string Label, string FormatPath)[] HeaderFields =
    [
        ("name", "Collection", "name"),
        ("priority", "Priority", "priority"),
        ("action", "Action", "access"),
    ];

    /// <summary>Gets the view of network rule collections.</summary>
    internal static FirewallRuleCollectionHtmlView Network { get; } = new(
        "azurerm_firewall_network_rule_collection", FirewallCollectionStructure.NetworkColumns, "Network Rules", ElementTableBuilder.ReadValues);

    /// <summary>Gets the view of application rule collections.</summary>
    internal static FirewallRuleCollectionHtmlView Application { get; } = new(
        "azurerm_firewall_application_rule_collection", FirewallCollectionStructure.ApplicationColumns, "Application Rules", FirewallRuleValueReader.ReadApplicationValues);

    /// <inheritdoc />
    public string ResourceType { get; } = resourceType;

    /// <inheritdoc />
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins the neutral firewall model, the element table and the shared HTML views.")]
    public HtmlResourceViewParts? Prepare(HtmlReportContext context, ResourceChangeModel change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.ResourceChange is null
            || ElementTableBuilder.Build(change, FirewallCollectionStructure.RuleList, parentPath: null, columns, read, RuleTableLayout.OtherAttributes) is not { } table)
        {
            return null;
        }

        var changedHeaders = FirewallCollectionStructure.ChangedHeaders(change);
        var state = (change.Action is TerraformActions.Delete or TerraformActions.Forget ? change.MaskedBeforeJson : change.MaskedAfterJson) as JsonElement?;
        var header = HeaderFields
            .Where(field => !changedHeaders.Contains(field.Attribute))
            .Select(field => (field.Attribute, field.Label, field.FormatPath, Value: ElementTableBuilder.ReadValues(state, field.Attribute) is [var first, ..] ? first : null))
            .Where(field => !string.IsNullOrEmpty(field.Value))
            .ToList();
        var headerRows = change.AttributeChanges.Where(row => row.ElementPath is null
            && !row.IsLarge
            && Array.Exists(HeaderFields, field => string.Equals(field.Attribute, row.Name, StringComparison.Ordinal))
            && !changedHeaders.Contains(row.Name)).ToList();
        var claimed = new HashSet<AttributeChangeModel>(table.Claimed, ReferenceEqualityComparer.Instance);
        claimed.UnionWith(headerRows);
        var heading = FirewallCollectionStructure.Heading(change.Action, createHeading);

        return new HtmlResourceViewParts
        {
            Claimed = claimed,
            WriteBeforeTable = report => WriteHeader(report, change, header, headerRows),
            WriteAfterTable = report => ElementTableView.Write(report, change, table, heading, "Rule Name"),
        };
    }

    /// <summary>
    /// Writes the unchanged header fields as a definition list.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="change">The resource.</param>
    /// <param name="fields">The fields to show, with their values.</param>
    /// <param name="rows">The claimed header rows, whose findings and replacement markers the fields show.</param>
    private static void WriteHeader(HtmlReportContext context, ResourceChangeModel change, List<(string Attribute, string Label, string FormatPath, string? Value)> fields, List<AttributeChangeModel> rows)
    {
        if (fields.Count == 0)
        {
            return;
        }

        var html = context.Writer;
        html.Start("dl", "rule-header");
        foreach (var (attribute, label, formatPath, value) in fields)
        {
            html.Start("div").Element("dt", label).Start("dd");
            ElementTableView.WriteItem(context, change, formatPath, value!, edit: null);
            ElementTableView.WriteMarkers(context, change, rows.Where(row => string.Equals(row.Name, attribute, StringComparison.Ordinal)));
            html.End().End();
        }

        html.End();
    }
}
