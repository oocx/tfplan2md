using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;

namespace Oocx.TfPlan2Md.Providers.AzureDevOps.Models;

/// <summary>
/// Extracts descriptor values for Azure DevOps child resources.
/// </summary>
/// <remarks>
/// Related feature: docs/features/068-parent-child-resource-grouping/specification.md.
/// </remarks>
internal sealed class AzureDevOpsDescriptorRowExtractor : IChildRowExtractor
{
    /// <summary>
    /// The column key for the extracted value.
    /// </summary>
    private readonly string _columnKey;

    /// <summary>
    /// The attribute name used for formatting rules.
    /// </summary>
    private readonly string _attributeName;

    /// <summary>
    /// Candidate property names to resolve from object states.
    /// </summary>
    private readonly IReadOnlyList<string> _propertyNames;

    /// <summary>
    /// Property names excluded when extracting uncolumned attributes from object child states.
    /// </summary>
    private readonly HashSet<string> _excludedExtraKeys;

    /// <summary>
    /// Initializes a new instance of the <see cref="AzureDevOpsDescriptorRowExtractor"/> class.
    /// </summary>
    /// <param name="columnKey">The column key used in row values.</param>
    /// <param name="attributeName">The attribute name for formatting.</param>
    /// <param name="propertyNames">The property names to probe for descriptor values.</param>
    /// <param name="excludedReferenceAttributes">Optional parent-link metadata attribute names to ignore when surfacing uncolumned attributes.</param>
    public AzureDevOpsDescriptorRowExtractor(
        string columnKey,
        string attributeName,
        IReadOnlyList<string> propertyNames,
        IReadOnlyList<string>? excludedReferenceAttributes = null)
    {
        _columnKey = columnKey;
        _attributeName = attributeName;
        _propertyNames = propertyNames;
        _excludedExtraKeys = new HashSet<string>(propertyNames, StringComparer.OrdinalIgnoreCase) { "id" };
        if (excludedReferenceAttributes is not null)
        {
            foreach (var attr in excludedReferenceAttributes)
            {
                _excludedExtraKeys.Add(attr);
            }
        }
    }

    /// <summary>
    /// Extracts the descriptor value for the child resource.
    /// </summary>
    /// <param name="childState">The child JSON state.</param>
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
        var rawValue = ResolveDescriptor(childState);
        var formatted = rawValue.StartsWith('[') && rawValue.EndsWith(']')
            ? FormatArrayElements(rawValue, providerName, valueFormatterRegistry, iconProviderRegistry)
            : MarkdownHelpers.FormatAttributeValueTableWithRegistry(
                _attributeName,
                rawValue,
                providerName,
                valueFormatterRegistry,
                iconProviderRegistry);

        var extras = childState is JsonElement element
            ? UncolumnedAttributeHelper.Extract(element, _excludedExtraKeys)
            : new Dictionary<string, string>(StringComparer.Ordinal);
        var combined = UncolumnedAttributeHelper.AppendSingle(formatted, extras, wrapPlainBaseWithBackticks: false);

