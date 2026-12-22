using Oocx.TfPlan2Md.MarkdownGeneration.Services;

namespace Oocx.TfPlan2Md.MarkdownGeneration;

/// <summary>
/// Semantic formatting helpers for attribute values.
/// </summary>
internal static partial class MarkdownHelpers
{
    /// <summary>
    /// Formats attribute values for table context using icon registry overrides when supplied.
    /// </summary>
    /// <param name="attributeName">The attribute name driving semantic formatting.</param>
    /// <param name="value">The raw attribute value.</param>
    /// <param name="providerName">The Terraform provider name for provider-aware fallbacks.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry.</param>
    /// <param name="iconProviderRegistry">Optional icon provider registry.</param>
    /// <returns>Formatted value suitable for markdown tables.</returns>
    internal static string FormatAttributeValueTableWithRegistry(
        string? attributeName,
        string? value,
        string? providerName,
        ValueFormatterRegistry? valueFormatterRegistry,
        IconProviderRegistry? iconProviderRegistry)
    {
        return FormatAttributeValueTableWithRegistryResource(attributeName, value, providerName, null, valueFormatterRegistry, iconProviderRegistry);
    }

    /// <summary>
    /// Formats attribute values for table context using resource-aware icon registry overrides when supplied.
    /// </summary>
    /// <param name="attributeName">The attribute name driving semantic formatting.</param>
    /// <param name="value">The raw attribute value.</param>
    /// <param name="providerName">The Terraform provider name for provider-aware fallbacks.</param>
    /// <param name="resourceType">The resource type for icon resolution.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry.</param>
    /// <param name="iconProviderRegistry">Optional icon provider registry.</param>
    /// <returns>Formatted value suitable for markdown tables.</returns>
    internal static string FormatAttributeValueTableWithRegistryResource(
        string? attributeName,
        string? value,
        string? providerName,
        string? resourceType,
        ValueFormatterRegistry? valueFormatterRegistry,
        IconProviderRegistry? iconProviderRegistry)
    {
        return Helpers.DisplayValueMarkdown.TableCell(
            AttributeDisplay(attributeName, value, providerName, resourceType, valueFormatterRegistry, iconProviderRegistry),
            valueFormatterRegistry?.Identity?.Markers);
    }

    /// <summary>
    /// Formats attribute values without wrapping using icon registry overrides when supplied.
    /// </summary>
    /// <param name="attributeName">The attribute name driving semantic formatting.</param>
    /// <param name="value">The raw attribute value.</param>
    /// <param name="providerName">The Terraform provider name for provider-aware fallbacks.</param>
    /// <param name="iconProviderRegistry">Optional icon provider registry.</param>
    /// <returns>Plain text value with semantic icons, no markdown or HTML wrapping.</returns>
    internal static string FormatAttributeValuePlainWithRegistry(
        string? attributeName,
        string? value,
        string? providerName,
        IconProviderRegistry? iconProviderRegistry)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var normalizedValue = value.Trim();
        var registryIcon = iconProviderRegistry?.TryGetIcon(new ServiceResolutionContext(providerName, null, attributeName, value));
        if (!string.IsNullOrWhiteSpace(registryIcon))
        {
            return $"{registryIcon}{NonBreakingSpace}{normalizedValue}";
        }

        return FormatAttributeValuePlain(attributeName, value);
    }
}
