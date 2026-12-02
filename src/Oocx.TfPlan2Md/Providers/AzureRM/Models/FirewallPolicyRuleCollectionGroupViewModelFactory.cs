using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.Parsing;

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
    Justification = "Builds the T1 view model from the named element tree, raw plan JSON and shared formatting (feature 158); cell building is already separate.")]
internal static class FirewallPolicyRuleCollectionGroupViewModelFactory
{
    /// <summary>The collection list attributes, in Azure Firewall processing order (F11).</summary>
    internal static readonly IReadOnlyList<string> CollectionLists = ["nat_rule_collection", "network_rule_collection", "application_rule_collection"];

    private const string RuleList = "rule";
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
    /// Determines whether the template can render a change: every non-empty collection list and rule list was matched
    /// by name. Otherwise (for example duplicate or unknown names) the generic renderer is used.
    /// </summary>
    /// <param name="change">The resource change.</param>
    /// <returns><c>true</c> when the template applies.</returns>
    internal static bool CanUseTemplate(ResourceChangeModel change)
    {
        var namedLists = new HashSet<string>(change.NamedElements.Select(element => element.ListPath), System.StringComparer.Ordinal);
        foreach (var side in new[] { change.BeforeJson, change.AfterJson })
        {
            foreach (var list in CollectionLists)
            {
                var collections = Items(Property(side as JsonElement?, list));
                if (collections.Count > 0 && !namedLists.Contains(list))
                {
                    return false;
                }

                foreach (var collection in collections)
                {
                    if (Items(Property(collection, RuleList)).Count > 0
                        && !namedLists.Contains($"{list}{TerraformKeyPath.FormatKey(NameOf(collection))}.{RuleList}"))
                    {
                        return false;
                    }
                }
            }
        }

        return true;
    }

    /// <summary>
    /// Builds the view model.
    /// </summary>
    /// <param name="change">The resource change.</param>
    /// <param name="options">The render options.</param>
    /// <returns>The collection sections in display order.</returns>
    internal static FirewallPolicyRuleCollectionGroupViewModel Build(ResourceChangeModel change, FirewallPolicyRenderOptions options)
    {
        var tree = NamedElementTree.Build(change, options.ShowUnchangedValues);
        var rows = new FirewallPolicyRuleRowBuilder(change, options);
        var twoSided = change.Action is not (TerraformActions.Create or TerraformActions.Delete or TerraformActions.Forget);

        var sections = tree.Items
            .Where(item => item.Node is { } node && CollectionLists.Contains(node.Element.ListPath))
            .Select(item => BuildSection(change, item.Node!, rows, twoSided))
            .OrderBy(section => section.Type)
            .ThenBy(section => section.Priority)
            .ThenBy(section => section.Name, System.StringComparer.Ordinal)
            .ToList();
        return new FirewallPolicyRuleCollectionGroupViewModel(sections);
    }

    private static FirewallPolicyCollectionSection BuildSection(
        ResourceChangeModel change,
        NamedElementNode node,
        FirewallPolicyRuleRowBuilder rowBuilder,
        bool twoSided)
    {
        var element = node.Element;
        var type = (FirewallPolicyRuleType)CollectionLists.ToList().IndexOf(element.ListPath);
        var before = element.ExistsBefore ? FindByName(Property(change.BeforeJson as JsonElement?, element.ListPath), element.Name) : null;
        var after = element.ExistsAfter ? FindByName(Property(change.AfterJson as JsonElement?, element.ListPath), element.Name) : null;
        var beforePriority = Text(Property(before, "priority"));
        var afterPriority = Text(Property(after, "priority"));

        var marker = twoSided ? node.Marker + MarkdownHelpers.NonBreakingSpace : string.Empty;
        var priority = FormatHeadingValue(beforePriority, afterPriority, twoSided, value => MarkdownHelpers.FormatCodeTable(value));
        var action = FormatHeadingValue(
            Text(Property(before, "action")),
            Text(Property(after, "action")),
            twoSided,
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
        headers.AddRange(FirewallPolicyRuleCells.Columns(type).Select(column => column.Header));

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

    private static string FormatHeadingValue(string? before, string? after, bool twoSided, System.Func<string, string> format)
    {
        if (twoSided && before is not null && after is not null && !string.Equals(before, after, System.StringComparison.Ordinal))
        {
            return $"{format(before)} → {format(after)}";
        }

        var value = after ?? before;
        return value is null ? string.Empty : format(value);
    }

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

    private static List<JsonElement> Items(JsonElement? side)
        => side is { ValueKind: JsonValueKind.Array } array ? array.EnumerateArray().ToList() : [];

    private static JsonElement? Property(JsonElement? side, string name)
        => side is { ValueKind: JsonValueKind.Object } obj && obj.TryGetProperty(name, out var value) ? value : null;

    private static string NameOf(JsonElement item)
        => item.ValueKind == JsonValueKind.Object && item.TryGetProperty(NameProperty, out var name) && name.ValueKind == JsonValueKind.String
            ? name.GetString() ?? string.Empty
            : string.Empty;

    private static string? Text(JsonElement? value) => value switch
    {
        { ValueKind: JsonValueKind.String } s => s.GetString(),
        { ValueKind: JsonValueKind.Number } n => n.GetRawText(),
        _ => null,
    };
}
