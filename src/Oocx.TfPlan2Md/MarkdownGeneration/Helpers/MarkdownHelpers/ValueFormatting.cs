using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Platforms.Azure;

namespace Oocx.TfPlan2Md.MarkdownGeneration;

/// <summary>
/// Value formatting helpers that handle provider-aware rendering and large value detection.
/// </summary>
internal static partial class MarkdownHelpers
{
    /// <summary>
    /// Determines whether a value should be treated as large based on newlines or length.
    /// Related features: docs/features/006-large-attribute-value-display/specification.md, docs/features/019-azure-resource-id-formatting/specification.md.
    /// </summary>
    /// <param name="input">The raw value.</param>
    /// <param name="providerName">The Terraform provider name to allow azurerm-specific exemptions.</param>
    /// <returns>True when the value contains newlines or exceeds 100 characters (unless exempt); otherwise false.</returns>
    public static bool IsLargeValue(string? input, string? providerName = null)
    {
        // Identity markers are not visible text (feature 147).
        input = Identity.IdentityMarkers.Strip(input);
        if (string.IsNullOrEmpty(input))
        {
            return false;
        }

        if (input.Contains('\n', StringComparison.Ordinal) || input.Contains('\r', StringComparison.Ordinal))
        {
            return true;
        }

        if (IsAzurermProvider(providerName) && AzureScopeParser.IsAzureResourceId(input))
        {
            return false;
        }

        return input.Length > 100;
    }

    /// <summary>
    /// Determines whether a value should be rendered as a large value after consulting registered value formatters.
    /// Multi-line values always remain large, while single-line values longer than 100 characters stay inline
    /// when a registered formatter produces a concise formatted representation.
    /// Related feature: docs/features/163-complete-attribute-rendering/specification.md.
    /// </summary>
    /// <param name="input">The raw value.</param>
    /// <param name="providerName">The Terraform provider name.</param>
    /// <param name="resourceType">The Terraform resource type.</param>
    /// <param name="attributeName">The attribute path for formatter matching.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry.</param>
    /// <returns><c>true</c> when the value should be rendered in a large-value block; otherwise <c>false</c>.</returns>
    internal static bool IsLargeValue(
        string? input,
        string? providerName,
        string? resourceType,
        string? attributeName,
        ValueFormatterRegistry? valueFormatterRegistry)
    {
        if (!IsLargeValue(input, providerName))
        {
            return false;
        }

        if (input!.Contains('\n', StringComparison.Ordinal) || input.Contains('\r', StringComparison.Ordinal))
        {
            return true;
        }

        if (valueFormatterRegistry is null || string.IsNullOrWhiteSpace(input))
        {
            return true;
        }

        var context = new ServiceResolutionContext(providerName, resourceType, attributeName, input);
        return valueFormatterRegistry.TryFormat(context) is not { IsBlank: false };
    }

    /// <summary>
    /// The placeholder shown in a compact table cell for a long value that has no short display value.
    /// Related feature: docs/features/163-complete-attribute-rendering/specification.md (F2).
    /// </summary>
    internal const string SeeLargeValuesPlaceholder = "(see Large values)";

    /// <summary>
    /// Returns the short plain-text display value of a large single-line value (for example the icon and display name
    /// of a mapped Azure DevOps descriptor), or <c>null</c> when the value is not large, has no display value, or the
    /// display value itself exceeds the large-value threshold.
    /// Related feature: docs/features/163-complete-attribute-rendering/specification.md (F2).
    /// </summary>
    /// <param name="value">The raw value.</param>
    /// <param name="providerName">The Terraform provider name.</param>
    /// <param name="resourceType">The Terraform resource type.</param>
    /// <param name="attributeName">The attribute path for formatter matching.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry.</param>
    /// <returns>The display value, or <c>null</c>.</returns>
    internal static string? TryGetCompactDisplayValue(
        string? value,
        string? providerName,
        string? resourceType,
        string? attributeName,
        ValueFormatterRegistry? valueFormatterRegistry)
    {
        if (valueFormatterRegistry is null
            || !IsLargeValue(value, providerName)
            || value!.Contains('\n', StringComparison.Ordinal)
            || value.Contains('\r', StringComparison.Ordinal))
        {
            return null;
        }

        var display = valueFormatterRegistry.TryFormatDisplayValue(
            new ServiceResolutionContext(providerName, resourceType, attributeName, value));
        return display is null || IsLargeValue(display, providerName) ? null : display;
    }

    /// <summary>
    /// Formats one value for the compact table row of a large attribute: a long value shows its short display value,
    /// or <see cref="SeeLargeValuesPlaceholder"/> when it has none; any other value is formatted as usual.
    /// Related feature: docs/features/163-complete-attribute-rendering/specification.md (F2).
    /// </summary>
    /// <param name="attributeName">The attribute path for formatter matching.</param>
    /// <param name="value">The raw value.</param>
    /// <param name="providerName">The Terraform provider name.</param>
    /// <param name="resourceType">The resource type for icon resolution.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry.</param>
    /// <param name="iconProviderRegistry">Optional icon provider registry.</param>
    /// <returns>Formatted value suitable for markdown tables.</returns>
    internal static string FormatCompactTableValue(
        string? attributeName,
        string? value,
        string? providerName,
        string? resourceType,
        ValueFormatterRegistry? valueFormatterRegistry,
        IconProviderRegistry? iconProviderRegistry)
    {
        if (!IsLargeValue(value, providerName))
        {
            return FormatAttributeValueTableWithRegistryResource(
                attributeName, value, providerName, resourceType, valueFormatterRegistry, iconProviderRegistry);
        }

        var display = TryGetCompactDisplayValue(value, providerName, resourceType, attributeName, valueFormatterRegistry);
        return FormatCodeTable(display ?? SeeLargeValuesPlaceholder);
    }

