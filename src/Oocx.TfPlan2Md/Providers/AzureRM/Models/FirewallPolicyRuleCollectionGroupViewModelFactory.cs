using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Models;

/// <summary>
/// Options of the firewall policy rule collection group template that come from the render context.
/// </summary>
/// <param name="ShowUnchangedValues">Whether unchanged rules and collections are shown.</param>
/// <param name="ShowSensitive">Whether sensitive values are shown.</param>
/// <param name="Format">The target's diff format.</param>
internal sealed record FirewallPolicyRenderOptions(bool ShowUnchangedValues, bool ShowSensitive, LargeValueFormat Format);

/// <summary>
/// Builds the rule collection sections of an <c>azurerm_firewall_policy_rule_collection_group</c> from the named
/// element tree, which already matched collections by name within their type and rules by name within their
/// collection (F4).
/// Related feature: docs/features/158-name-matched-object-lists/design.md (section 11).
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Maintainability",
    "CA1506:Avoid excessive class coupling",
    Justification = "Builds the T1 view model from the named element tree, raw plan JSON and shared formatting (feature 158); eligibility and cell building are separate.")]
internal static class FirewallPolicyRuleCollectionGroupViewModelFactory
{
    /// <summary>The collection list attributes, in Azure Firewall processing order (F11).</summary>
    internal static readonly IReadOnlyList<string> CollectionLists = ["nat_rule_collection", "network_rule_collection", "application_rule_collection"];

    /// <summary>The JSON property name of a collection's nested rule list.</summary>
    internal const string RuleList = "rule";

    /// <summary>The JSON property name identifying collections and rules.</summary>
    private const string NameProperty = "name";

    /// <summary>
    /// Determines whether a path belongs to a rule collection list; those rows are shown by the collection sections.
    /// </summary>
    /// <param name="path">An attribute or element path.</param>
    /// <returns><c>true</c> for paths under a collection list.</returns>
    internal static bool IsCollectionPath(string path)
        => CollectionLists.Any(list => path == list
            || path.StartsWith(list + "[", System.StringComparison.Ordinal)
            || path.StartsWith(list + ".", System.StringComparison.Ordinal));

    /// <summary>
    /// Builds the view model.
    /// </summary>
    /// <param name="change">The resource change.</param>
    /// <param name="options">The render options.</param>
    /// <returns>The collection sections in display order.</returns>
    internal static FirewallPolicyRuleCollectionGroupViewModel Build(ResourceChangeModel change, FirewallPolicyRenderOptions options)
    {
        var tree = NamedElementTree.Build(change, options.ShowUnchangedValues);
        var beforeSensitive = JsonFlattener.ConvertToFlatDictionary(change.BeforeSensitive);
        var afterSensitive = JsonFlattener.ConvertToFlatDictionary(change.AfterSensitive);
        var rows = new FirewallPolicyRuleRowBuilder(change, options, beforeSensitive, afterSensitive);
        var twoSided = change.Action is not (TerraformActions.Create or TerraformActions.Delete or TerraformActions.Forget);

        var sections = tree.Items
            .Where(item => item.Node is { } node && CollectionLists.Contains(node.Element.ListPath))
            .Select(item => BuildSection(change, item.Node!, rows, beforeSensitive, afterSensitive, options.ShowSensitive, twoSided))
            .OrderBy(section => section.Type)
            .ThenBy(section => section.Priority)
            .ThenBy(section => section.Name, System.StringComparer.Ordinal)
            .ToList();
        return new FirewallPolicyRuleCollectionGroupViewModel(sections);
    }