        return new Dictionary<string, string> { [_columnKey] = combined };
    }

    /// <summary>
    /// Formats individual elements of a JSON array by applying value formatters to each element.
    /// </summary>
    /// <param name="jsonArray">The JSON array string.</param>
    /// <param name="providerName">The provider name for formatting context.</param>
    /// <param name="valueFormatterRegistry">The value formatter registry for formatting values.</param>
    /// <param name="iconProviderRegistry">The icon provider registry for semantic icons.</param>
    /// <returns>A formatted string with comma-separated formatted elements.</returns>
    private string FormatArrayElements(
        string jsonArray,
        string providerName,
        ValueFormatterRegistry? valueFormatterRegistry,
        IconProviderRegistry? iconProviderRegistry)
    {
        try
        {
            var array = JsonElement.Parse(jsonArray);
            var formattedElements = new List<string>();

            foreach (var element in array.EnumerateArray())
            {
                var value = element.ValueKind == JsonValueKind.String
                    ? element.GetString() ?? string.Empty
                    : element.ToString();

                var formatted = MarkdownHelpers.FormatAttributeValueTableWithRegistry(
                    _attributeName,
                    value,
                    providerName,
                    valueFormatterRegistry,
                    iconProviderRegistry);

                formattedElements.Add(formatted);
            }

            if (formattedElements.Count == 0)
            {
                return "-";
            }

            // Preserve individual backticked code spans per element rather than merging into a single span.
            return string.Join(", ", formattedElements);
        }
        catch
        {
            // If parsing fails, return the original array string
            return MarkdownHelpers.FormatCodeTable(jsonArray);
        }
    }

    /// <summary>
    /// Resolves a descriptor value from inline or separate resource state.
    /// </summary>
    /// <param name="state">The JSON state to inspect.</param>
    /// <returns>The resolved descriptor value, or empty string.</returns>
    private string ResolveDescriptor(object? state)
    {
        if (state is not JsonElement element)
        {
            return string.Empty;
        }

        if (element.ValueKind == JsonValueKind.String)
        {
            return element.GetString() ?? string.Empty;
        }

        if (element.ValueKind == JsonValueKind.Array)
        {
            // Handle arrays by returning the JSON representation
            // Formatting will be applied by FormatAttributeValueTableWithRegistry
            return element.ToString();
        }

        if (element.ValueKind != JsonValueKind.Object)
        {
            return element.ToString();
        }

        foreach (var propertyName in _propertyNames)
        {
            if (!element.TryGetProperty(propertyName, out var property))
            {
                continue;
            }

            if (property.ValueKind == JsonValueKind.String)
            {
                return property.GetString() ?? string.Empty;
            }

            if (property.ValueKind == JsonValueKind.Array)
            {
                // Handle arrays by returning the JSON representation
                // Formatting will be applied by FormatAttributeValueTableWithRegistry
                return property.ToString();
            }

            return property.ToString();
        }

        return string.Empty;
    }

    /// <summary>
    /// Extracts column values with inline diffs for a descriptor that changed between before/after states.
    /// </summary>
    /// <param name="beforeState">The descriptor state before the change.</param>
    /// <param name="afterState">The descriptor state after the change.</param>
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
        var beforePlain = FormatPlainDescriptorValue(beforeState, providerName, valueFormatterRegistry, iconProviderRegistry);
        var afterPlain = FormatPlainDescriptorValue(afterState, providerName, valueFormatterRegistry, iconProviderRegistry);
        var beforeExtras = beforeState is JsonElement beforeElement
            ? UncolumnedAttributeHelper.Extract(beforeElement, _excludedExtraKeys)
            : new Dictionary<string, string>(StringComparer.Ordinal);
        var afterExtras = afterState is JsonElement afterElement
            ? UncolumnedAttributeHelper.Extract(afterElement, _excludedExtraKeys)
            : new Dictionary<string, string>(StringComparer.Ordinal);

        if (string.Equals(beforePlain, afterPlain, StringComparison.Ordinal)
            && UncolumnedAttributeHelper.DictionariesEqual(beforeExtras, afterExtras))
        {
            return ExtractRow(afterState, providerName, valueFormatterRegistry, iconProviderRegistry);
        }

        var baseCell = string.Equals(beforePlain, afterPlain, StringComparison.Ordinal)
            ? ExtractRow(afterState, providerName, valueFormatterRegistry, null)[_columnKey]
            : MarkdownHelpers.FormatDiff(beforePlain, afterPlain, largeValueFormat.ToString());

        // When only extras changed, preserve properly iconized/formatted base descriptor cell.
        if (string.Equals(beforePlain, afterPlain, StringComparison.Ordinal))
        {
            var rawAfter = ResolveDescriptor(afterState);
            baseCell = rawAfter.StartsWith('[') && rawAfter.EndsWith(']')
                ? FormatArrayElements(rawAfter, providerName, valueFormatterRegistry, iconProviderRegistry)
                : MarkdownHelpers.FormatAttributeValueTableWithRegistry(_attributeName, rawAfter, providerName, valueFormatterRegistry, iconProviderRegistry);
        }

        var combined = UncolumnedAttributeHelper.AppendDiff(baseCell, beforeExtras, afterExtras, largeValueFormat);
        return new Dictionary<string, string> { [_columnKey] = combined };
    }

    /// <summary>
    /// Formats a descriptor or descriptor array into plain text (with resolved display names/icons and no backticks)
    /// for <see cref="MarkdownHelpers.FormatDiff"/> comparison.
    /// </summary>
    private string FormatPlainDescriptorValue(
        object? state,
        string providerName,
        ValueFormatterRegistry? valueFormatterRegistry,
        IconProviderRegistry? iconProviderRegistry)
    {
        var rawValue = ResolveDescriptor(state);
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            return "-";
        }

        if (rawValue.StartsWith('[') && rawValue.EndsWith(']'))
        {
            try
            {
                var array = JsonElement.Parse(rawValue);
                var items = new List<string>();
                foreach (var element in array.EnumerateArray())
                {
                    var itemValue = element.ValueKind == JsonValueKind.String
                        ? element.GetString() ?? string.Empty
                        : element.ToString();
                    items.Add(MarkdownHelpers.ResolvePlainLargeValue(
                        itemValue, _attributeName, providerName, null, valueFormatterRegistry, iconProviderRegistry) ?? itemValue);
                }

                return items.Count == 0 ? "-" : string.Join(", ", items);
            }
            catch
            {
                return rawValue;
            }
        }

        return MarkdownHelpers.ResolvePlainLargeValue(
            rawValue, _attributeName, providerName, null, valueFormatterRegistry, iconProviderRegistry) ?? rawValue;
    }
}
