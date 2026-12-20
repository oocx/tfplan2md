using System;
using System.Collections.Generic;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Masking;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Models;

/// <summary>
/// Formats collection section headings (<c>priority</c> and <c>action</c>) for
/// <c>azurerm_firewall_policy_rule_collection_group</c>, preserving <c>(known after apply)</c> and
/// <c>(sensitive)</c> placeholders instead of falling back to prior values.
/// Related feature: docs/features/158-name-matched-object-lists/design.md (section 11).
/// </summary>
internal static class FirewallPolicyRuleCollectionGroupHeading
{
    /// <summary>Shared empty sensitivity dictionary used when querying one side at a time.</summary>
    private static readonly Dictionary<string, string?> NoSensitivity = [];

    /// <summary>
    /// Formats a collection heading field (<c>priority</c> or <c>action</c>), showing <c>before → after</c> when changed.
    /// </summary>
    /// <param name="before">The raw before collection JSON.</param>
    /// <param name="after">The raw after collection JSON.</param>
    /// <param name="element">The collection element skeleton.</param>
    /// <param name="change">The resource change.</param>
    /// <param name="beforeSensitive">Flattened before-side sensitivity map.</param>
    /// <param name="afterSensitive">Flattened after-side sensitivity map.</param>
    /// <param name="showSensitive">Whether sensitive values are shown unmasked.</param>
    /// <param name="twoSided">Whether before/after comparison applies.</param>
    /// <param name="property">The heading property name (<c>priority</c> or <c>action</c>).</param>
    /// <param name="format">Formatter applied to known non-sensitive values.</param>
    /// <returns>The formatted heading fragment, or empty when absent on both sides.</returns>
    internal static string FormatAttribute(
        JsonElement? before,
        JsonElement? after,
        NamedElementModel element,
        ResourceChangeModel change,
        Dictionary<string, string?> beforeSensitive,
        Dictionary<string, string?> afterSensitive,
        bool showSensitive,
        bool twoSided,
        string property,
        Func<string, string> format)
    {
        var beforeFormatted = FormatSide(
            FirewallPolicyRuleCollectionGroupViewModelFactory.Text(
                FirewallPolicyRuleCollectionGroupViewModelFactory.Property(before, property)),
            element.BeforeSourcePath,
            element.Path,
            property,
            afterSide: false,
            change,
            beforeSensitive,
            showSensitive,
            format);
        var afterFormatted = FormatSide(
            FirewallPolicyRuleCollectionGroupViewModelFactory.Text(
                FirewallPolicyRuleCollectionGroupViewModelFactory.Property(after, property)),
            element.AfterSourcePath,
            element.Path,
            property,
            afterSide: true,
            change,
            afterSensitive,
            showSensitive,
            format);

        if (twoSided && beforeFormatted is not null && afterFormatted is not null
            && (!string.Equals(beforeFormatted, afterFormatted, StringComparison.Ordinal) || IsMaskedChange(before, after, property, beforeFormatted, afterFormatted)))
        {
            return $"{beforeFormatted} → {afterFormatted}";
        }

        return afterFormatted ?? beforeFormatted ?? string.Empty;
    }

    /// <summary>
    /// Checks whether a heading field masked on both sides changed. Both sides show <c>(sensitive)</c>, so the raw values
    /// decide, and a changed sensitive field shows <c>before → after</c> like a changed non-sensitive one
    /// (docs/issues/167-rendering-fixes/analysis.md, scope D, round 6).
    /// </summary>
    /// <param name="before">The raw before collection JSON.</param>
    /// <param name="after">The raw after collection JSON.</param>
    /// <param name="property">The heading property name.</param>
    /// <param name="beforeFormatted">The formatted before value.</param>
    /// <param name="afterFormatted">The formatted after value.</param>
    /// <returns><c>true</c> when both sides are masked and the raw values differ.</returns>
    private static bool IsMaskedChange(JsonElement? before, JsonElement? after, string property, string beforeFormatted, string afterFormatted)
    {
        var masked = MarkdownHelpers.FormatCodeTable(FirewallPolicyRuleRowBuilder.SensitivePlaceholder);
        return string.Equals(beforeFormatted, masked, StringComparison.Ordinal)
            && string.Equals(afterFormatted, masked, StringComparison.Ordinal)
            && !string.Equals(RawText(before, property), RawText(after, property), StringComparison.Ordinal);
    }

    /// <summary>
    /// Returns the raw JSON text of a collection property, for comparison only.
    /// </summary>
    /// <param name="collection">The raw collection JSON, or <c>null</c>.</param>
    /// <param name="property">The property name.</param>
    /// <returns>The raw text, or <c>null</c> when absent.</returns>
    private static string? RawText(JsonElement? collection, string property)
        => collection is { ValueKind: JsonValueKind.Object } element && element.TryGetProperty(property, out var value)
            ? value.GetRawText()
            : null;

    /// <summary>
    /// Formats one side of a collection heading field with sensitivity masking and known-after-apply resolution.
    /// </summary>
    /// <param name="rawValue">The raw scalar text on this side, or <c>null</c>.</param>
    /// <param name="sourcePath">The indexed source path of the collection on this side, or <c>null</c>.</param>
    /// <param name="elementPath">The name-keyed path of the collection.</param>
    /// <param name="property">The heading property name.</param>
    /// <param name="afterSide"><c>true</c> for the after side.</param>
    /// <param name="change">The resource change.</param>
    /// <param name="sensitivity">Flattened sensitivity map for this side.</param>
    /// <param name="showSensitive">Whether sensitive values are shown unmasked.</param>
    /// <param name="format">Formatter applied to known non-sensitive values.</param>
    /// <returns>The formatted value, or <c>null</c> when absent.</returns>
    private static string? FormatSide(
        string? rawValue,
        string? sourcePath,
        string elementPath,
        string property,
        bool afterSide,
        ResourceChangeModel change,
        Dictionary<string, string?> sensitivity,
        bool showSensitive,
        Func<string, string> format)
    {
        if (sourcePath is null)
        {
            return rawValue is null ? null : format(rawValue);
        }

        var attributePath = $"{sourcePath}.{property}";
        if (!showSensitive
            && (SensitivityHelper.IsSensitiveAttribute(attributePath, sensitivity, NoSensitivity)
                || SensitivityHelper.HasPathOrDescendantSensitivity(attributePath, sensitivity)))
        {
            return MarkdownHelpers.FormatCodeTable(FirewallPolicyRuleRowBuilder.SensitivePlaceholder);
        }

        if (rawValue is not null)
        {
            return format(rawValue);
        }

        if (afterSide && AfterUnknownHelper.IsAttributeUnknownAfterApply(change.AfterUnknown, attributePath))
        {
            change.NestedConfigurationReferences.TryGetValue($"{elementPath}.{property}", out var references);
            var label = FirewallPolicyKnownAfterApplyLabels.ResolveLabels(references, wholeUnknown: true, 0)[0];
            return MarkdownHelpers.FormatCodeTable(label);
        }

        return null;
    }
}