    /// <summary>
    /// Builds one collection section (heading and rule table) for a collection node in the named-element tree.
    /// </summary>
    /// <param name="change">The resource change.</param>
    /// <param name="node">The collection node from the named-element tree.</param>
    /// <param name="rowBuilder">The rule row formatter.</param>
    /// <param name="beforeSensitive">Flattened before-side sensitivity map.</param>
    /// <param name="afterSensitive">Flattened after-side sensitivity map.</param>
    /// <param name="showSensitive">Whether sensitive values are shown unmasked.</param>
    /// <param name="twoSided">Whether the resource action has before and after states (includes Change column).</param>
    /// <returns>The constructed collection section.</returns>
    private static FirewallPolicyCollectionSection BuildSection(
        ResourceChangeModel change,
        NamedElementNode node,
        FirewallPolicyRuleRowBuilder rowBuilder,
        Dictionary<string, string?> beforeSensitive,
        Dictionary<string, string?> afterSensitive,
        bool showSensitive,
        bool twoSided)
    {
        var element = node.Element;
        var type = (FirewallPolicyRuleType)CollectionLists.ToList().IndexOf(element.ListPath);
        var before = element.ExistsBefore ? FindByName(Property(change.BeforeJson as JsonElement?, element.ListPath), element.Name) : null;
        var after = element.ExistsAfter ? FindByName(Property(change.AfterJson as JsonElement?, element.ListPath), element.Name) : null;
        var beforePriority = Text(Property(before, "priority"));
        var afterPriority = Text(Property(after, "priority"));

        var marker = twoSided ? node.Marker + MarkdownHelpers.NonBreakingSpace : string.Empty;
        var priority = FirewallPolicyRuleCollectionGroupHeading.FormatAttribute(
            before, after, element, change, beforeSensitive, afterSensitive, showSensitive, twoSided, "priority",
            value => MarkdownHelpers.FormatCodeTable(value));
        var action = FirewallPolicyRuleCollectionGroupHeading.FormatAttribute(
            before, after, element, change, beforeSensitive, afterSensitive, showSensitive, twoSided, "action",
            value => MarkdownHelpers.FormatAttributeValueTable("access", value, change.ProviderName));
        var heading = $"{marker}{TypeLabel(type)} rule collection {MarkdownHelpers.FormatCodeTable(element.Name)} — priority {priority}"
            + (string.IsNullOrEmpty(action) ? string.Empty : $", {action}");

        var rules = node.Items
            .Where(item => item.Node is { } rule && rule.Element.ListName == RuleList)
            .Select(item => item.Node!)
            .ToList();
        var headers = new List<string>();
        if (twoSided)
        {
            headers.Add("Change");
        }

        headers.Add("Rule");
        headers.AddRange(FirewallPolicyRuleColumns.Columns(type).Select(column => column.Header));

        var rows = rules
            .ConvertAll(rule => rowBuilder.BuildRow(
                rule,
                type,
                FindByName(Property(before, RuleList), rule.Element.Name),
                FindByName(Property(after, RuleList), rule.Element.Name),
                twoSided));

        return new FirewallPolicyCollectionSection(
            type,
            element.Name,
            FirewallPolicyRuleCells.ParsePriority(afterPriority ?? beforePriority),
            heading,
            headers,
            rows,
            NoRuleChanges: rows.Count == 0 && node.Status == NamedElementStatus.Changed);
    }

    /// <summary>
    /// Maps a <see cref="FirewallPolicyRuleType"/> to its display label in collection headings.
    /// </summary>
    /// <param name="type">The rule type.</param>
    /// <returns>The display type label.</returns>
    private static string TypeLabel(FirewallPolicyRuleType type) => type switch
    {
        FirewallPolicyRuleType.Nat => "NAT",
        FirewallPolicyRuleType.Application => "Application",
        _ => "Network",
    };

    /// <summary>
    /// Finds the object with the given name in a raw list.
    /// </summary>
    /// <param name="list">The raw list.</param>
    /// <param name="name">The element name.</param>
    /// <returns>The element, or <c>null</c>.</returns>
    internal static JsonElement? FindByName(JsonElement? list, string name)
    {
        var match = Items(list).Find(item => string.Equals(NameOf(item), name, System.StringComparison.Ordinal));
        return match.ValueKind == JsonValueKind.Undefined ? null : match;
    }

    /// <summary>
    /// Enumerates array items when <paramref name="side"/> is a JSON array; otherwise returns an empty list.
    /// </summary>
    /// <param name="side">The JSON element.</param>
    /// <returns>The array items.</returns>
    internal static List<JsonElement> Items(JsonElement? side)
        => side is { ValueKind: JsonValueKind.Array } array ? array.EnumerateArray().ToList() : [];

    /// <summary>
    /// Reads a property from a JSON object when present.
    /// </summary>
    /// <param name="side">The JSON object.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The property value, or <c>null</c>.</returns>
    internal static JsonElement? Property(JsonElement? side, string name)
        => side is { ValueKind: JsonValueKind.Object } obj && obj.TryGetProperty(name, out var value) ? value : null;

    /// <summary>
    /// Reads the string <c>name</c> property of a collection or rule JSON object.
    /// </summary>
    /// <param name="item">The JSON object.</param>
    /// <returns>The element name, or empty string when absent.</returns>
    internal static string NameOf(JsonElement item)
        => item.ValueKind == JsonValueKind.Object && item.TryGetProperty(NameProperty, out var name) && name.ValueKind == JsonValueKind.String
            ? name.GetString() ?? string.Empty
            : string.Empty;

    /// <summary>
    /// Converts a string or numeric JSON scalar to string text.
    /// </summary>
    /// <param name="value">The JSON value.</param>
    /// <returns>The text representation, or <c>null</c>.</returns>
    internal static string? Text(JsonElement? value) => value switch
    {
        { ValueKind: JsonValueKind.String } s => s.GetString(),
        { ValueKind: JsonValueKind.Number } n => n.GetRawText(),
        _ => null,
    };
}
