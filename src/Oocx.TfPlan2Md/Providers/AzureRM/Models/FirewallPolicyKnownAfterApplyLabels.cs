using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Models;

/// <summary>
/// Known-after-apply labels for rule values of <c>azurerm_firewall_policy_rule_collection_group</c> (F10). Labels name
/// the resources referenced by the rule attribute in the configuration, best effort.
/// Related feature: docs/features/158-name-matched-object-lists/design.md (section 11).
/// </summary>
internal static class FirewallPolicyKnownAfterApplyLabels
{
    /// <summary>The placeholder used when no reference can be named.</summary>
    internal const string Placeholder = "(known after apply)";

    /// <summary>
    /// Determines whether <paramref name="value"/> is a known-after-apply placeholder produced by this helper.
    /// </summary>
    /// <param name="value">The item value.</param>
    /// <returns><c>true</c> for <c>(known after apply)</c> or <c>(known after apply: ...)</c>.</returns>
    internal static bool IsPlaceholder(string value)
        => string.Equals(value, Placeholder, System.StringComparison.Ordinal)
            || (value.StartsWith("(known after apply: ", System.StringComparison.Ordinal) && value.EndsWith(')'));

    /// <summary>
    /// Resolves the labels for one rule attribute.
    /// </summary>
    /// <param name="references">The attribute's configuration references in source order, or <c>null</c>.</param>
    /// <param name="wholeUnknown">Whether the whole attribute is unknown.</param>
    /// <param name="unknownCount">The number of unknown elements when only some elements are unknown.</param>
    /// <returns>One label per item: per referenced resource when the whole attribute is unknown, otherwise per unknown element.</returns>
    internal static IReadOnlyList<string> ResolveLabels(IReadOnlyList<string>? references, bool wholeUnknown, int unknownCount)
    {
        var all = references ?? [];
        var resources = all
            .Select(reference => ReferenceSelector.SelectResourceLevelReference([reference]))
            .Where(reference => !string.IsNullOrWhiteSpace(reference))
            .Select(reference => reference!)
            .Distinct(System.StringComparer.Ordinal)
            .ToList();

        if (wholeUnknown)
        {
            if (resources.Count > 0)
            {
                return resources.ConvertAll(Label);
            }

            var best = all.Count > 0 ? ReferenceSelector.SelectBestReference(all) : null;
            return [string.IsNullOrWhiteSpace(best) ? Placeholder : Label(best)];
        }

        if (resources.Count == unknownCount)
        {
            return resources.ConvertAll(Label);
        }

        var label = resources.Count == 1 ? Label(resources[0]) : Placeholder;
        return Enumerable.Repeat(label, unknownCount).ToList();
    }

    /// <summary>
    /// Replaces unknown values by known-after-apply labels (F10).
    /// </summary>
    /// <param name="afterUnknown">The raw <c>after_unknown</c> map.</param>
    /// <param name="attributePath">The indexed after-side path of the rule attribute.</param>
    /// <param name="references">The attribute's nested-block configuration references, or <c>null</c>.</param>
    /// <param name="values">The raw after values.</param>
    /// <returns>The values with labels at unknown positions.</returns>
    internal static List<string?> ApplyUnknown(object? afterUnknown, string attributePath, IReadOnlyList<string>? references, List<string?> values)
    {
        if (values.Count == 0 && AfterUnknownHelper.IsAttributeUnknownAfterApply(afterUnknown, attributePath))
        {
            return [.. ResolveLabels(references, wholeUnknown: true, 0)];
        }

        if (AfterUnknownHelper.TryGetNode(afterUnknown, attributePath) is not { ValueKind: JsonValueKind.Array } flags)
        {
            return values;
        }

        var unknownIndices = flags.EnumerateArray()
            .Select((flag, index) => (flag, index))
            .Where(entry => entry.flag.ValueKind == JsonValueKind.True)
            .Select(entry => entry.index)
            .ToList();
        if (unknownIndices.Count == 0)
        {
            return values;
        }

        var labels = ResolveLabels(references, wholeUnknown: false, unknownIndices.Count);
        var result = new List<string?>(values);
        for (var position = 0; position < unknownIndices.Count; position++)
        {
            var index = unknownIndices[position];
            while (result.Count <= index)
            {
                result.Add(null);
            }

            result[index] = labels[position];
        }

        return result;
    }

    /// <summary>
    /// Formats a known-after-apply placeholder containing the referenced Terraform address.
    /// </summary>
    /// <param name="reference">The resolved Terraform resource or attribute reference.</param>
    /// <returns>The formatted known-after-apply label.</returns>
    private static string Label(string reference) => $"(known after apply: {reference})";
}
