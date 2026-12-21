using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.Providers.AzureRM.Models;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Models;
using Oocx.TfPlan2Md.Reporting.Tables;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Html;

/// <summary>
/// The HTML view of an <c>azurerm_firewall_policy_rule_collection_group</c>: below the group's attribute table, one
/// section per shown rule collection, in priority order, with a heading (kind, name, priority, action) and a rule table,
/// like the markdown view (layout T1).
/// </summary>
/// <remarks>
/// The view claims each collection's name, priority and action rows, which its heading shows, and the rule rows its
/// columns show; everything else stays in the generic attribute table (ADR-013). A group the markdown view does not take
/// (a collection or rule list not matched by name) falls back to the generic view.
/// Related feature: docs/features/158-name-matched-object-lists/specification.md (F1–F15),
/// docs/features/171-html-output/architecture.md (§3.3, §3.7 step 4).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins the neutral firewall policy model, the element table and the shared HTML views (docs/features/171-html-output/).")]
internal sealed class FirewallPolicyRuleCollectionGroupHtmlView : IHtmlResourceView
{
    /// <summary>The collection attributes the heading shows.</summary>
    private static readonly string[] HeadingAttributes = ["name", "priority", "action"];

    /// <summary>Gets the view.</summary>
    internal static FirewallPolicyRuleCollectionGroupHtmlView Instance { get; } = new();

    /// <inheritdoc />
    public string ResourceType => "azurerm_firewall_policy_rule_collection_group";

    /// <inheritdoc />
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins the neutral firewall policy model and the element table.")]
    public HtmlResourceViewParts? Prepare(HtmlReportContext context, ResourceChangeModel change)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(change);
        if (change.ResourceChange is null || !FirewallPolicyRuleCollectionGroupEligibility.CanUseTemplate(change))
        {
            return null;
        }

        var claimed = new HashSet<AttributeChangeModel>(ReferenceEqualityComparer.Instance);
        var sections = new List<Collection>();
        foreach (var element in change.NamedElements.Where(element => element.ParentPath is null
            && FirewallPolicyRuleCollectionGroupViewModelFactory.CollectionLists.Contains(element.ListName, StringComparer.Ordinal)))
        {
            sections.Add(BuildCollection(change, element, claimed));
        }

        if (sections.Count == 0)
        {
            return null;
        }

