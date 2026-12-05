using System;
using System.Collections.Generic;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;

namespace Oocx.TfPlan2Md.Providers.AzureAD.Models;

/// <summary>
/// Extracts Azure AD group member values for inline child tables.
/// </summary>
/// <remarks>
/// Related feature: docs/features/068-parent-child-resource-grouping/specification.md.
/// </remarks>
internal sealed class AzureAdGroupMemberRowExtractor : IChildRowExtractor
{
    /// <summary>
    /// Property names already displayed in the member column or skipped as parent-link metadata.
    /// </summary>
    private static readonly HashSet<string> ColumnedOrReferenceKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "group_object_id",
        "member_object_id",
        "member",
        "id"
    };

    /// <summary>
    /// Extracts the member row values from Azure AD group member state.
    /// </summary>
    /// <param name="childState">The child JSON state for the member.</param>
    /// <param name="providerName">The provider name for formatting context.</param>
    /// <param name="valueFormatterRegistry">The value formatter registry for formatting values.</param>
    /// <param name="iconProviderRegistry">The icon provider registry for semantic icons.</param>
    /// <returns>The formatted row values.</returns>
    public IReadOnlyDictionary<string, string> ExtractRow(
        object? childState,
        string providerName,
        ValueFormatterRegistry? valueFormatterRegistry,
        IconProviderRegistry? iconProviderRegistry)
    {
        var rawMember = ResolveMemberId(childState);
        var formatted = MarkdownHelpers.FormatAttributeValueTableWithRegistry(
            "member_object_id",
            rawMember,
            providerName,
            valueFormatterRegistry,
            iconProviderRegistry);

        var extras = childState is JsonElement element
            ? UncolumnedAttributeHelper.Extract(element, ColumnedOrReferenceKeys)
            : new Dictionary<string, string>(StringComparer.Ordinal);
        var combined = UncolumnedAttributeHelper.AppendSingle(formatted, extras, wrapPlainBaseWithBackticks: false);

        return new Dictionary<string, string> { ["member"] = combined };
    }

    /// <summary>
    /// Resolves the member identifier from either inline or separate child state.
    /// </summary>
    /// <param name="state">The child state to inspect.</param>
    /// <returns>The resolved member identifier, or an empty string.</returns>
    private static string ResolveMemberId(object? state)
    {
        if (state is JsonElement element)
        {
            if (element.ValueKind == JsonValueKind.Object)
            {
                var memberId = JsonStateReader.GetStringProperty(element, "member_object_id")
                    ?? JsonStateReader.GetStringProperty(element, "member");

                return memberId ?? string.Empty;
            }

            if (element.ValueKind == JsonValueKind.String)
            {
                return element.GetString() ?? string.Empty;
            }

            return element.ToString();
        }

        return string.Empty;
    }

    /// <summary>
    /// Extracts column values with inline diffs for a member that changed between before/after states.
    /// </summary>
    /// <param name="beforeState">The member state before the change.</param>
    /// <param name="afterState">The member state after the change.</param>
    /// <param name="providerName">The provider name for formatting context.</param>
    /// <param name="valueFormatterRegistry">The value formatter registry for formatting values.</param>
    /// <param name="iconProviderRegistry">The icon provider registry for semantic icons.</param>
    /// <param name="largeValueFormat">The preferred format for rendering large value diffs.</param>
    /// <returns>A mapping from column property names to formatted display values with inline diffs.</returns>
    public IReadOnlyDictionary<string, string> ExtractDiffRow(
        object? beforeState,
        object? afterState,
        string providerName,
        ValueFormatterRegistry? valueFormatterRegistry,
        IconProviderRegistry? iconProviderRegistry,
        LargeValueFormat largeValueFormat)
    {
        var beforeMember = ResolveMemberId(beforeState);
        var afterMember = ResolveMemberId(afterState);
        var beforeExtras = beforeState is JsonElement beforeElement
            ? UncolumnedAttributeHelper.Extract(beforeElement, ColumnedOrReferenceKeys)
            : new Dictionary<string, string>(StringComparer.Ordinal);
        var afterExtras = afterState is JsonElement afterElement
            ? UncolumnedAttributeHelper.Extract(afterElement, ColumnedOrReferenceKeys)
            : new Dictionary<string, string>(StringComparer.Ordinal);

        if (string.Equals(beforeMember, afterMember, StringComparison.Ordinal)
            && UncolumnedAttributeHelper.DictionariesEqual(beforeExtras, afterExtras))
        {
            return ExtractRow(afterState, providerName, valueFormatterRegistry, iconProviderRegistry);
        }

        var beforePlain = FormatPlainMember(beforeMember, providerName, valueFormatterRegistry, iconProviderRegistry);
        var afterPlain = FormatPlainMember(afterMember, providerName, valueFormatterRegistry, iconProviderRegistry);
        var memberDiff = string.Equals(beforePlain, afterPlain, StringComparison.Ordinal)
            ? MarkdownHelpers.FormatAttributeValueTableWithRegistry("member_object_id", afterMember, providerName, valueFormatterRegistry, iconProviderRegistry)
            : MarkdownHelpers.FormatDiff(beforePlain, afterPlain, largeValueFormat.ToString());

        var combined = UncolumnedAttributeHelper.AppendDiff(memberDiff, beforeExtras, afterExtras, largeValueFormat);
        return new Dictionary<string, string> { ["member"] = combined };
    }

    /// <summary>
    /// Resolves a member ID to plain text (without backticks) for inline diff comparison.
    /// </summary>
    private static string FormatPlainMember(
        string rawMember,
        string providerName,
        ValueFormatterRegistry? valueFormatterRegistry,
        IconProviderRegistry? iconProviderRegistry)
    {
        if (string.IsNullOrWhiteSpace(rawMember))
        {
            return "-";
        }

        return MarkdownHelpers.ResolvePlainLargeValue(
            rawMember,
            "member_object_id",
            providerName,
            null,
            valueFormatterRegistry,
            iconProviderRegistry) ?? rawMember;
    }
}
