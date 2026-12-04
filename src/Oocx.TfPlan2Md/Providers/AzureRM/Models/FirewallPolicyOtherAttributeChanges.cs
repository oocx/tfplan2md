using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Models;

/// <summary>
/// Changed rule attributes that have no column of their own, shown in the Description cell (F9).
/// Related feature: docs/features/158-name-matched-object-lists/design.md (section 11, cells).
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Maintainability",
    "CA1506:Avoid excessive class coupling",
    Justification = "Groups changed rows by attribute and formats both sides from raw JSON with shared diff formatting (feature 158).")]
internal static class FirewallPolicyOtherAttributeChanges
{
    /// <summary>
    /// Appends changed attributes that no column shows (for example <c>http_headers</c>) to the Description cell as
    /// <c>- attribute: before</c> / <c>+ attribute: after</c> lines, so every change stays visible in the row (F9).
    /// </summary>
    /// <param name="descriptionCell">The formatted Description cell.</param>
    /// <param name="rule">The rule node.</param>
    /// <param name="columns">The columns of the rule type.</param>
    /// <param name="before">The raw before rule.</param>
    /// <param name="after">The raw after rule.</param>
    /// <param name="beforeSensitive">Flattened before-side sensitivity map.</param>
    /// <param name="afterSensitive">Flattened after-side sensitivity map.</param>
    /// <param name="options">The render options.</param>
    /// <returns>The Description cell with the other changes appended.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Maintainability",
        "CA1506:Avoid excessive class coupling",
        Justification = "See the type-level justification.")]
    internal static string Append(
        string descriptionCell,
        NamedElementNode rule,
        IReadOnlyList<FirewallPolicyRuleColumn> columns,
        JsonElement? before,
        JsonElement? after,
        Dictionary<string, string?> beforeSensitive,
        Dictionary<string, string?> afterSensitive,
        FirewallPolicyRenderOptions options)
    {
        if (rule.Status != NamedElementStatus.Changed)
        {
            return descriptionCell;
        }

        var consumed = columns.SelectMany(column => column.Attributes).Append(FirewallPolicyRuleRowBuilder.NameAttribute).ToHashSet(System.StringComparer.Ordinal);
        // Nested named lists (for example http_headers matched by name) report their changes as nested elements.
        var nested = rule.Children
            .Where(child => child.Status != NamedElementStatus.Unchanged)
            .Select(child => (Attribute: TopAttribute(child.Element.ListName), IsSensitive: SubtreeRows(child).Any(row => row.IsSensitive)));
        var others = rule.Rows
            .Where(row => !row.IsUnchanged)
            .Select(row => (Attribute: TopAttribute(row.RelativeName), row.IsSensitive))
            .Concat(nested)
            .Where(entry => !consumed.Contains(entry.Attribute))
            .GroupBy(entry => entry.Attribute, System.StringComparer.Ordinal)
            .OrderBy(group => group.Key, System.StringComparer.Ordinal)
            .ToList();
        if (others.Count == 0)
        {
            return descriptionCell;
        }

        var beforeLines = new List<string>();
        var afterLines = new List<string>();
        foreach (var group in others)
        {
            var beforePath = rule.Element.BeforeSourcePath is { } beforeSource ? $"{beforeSource}.{group.Key}" : null;
            var afterPath = rule.Element.AfterSourcePath is { } afterSource ? $"{afterSource}.{group.Key}" : null;
            var isSensitive = group.Any(entry => entry.IsSensitive)
                || SensitivityHelper.IsSensitiveAttribute(beforePath, afterPath, beforeSensitive, afterSensitive)
                || (beforePath is not null && SensitivityHelper.HasPathOrDescendantSensitivity(beforePath, beforeSensitive))
                || (afterPath is not null && SensitivityHelper.HasPathOrDescendantSensitivity(afterPath, afterSensitive));
            var masked = !options.ShowSensitive && isSensitive;
            beforeLines.Add($"{group.Key}: {(masked ? FirewallPolicyRuleRowBuilder.SensitivePlaceholder : Compact(before, group.Key))}");
            afterLines.Add($"{group.Key}: {(masked ? FirewallPolicyRuleRowBuilder.SensitivePlaceholder : Compact(after, group.Key))}");
        }

        var diff = MarkdownHelpers.FormatItemListDiff(beforeLines, afterLines, options.Format);
        return descriptionCell == "-" ? diff : $"{descriptionCell}<br>{diff}";
    }

    /// <summary>
    /// Recursively collects all attribute rows inside <paramref name="node"/> and its nested child elements.
    /// </summary>
    /// <param name="node">The starting element node.</param>
    /// <returns>All attribute rows in the subtree.</returns>
    private static IEnumerable<AttributeChangeModel> SubtreeRows(NamedElementNode node)
        => node.Rows.Concat(node.Children.SelectMany(SubtreeRows));

    /// <summary>
    /// Formats an uncolumned rule attribute value compactly, returning <c>-</c> when absent or null.
    /// </summary>
    /// <param name="rule">The raw rule JSON object.</param>
    /// <param name="attribute">The top-level rule attribute name.</param>
    /// <returns>The compact serialized value or <c>-</c>.</returns>
    private static string Compact(JsonElement? rule, string attribute)
        => rule is { ValueKind: JsonValueKind.Object } obj && obj.TryGetProperty(attribute, out var value) && value.ValueKind != JsonValueKind.Null
            ? CollectionValues.Compact(value)
            : "-";

    /// <summary>
    /// Extracts the top-level rule attribute name from a relative attribute path.
    /// </summary>
    /// <param name="relativeName">The attribute path relative to the rule element.</param>
    /// <returns>The top-level attribute name.</returns>
    private static string TopAttribute(string relativeName)
    {
        var end = relativeName.IndexOfAny(['.', '[']);
        return end < 0 ? relativeName : relativeName[..end];
    }
}
