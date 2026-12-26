using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Models;

/// <summary>
/// Evaluates whether an <c>azurerm_firewall_policy_rule_collection_group</c> change can render through the T1
/// template rather than falling back to the generic attribute renderer.
/// Related feature: docs/features/158-name-matched-object-lists/design.md (section 11).
/// </summary>
internal static class FirewallPolicyRuleCollectionGroupEligibility
{
    /// <summary>
    /// Determines whether the template can render a change: every non-empty collection list and rule list was matched
    /// by name, no collection or rule list is wholly unknown after apply, and no collection or rule list has an
    /// order-only change. Otherwise the generic renderer is used so unknown placeholders and order-changed rows are
    /// never dropped.
    /// </summary>
    /// <param name="change">The resource change.</param>
    /// <returns><c>true</c> when the template applies.</returns>
    internal static bool CanUseTemplate(ResourceChangeModel change)
    {
        if (HasUnknownCollectionOrRuleList(change) || HasOrderOnlyCollectionOrRuleChange(change))
        {
            return false;
        }

        var namedLists = change.NamedElements.Select(element => element.ListPath).Distinct(StringComparer.Ordinal).ToList();
        foreach (var side in new[] { change.BeforeJson, change.AfterJson })
        {
            foreach (var list in FirewallPolicyRuleCollectionGroupViewModelFactory.CollectionLists)
            {
                var collections = FirewallPolicyRuleCollectionGroupViewModelFactory.Items(
                    FirewallPolicyRuleCollectionGroupViewModelFactory.Property(side as JsonElement?, list));
                if (collections.Count > 0 && !namedLists.Contains(list, StringComparer.Ordinal))
                {
                    return false;
                }

                foreach (var collection in collections)
                {
                    var rules = FirewallPolicyRuleCollectionGroupViewModelFactory.Items(
                        FirewallPolicyRuleCollectionGroupViewModelFactory.Property(collection, FirewallPolicyRuleCollectionGroupViewModelFactory.RuleList));
                    if (rules.Count > 0
                        && !namedLists.Contains($"{list}{TerraformKeyPath.FormatKey(FirewallPolicyRuleCollectionGroupViewModelFactory.NameOf(collection))}.{FirewallPolicyRuleCollectionGroupViewModelFactory.RuleList}", StringComparer.Ordinal))
                    {
                        return false;
                    }
                }
            }
        }

        return true;
    }

    /// <summary>
    /// Determines whether any collection list or nested <c>rule</c> list is unknown after apply (including when the
    /// list value itself is <c>null</c> or absent on the after side).
    /// </summary>
    /// <param name="change">The resource change.</param>
    /// <returns><c>true</c> when a collection list or rule list is marked unknown after apply.</returns>
    private static bool HasUnknownCollectionOrRuleList(ResourceChangeModel change)
    {
        if (change.HasWholeResourceUnknownAfterApply)
        {
            return true;
        }

        var afterRoot = change.AfterJson as JsonElement?;
        foreach (var list in FirewallPolicyRuleCollectionGroupViewModelFactory.CollectionLists)
        {
            if (AfterUnknownHelper.IsAttributeUnknownAfterApply(change.AfterUnknown, list))
            {
                return true;
            }

            var collections = FirewallPolicyRuleCollectionGroupViewModelFactory.Items(
                FirewallPolicyRuleCollectionGroupViewModelFactory.Property(afterRoot, list));
            for (var index = 0; index < collections.Count; index++)
            {
                var collectionPath = $"{list}[{index.ToString(CultureInfo.InvariantCulture)}]";
                if (AfterUnknownHelper.IsAttributeUnknownAfterApply(change.AfterUnknown, collectionPath)
                    || AfterUnknownHelper.IsAttributeUnknownAfterApply(change.AfterUnknown, $"{collectionPath}.{FirewallPolicyRuleCollectionGroupViewModelFactory.RuleList}"))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Determines whether any collection list or collection <c>rule</c> list has a <c>NamedListOrderChange</c>.
    /// Primitive list reordering inside rule attributes (such as <c>source_addresses</c>) does not trigger fallback.
    /// </summary>
    /// <param name="change">The resource change.</param>
    /// <returns><c>true</c> when a collection or rule list has an order-only change.</returns>
    private static bool HasOrderOnlyCollectionOrRuleChange(ResourceChangeModel change)
    {
        var collectionElementPaths = change.NamedElements
            .Where(element => FirewallPolicyRuleCollectionGroupViewModelFactory.CollectionLists.Contains(element.ListPath))
            .Select(element => element.Path)
            .ToList();
        var ruleListPaths = change.NamedElements
            .Where(element => element.ParentPath is not null
                && collectionElementPaths.Contains(element.ParentPath, StringComparer.Ordinal)
                && string.Equals(element.ListName, FirewallPolicyRuleCollectionGroupViewModelFactory.RuleList, StringComparison.Ordinal))
            .Select(element => element.ListPath)
            .ToList();

        return change.AttributeChanges.Any(attribute =>
            attribute.Collection?.OrderChanged == true
            && (FirewallPolicyRuleCollectionGroupViewModelFactory.CollectionLists.Contains(attribute.Name)
                || ruleListPaths.Contains(attribute.Name, StringComparer.Ordinal)));
    }
}