        var ordered = sections.OrderBy(section => FirewallPolicyRuleCells.ParsePriority(Value(section.After ?? section.Before, "priority"))).ToList();
        return new HtmlResourceViewParts
        {
            Claimed = claimed,
            WriteAfterTable = report => WriteCollections(report, change, ordered),
        };
    }

    /// <summary>
    /// Builds one collection's section and adds the rows it shows to the claimed rows.
    /// </summary>
    /// <param name="change">The rule collection group.</param>
    /// <param name="element">The collection element.</param>
    /// <param name="claimed">The claimed rows.</param>
    /// <returns>The collection.</returns>
    private static Collection BuildCollection(ResourceChangeModel change, NamedElementModel element, HashSet<AttributeChangeModel> claimed)
    {
        var type = FirewallPolicyRuleColumns.TypeOf(element.ListName);
        var table = ElementTableBuilder.Build(change, "rule", element.Path, FirewallPolicyRuleColumns.Columns(type), FirewallRuleValueReader.ReadApplicationValues);
        var heading = change.AttributeChanges.Where(row => string.Equals(row.ElementPath, element.Path, StringComparison.Ordinal)
            && !row.IsLarge && HeadingAttributes.Contains(row.RelativeName, StringComparer.Ordinal)).ToList();
        claimed.UnionWith(heading);
        if (table is not null)
        {
            claimed.UnionWith(table.Claimed);
        }

        var before = element.ExistsBefore ? ElementTableBuilder.Navigate(change.MaskedBeforeJson, element.BeforeSourcePath) : null;
        var after = element.ExistsAfter ? ElementTableBuilder.Navigate(change.MaskedAfterJson, element.AfterSourcePath) : null;
        var changed = !element.ExistsBefore || !element.ExistsAfter || heading.Exists(row => !row.IsUnchanged)
            || table?.Rows.Any(row => row.Change != ElementRowChange.Unchanged) == true
            || change.AttributeChanges.Any(row => !row.IsUnchanged && row.ElementPath?.StartsWith(element.Path, StringComparison.Ordinal) == true);
        return new Collection(element, type, table, before, after, changed);
    }

    /// <summary>
    /// Writes the shown collections: the changed ones, or all of them with unchanged values or on create and destroy.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="change">The rule collection group.</param>
    /// <param name="collections">The collections in priority order.</param>
    private static void WriteCollections(HtmlReportContext context, ResourceChangeModel change, List<Collection> collections)
    {
        var twoSided = change.Action is not (TerraformActions.Create or TerraformActions.Delete or TerraformActions.Forget);
        foreach (var collection in collections.Where(collection => !twoSided || collection.Changed || context.Model.ShowUnchangedValues))
        {
            var html = context.Writer;
            var name = collection.Element.Name;
            var kind = collection.Type switch
            {
                FirewallPolicyRuleType.Nat => "NAT",
                FirewallPolicyRuleType.Application => "Application",
                _ => "Network",
            };
            html.Start("p", "rule-collection").Start("strong");
            if (twoSided)
            {
                html.Text(Icon(collection.Element) + "\u00A0");
            }

            html.Text($"{kind} rule collection ").Code(name).End();
            WriteHeadingValues(context, change, collection);
            html.End();
            var rows = collection.Table?.Visible(context.Model.ShowUnchangedValues || !twoSided) ?? [];
            if (rows.Count == 0)
            {
                html.Element("p", "No rule changes.");
                continue;
            }

            ElementTableView.Write(context, change, collection.Table!, $"Rules of {kind.ToLowerInvariant()} rule collection {name}", "Rule");
        }
    }

    /// <summary>
    /// Writes a collection's priority and action, with the value before and after a change.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="change">The rule collection group.</param>
    /// <param name="collection">The collection.</param>
    private static void WriteHeadingValues(HtmlReportContext context, ResourceChangeModel change, Collection collection)
    {
        var html = context.Writer;
        foreach (var (attribute, label, formatAs) in new[] { ("priority", " — priority ", "priority"), ("action", ", ", "access") })
        {
            var before = collection.Element.ExistsBefore ? Value(collection.Before, attribute) : null;
            var after = collection.Element.ExistsAfter ? Value(collection.After, attribute) : null;
            if (before is null && after is null)
            {
                continue;
            }

            html.Text(label);
            if (before is not null && after is not null && !string.Equals(before, after, StringComparison.Ordinal))
            {
                ElementTableView.WriteItem(context, change, formatAs, before, "del");
                html.Text(" → ");
                ElementTableView.WriteItem(context, change, formatAs, after, "ins");
                continue;
            }

            ElementTableView.WriteItem(context, change, formatAs, (after ?? before)!, edit: null);
        }
    }

    /// <summary>
    /// Returns the change icon of a collection.
    /// </summary>
    /// <param name="element">The collection.</param>
    /// <returns>The icon.</returns>
    private static string Icon(NamedElementModel element) => element switch
    {
        { ExistsBefore: false } => ActionIcons.Add,
        { ExistsAfter: false } => ActionIcons.Delete,
        _ => ActionIcons.Update,
    };

    /// <summary>
    /// Returns the first value of an attribute of a collection object.
    /// </summary>
    /// <param name="collection">The collection object.</param>
    /// <param name="attribute">The attribute.</param>
    /// <returns>The value, or <c>null</c>.</returns>
    private static string? Value(JsonElement? collection, string attribute)
        => ElementTableBuilder.ReadValues(collection, attribute) is [var first, ..] ? first : null;

    /// <summary>
    /// One rule collection of the group.
    /// </summary>
    /// <param name="Element">The collection element.</param>
    /// <param name="Type">The rule kind.</param>
    /// <param name="Table">The rule table, or <c>null</c> when the collection has no named rule.</param>
    /// <param name="Before">The collection object before the change.</param>
    /// <param name="After">The collection object after the change.</param>
    /// <param name="Changed">Whether the collection or one of its rules changed.</param>
    private sealed record Collection(NamedElementModel Element, FirewallPolicyRuleType Type, ElementTable? Table, JsonElement? Before, JsonElement? After, bool Changed);
}
