using System;
using System.Collections.Generic;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Providers.AzureAD.Models;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Models;

/// <summary>
/// Extracts Azure RM subnet row values for inline child tables.
/// </summary>
/// <remarks>
/// Related feature: docs/features/068-parent-child-resource-grouping/azure-rm-batch-specification.md.
/// Supports both inline subnets (via azurerm_virtual_network.subnet attribute) and separate azurerm_subnet resources.
/// </remarks>
internal sealed class AzureRmSubnetRowExtractor : IChildRowExtractor
{
    /// <summary>
    /// Subnet property names already rendered in dedicated columns or skipped as parent-link metadata.
    /// </summary>
    private static readonly HashSet<string> ColumnedOrReferenceKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "name",
        "address_prefix",
        "address_prefixes",
        "security_group",
        "delegation",
        "virtual_network_name",
        "resource_group_name",
        "id"
    };

    /// <summary>
    /// Extracts the subnet row values from Azure RM subnet state.
    /// </summary>
    /// <param name="childState">The child JSON state for the subnet.</param>
    /// <param name="providerName">The provider name for formatting context.</param>
    /// <param name="valueFormatterRegistry">The value formatter registry for formatting values.</param>
    /// <param name="iconProviderRegistry">The icon provider registry for semantic icons.</param>
    /// <returns>The formatted row values with columns: name, address_prefixes, nsg, delegation.</returns>
    public IReadOnlyDictionary<string, string> ExtractRow(
        object? childState,
        string providerName,
        ValueFormatterRegistry? valueFormatterRegistry,
        IconProviderRegistry? iconProviderRegistry)
    {
        if (childState is not JsonElement element)
        {
            return new Dictionary<string, string>();
        }

        var name = FormatAttribute(element, "name", providerName, valueFormatterRegistry, iconProviderRegistry);
        var addressPrefixes = FormatAddressPrefixes(element, providerName, valueFormatterRegistry, iconProviderRegistry);
        var nsg = FormatNsg(element, providerName, valueFormatterRegistry, iconProviderRegistry);
        var delegation = ExtractDelegation(element);
        var extras = UncolumnedAttributeHelper.Extract(element, ColumnedOrReferenceKeys);
        var other = UncolumnedAttributeHelper.AppendSingle(
            "-",
            extras,
            wrapPlainBaseWithBackticks: false);

        return new Dictionary<string, string>
        {
            ["name"] = name,
            ["address_prefixes"] = addressPrefixes,
            ["nsg"] = nsg,
            ["delegation"] = delegation,
            ["other"] = other
        };
    }

    /// <summary>
    /// Formats a subnet attribute using the formatter registry.
    /// </summary>
    private static string FormatAttribute(
        JsonElement element,
        string attributeName,
        string providerName,
        ValueFormatterRegistry? valueFormatterRegistry,
        IconProviderRegistry? iconProviderRegistry)
    {
        var value = JsonStateReader.GetStringProperty(element, attributeName);
        if (string.IsNullOrEmpty(value))
        {
            return "-";
        }

        return MarkdownHelpers.FormatAttributeValueTableWithRegistry(
            attributeName,
            value,
            providerName,
            valueFormatterRegistry,
            iconProviderRegistry);
    }

    /// <summary>
    /// Formats all address prefixes as a comma-separated list with network icons.
    /// </summary>
    private static string FormatAddressPrefixes(
        JsonElement element,
        string providerName,
        ValueFormatterRegistry? valueFormatterRegistry,
        IconProviderRegistry? iconProviderRegistry)
    {
        if (!element.TryGetProperty("address_prefixes", out var prefixesProperty))
        {
            // Fallback to singular address_prefix
            return FormatAttribute(element, "address_prefix", providerName, valueFormatterRegistry, iconProviderRegistry);
        }

        if (prefixesProperty.ValueKind != JsonValueKind.Array)
        {
            return "-";
        }

        var prefixes = new List<string>();
        foreach (var prefix in prefixesProperty.EnumerateArray())
        {
            if (prefix.ValueKind == JsonValueKind.String)
            {
                var formatted = MarkdownHelpers.FormatAttributeValueTableWithRegistry(
                    "address_prefix",
                    prefix.GetString() ?? string.Empty,
                    providerName,
                    valueFormatterRegistry,
                    iconProviderRegistry);
                prefixes.Add(formatted);
            }
        }

        return prefixes.Count == 0 ? "-" : string.Join(", ", prefixes);
    }

    /// <summary>
    /// Formats network security group reference.
    /// </summary>
    private static string FormatNsg(
        JsonElement element,
        string providerName,
        ValueFormatterRegistry? valueFormatterRegistry,
        IconProviderRegistry? iconProviderRegistry)
    {
        // Try security_group attribute first (reference or name)
        var nsgValue = JsonStateReader.GetStringProperty(element, "security_group");
        if (string.IsNullOrEmpty(nsgValue))
        {
            return "-";
        }

        return MarkdownHelpers.FormatAttributeValueTableWithRegistry(
            "security_group",
            nsgValue,
            providerName,
            valueFormatterRegistry,
            iconProviderRegistry);
    }

    /// <summary>
    /// Extracts column values with inline diffs for a subnet that changed between before/after states.
    /// </summary>
    /// <param name="beforeState">The subnet state before the change.</param>
    /// <param name="afterState">The subnet state after the change.</param>
    /// <param name="providerName">The provider name for formatting context.</param>
    /// <param name="valueFormatterRegistry">The value formatter registry for formatting values.</param>
    /// <param name="iconProviderRegistry">The icon provider registry for semantic icons.</param>
    /// <param name="largeValueFormat">The preferred format for rendering large value diffs.</param>
    /// <returns>The formatted row values with inline diffs where values changed.</returns>
    public IReadOnlyDictionary<string, string> ExtractDiffRow(
        object? beforeState,
        object? afterState,
        string providerName,
        ValueFormatterRegistry? valueFormatterRegistry,
        IconProviderRegistry? iconProviderRegistry,
        LargeValueFormat largeValueFormat)
    {
        if (beforeState is not JsonElement beforeElement || afterState is not JsonElement afterElement)
        {
            return new Dictionary<string, string>();
        }

        var format = largeValueFormat.ToString();

        // Extract RAW values without formatting, then format the diff
        // FormatDiff will add HTML styling, so we must NOT pre-format with backticks
        var beforeName = ExtractRawAttribute(beforeElement, "name", providerName, iconProviderRegistry);
        var afterName = ExtractRawAttribute(afterElement, "name", providerName, iconProviderRegistry);
        var nameDiff = MarkdownHelpers.FormatDiff(beforeName, afterName, format);

        var beforeAddressPrefixes = ExtractRawAddressPrefixes(beforeElement, providerName, iconProviderRegistry);
        var afterAddressPrefixes = ExtractRawAddressPrefixes(afterElement, providerName, iconProviderRegistry);
        var addressPrefixesDiff = MarkdownHelpers.FormatDiff(beforeAddressPrefixes, afterAddressPrefixes, format);

        var beforeNsg = ExtractRawNsg(beforeElement, providerName, iconProviderRegistry);
        var afterNsg = ExtractRawNsg(afterElement, providerName, iconProviderRegistry);
        var nsgDiff = MarkdownHelpers.FormatDiff(beforeNsg, afterNsg, format);

        var beforeDelegation = ExtractDelegation(beforeElement);
        var afterDelegation = ExtractDelegation(afterElement);
        var delegationDiff = MarkdownHelpers.FormatDiff(beforeDelegation, afterDelegation, format);
        var beforeExtras = UncolumnedAttributeHelper.Extract(beforeElement, ColumnedOrReferenceKeys);
        var afterExtras = UncolumnedAttributeHelper.Extract(afterElement, ColumnedOrReferenceKeys);
        var otherDiff = UncolumnedAttributeHelper.AppendDiff(
            "-",
            beforeExtras,
            afterExtras,
            largeValueFormat);

        return new Dictionary<string, string>
        {
            ["name"] = nameDiff,
            ["address_prefixes"] = addressPrefixesDiff,
            ["nsg"] = nsgDiff,
            ["delegation"] = delegationDiff,
            ["other"] = otherDiff
        };
    }

    /// <summary>
    /// Extracts raw attribute value with icons but without backtick wrapping (for diff generation).
    /// </summary>
    private static string ExtractRawAttribute(
        JsonElement element,
        string attributeName,
        string providerName,
        IconProviderRegistry? iconProviderRegistry)
    {
        var value = JsonStateReader.GetStringProperty(element, attributeName);
        if (string.IsNullOrEmpty(value))
        {
            return "-";
        }

        // Use FormatAttributeValuePlainWithRegistry which adds icons but NOT backticks
        return MarkdownHelpers.FormatAttributeValuePlainWithRegistry(
            attributeName,
            value,
            providerName,
            iconProviderRegistry);
    }

    /// <summary>
    /// Extracts all raw address prefixes with icons but without backtick wrapping (for diff generation).
    /// </summary>
    private static string ExtractRawAddressPrefixes(
        JsonElement element,
        string providerName,
        IconProviderRegistry? iconProviderRegistry)
    {
        if (!element.TryGetProperty("address_prefixes", out var prefixesProperty))
        {
            // Fallback to singular address_prefix
            return ExtractRawAttribute(element, "address_prefix", providerName, iconProviderRegistry);
        }

        if (prefixesProperty.ValueKind != JsonValueKind.Array)
        {
            return "-";
        }

        var prefixes = new List<string>();
        foreach (var prefix in prefixesProperty.EnumerateArray())
        {
            if (prefix.ValueKind == JsonValueKind.String)
            {
                var formatted = MarkdownHelpers.FormatAttributeValuePlainWithRegistry(
                    "address_prefix",
                    prefix.GetString() ?? string.Empty,
                    providerName,
                    iconProviderRegistry);
                prefixes.Add(formatted);
            }
        }

        return prefixes.Count == 0 ? "-" : string.Join(", ", prefixes);
    }

    /// <summary>
    /// Extracts raw NSG value with icons but without backtick wrapping (for diff generation).
    /// </summary>
    private static string ExtractRawNsg(
        JsonElement element,
        string providerName,
        IconProviderRegistry? iconProviderRegistry)
    {
        var nsgValue = JsonStateReader.GetStringProperty(element, "security_group");
        if (string.IsNullOrEmpty(nsgValue))
        {
            return "-";
        }

        return MarkdownHelpers.FormatAttributeValuePlainWithRegistry(
            "security_group",
            nsgValue,
            providerName,
            iconProviderRegistry);
    }

    /// <summary>
    /// Extracts all service delegation blocks including delegation names, service names, and actions.
    /// </summary>
    private static string ExtractDelegation(JsonElement element)
    {
        if (!element.TryGetProperty("delegation", out var delegationProperty)
            || delegationProperty.ValueKind != JsonValueKind.Array
            || delegationProperty.GetArrayLength() == 0)
        {
            return "-";
        }

        var entries = new List<string>();
        foreach (var delegation in delegationProperty.EnumerateArray())
        {
            if (delegation.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            AppendDelegationEntries(delegation, entries);
        }

        return entries.Count == 0 ? "-" : string.Join(", ", entries);
    }

    /// <summary>
    /// Formats service delegation items from one <c>delegation</c> block into <paramref name="entries"/>.
    /// </summary>
    /// <param name="delegation">The JSON object of a <c>delegation</c> item.</param>
    /// <param name="entries">Accumulator list receiving formatted delegation summaries.</param>
    private static void AppendDelegationEntries(JsonElement delegation, List<string> entries)
    {
        var outerName = JsonStateReader.GetStringProperty(delegation, "name");
        if (!delegation.TryGetProperty("service_delegation", out var serviceList)
            || serviceList.ValueKind != JsonValueKind.Array
            || serviceList.GetArrayLength() == 0)
        {
            if (!string.IsNullOrEmpty(outerName))
            {
                entries.Add(outerName);
            }

            return;
        }

        foreach (var serviceDelegation in serviceList.EnumerateArray())
        {
            if (serviceDelegation.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var serviceName = JsonStateReader.GetStringProperty(serviceDelegation, "name");
            var label = FormatDelegationLabel(outerName, serviceName);
            var actions = ReadActions(serviceDelegation);
            if (!string.IsNullOrEmpty(label) && actions.Count > 0)
            {
                entries.Add($"{label} [{string.Join(", ", actions)}]");
            }
            else if (!string.IsNullOrEmpty(label))
            {
                entries.Add(label);
            }
            else if (actions.Count > 0)
            {
                entries.Add($"[{string.Join(", ", actions)}]");
            }
        }
    }

    /// <summary>
    /// Combines optional outer delegation name and inner service delegation name without redundancy.
    /// </summary>
    /// <param name="outerName">Outer delegation block name.</param>
    /// <param name="serviceName">Service delegation provider name.</param>
    /// <returns>Formatted delegation label.</returns>
    private static string FormatDelegationLabel(string? outerName, string? serviceName)
    {
        if (string.IsNullOrEmpty(outerName))
        {
            return serviceName ?? string.Empty;
        }

        if (string.IsNullOrEmpty(serviceName) || string.Equals(outerName, serviceName, StringComparison.Ordinal))
        {
            return outerName;
        }

        return $"{outerName}: {serviceName}";
    }

    /// <summary>
    /// Reads all action strings from a <c>service_delegation</c> JSON object.
    /// </summary>
    /// <param name="serviceDelegation">The <c>service_delegation</c> JSON object.</param>
    /// <returns>List of non-empty action strings.</returns>
    private static List<string> ReadActions(JsonElement serviceDelegation)
    {
        var actions = new List<string>();
        if (!serviceDelegation.TryGetProperty("actions", out var actionsProperty) || actionsProperty.ValueKind != JsonValueKind.Array)
        {
            return actions;
        }

        foreach (var action in actionsProperty.EnumerateArray())
        {
            if (action.ValueKind == JsonValueKind.String)
            {
                var text = action.GetString();
                if (!string.IsNullOrEmpty(text))
                {
                    actions.Add(text);
                }
            }
        }

        return actions;
    }
}