    /// <summary>
    /// Formats attribute values with provider-aware logic (Azure IDs are rendered readably; others as inline code).
    /// Related feature: docs/features/019-azure-resource-id-formatting/specification.md.
    /// </summary>
    /// <param name="value">The raw value.</param>
    /// <param name="providerName">The Terraform provider name.</param>
    /// <returns>Formatted markdown string for table rendering.</returns>
    public static string FormatValue(string? value, string? providerName)
    {
        return FormatValueWithRegistry(value, providerName, null);
    }

    /// <summary>
    /// Formats attribute values using registry-provided formatters before default logic.
    /// </summary>
    /// <param name="value">The raw value.</param>
    /// <param name="providerName">The Terraform provider name.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry.</param>
    /// <returns>Formatted markdown string for table rendering.</returns>
    private static string FormatValueWithRegistry(
        string? value,
        string? providerName,
        ValueFormatterRegistry? valueFormatterRegistry)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        if (valueFormatterRegistry is not null)
        {
            var context = new ServiceResolutionContext(providerName, null, null, value);
            var formatted = valueFormatterRegistry.TryFormatTable(context);
            if (!string.IsNullOrEmpty(formatted))
            {
                return formatted;
            }
        }

        if (IsAzurermProvider(providerName) && AzureScopeParser.IsAzureResourceId(value))
        {
            return AzureScopeParser.ParseScope(value);
        }

        return $"`{EscapeMarkdown(value)}`";
    }

    /// <summary>
    /// Formats Terraform import IDs for the refactoring summary table.
    /// Related feature: docs/features/057-terraform-import-moved-blocks/specification.md.
    /// </summary>
    /// <param name="importId">The raw import ID from the plan.</param>
    /// <returns>A markdown string suitable for rendering inside a table cell.</returns>
    public static string FormatImportIdDetails(string? importId)
    {
        if (string.IsNullOrWhiteSpace(importId))
        {
            return string.Empty;
        }

        if (AzureScopeParser.IsAzureResourceId(importId))
        {
            return AzureScopeParser.ParseScope(importId);
        }

        return $"`{EscapeMarkdown(importId)}`";
    }

    /// <summary>
    /// Determines whether an output value is large enough to render outside the outputs table.
    /// JSON objects/arrays with compact representation exceeding 80 characters are considered large.
    /// Related feature: docs/features/097-terraform-outputs/specification.md.
    /// </summary>
    /// <param name="value">The raw output value (may be JsonElement or string).</param>
    /// <returns>True when the value should be rendered outside the table; otherwise false.</returns>
    public static bool IsLargeOutputValue(object? value)
    {
        if (value is null)
        {
            return false;
        }

        if (value is System.Text.Json.JsonElement jsonElement)
        {
            if (jsonElement.ValueKind is System.Text.Json.JsonValueKind.Object
                or System.Text.Json.JsonValueKind.Array)
            {
                return CompactJson(jsonElement).Length > 80;
            }

            var str = jsonElement.ValueKind == System.Text.Json.JsonValueKind.String
                ? jsonElement.GetString()
                : null;
            if (str is not null && TryCompactJsonString(str, out var compacted))
            {
                return compacted.Length > 80;
            }
        }

        return false;
    }


    /// <summary>
    /// Determines whether the provided Terraform provider name represents the azurerm provider.
    /// </summary>
    /// <param name="providerName">The provider name.</param>
    /// <returns>True when the provider is azurerm; otherwise false.</returns>
    private static bool IsAzurermProvider(string? providerName)
    {
        return !string.IsNullOrWhiteSpace(providerName)
               && providerName.Contains("azurerm", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Serializes a JSON element to a compact (single-line) string without indentation.
    /// Uses a raw writer because the framework's serializer is too large for the native binary (docs/adr-015-size-sensitive-framework-features.md).
    /// </summary>
    /// <param name="element">The JSON element to serialize.</param>
    /// <returns>A compact JSON string.</returns>
    private static string CompactJson(System.Text.Json.JsonElement element)
    {
        using var stream = new System.IO.MemoryStream();
        using var writer = new System.Text.Json.Utf8JsonWriter(stream, new System.Text.Json.JsonWriterOptions { Indented = false });
        element.WriteTo(writer);
        writer.Flush();
        return System.Text.Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>
    /// Attempts to compact a string value that contains a JSON object or array.
    /// Used to prevent newlines in JSON strings (e.g., from jsonencode()) from producing
    /// &lt;br&gt; tags in table cells.
    /// </summary>
    /// <param name="value">The string value to inspect.</param>
    /// <param name="compacted">The compact JSON string when the method returns true.</param>
    /// <returns>True when the value was a JSON object or array and was successfully compacted.</returns>
    private static bool TryCompactJsonString(string value, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? compacted)
    {
        var trimmed = value.TrimStart();
        if (trimmed.Length == 0 || (trimmed[0] != '{' && trimmed[0] != '['))
        {
            compacted = null;
            return false;
        }

        try
        {
            var doc = System.Text.Json.JsonDocument.Parse(trimmed);
            if (doc.RootElement.ValueKind is System.Text.Json.JsonValueKind.Object or System.Text.Json.JsonValueKind.Array)
            {
                compacted = CompactJson(doc.RootElement);
                return true;
            }
        }
        catch (System.Text.Json.JsonException)
        {
            // Not valid JSON — fall through
        }

        compacted = null;
        return false;
    }

}
