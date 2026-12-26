using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.Reporting.Masking;

namespace Oocx.TfPlan2Md.Providers.AzureDevOps.Models;

/// <summary>
/// Extracts build definition header scalars, variables, and JSON primitives from Terraform plan state.
/// </summary>
/// <remarks>
/// Block extraction (triggers, schedules, repositories, jobs) lives in <see cref="BuildDefinitionBlockExtractors"/>
/// to keep file size and class coupling compact.
/// Related feature: docs/features/094-build-definition-tables/specification.md.
/// </remarks>
internal static class BuildDefinitionExtractors
{
    /// <summary>
    /// Variable property names already rendered as dedicated columns or masked secrets.
    /// </summary>
    private static readonly HashSet<string> VariableColumnKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "name", "value", "is_secret", "allow_override", "secret_value"
    };

    /// <summary>
    /// Extracts the build definition name from the provided state JSON.
    /// </summary>
    /// <param name="state">Terraform state object from the plan.</param>
    /// <returns>Name value when present; otherwise null.</returns>
    public static string? ExtractName(object? state)
        => ExtractTopLevelString(state, "name");

    /// <summary>
    /// Extracts the build definition path from the provided state JSON.
    /// </summary>
    /// <param name="state">Terraform state object from the plan.</param>
    /// <returns>Path value when present; otherwise null.</returns>
    public static string? ExtractPath(object? state)
        => ExtractTopLevelString(state, "path");

    /// <summary>
    /// Extracts the agent pool name from the provided state JSON.
    /// </summary>
    /// <param name="state">Terraform state object from the plan.</param>
    /// <returns>Agent pool name when present; otherwise null.</returns>
    public static string? ExtractAgentPoolName(object? state)
        => ExtractTopLevelString(state, "agent_pool_name");

    /// <summary>
    /// Extracts the queue status from the provided state JSON.
    /// </summary>
    /// <param name="state">Terraform state object from the plan.</param>
    /// <returns>Queue status when present; otherwise null.</returns>
    public static string? ExtractQueueStatus(object? state)
        => ExtractTopLevelString(state, "queue_status");

    /// <summary>
    /// Extracts variables from the provided state JSON.
    /// </summary>
    /// <param name="state">Terraform state object containing variable array.</param>
    /// <param name="sensitivity">The same side's sensitivity structure, or <c>null</c> when sensitive values are shown.</param>
    /// <param name="unknown">The <c>after_unknown</c> structure when the state is the one after the change.</param>
    /// <returns>Collection of extracted variable values.</returns>
    public static IReadOnlyList<BuildDefinitionVariableValues> ExtractVariables(object? state, object? sensitivity = null, object? unknown = null)
    {
        if (state is not JsonElement element || element.ValueKind != JsonValueKind.Object)
        {
            return Array.Empty<BuildDefinitionVariableValues>();
        }

        var variables = new List<BuildDefinitionVariableValues>();
        if (element.TryGetProperty("variable", out var varsElement) && varsElement.ValueKind == JsonValueKind.Array)
        {
            var index = -1;
            foreach (var varElement in varsElement.EnumerateArray())
            {
                index++;
                if (varElement.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                var marks = VariableSensitivity.ElementMarks(sensitivity, "variable", index);
                var extras = UncolumnedAttributeHelper.Extract(varElement, VariableColumnKeys);
                variables.Add(new BuildDefinitionVariableValues(
                    GetString(varElement, "name"),
                    GetString(varElement, "value"),
                    GetNullableBool(varElement, "is_secret") ?? false,
                    GetNullableBool(varElement, "allow_override"),
                    extras)
                {
                    SecretValue = GetString(varElement, "secret_value"),
                    MaskedFields = VariableSensitivity.MaskedFields(marks, VariableColumnKeys.Concat(extras.Keys)),
                    UnknownFields = VariableSensitivity.MarkedFields(VariableSensitivity.ElementMarks(unknown, "variable", index), VariableColumnKeys)
                });
            }
        }

        return variables;
    }

    /// <summary>
    /// Extracts an optional top-level string property while preserving empty-vs-null semantics.
    /// </summary>
    /// <param name="state">Terraform state object to inspect.</param>
    /// <param name="propertyName">Top-level property name.</param>
    /// <returns>String value when present; otherwise <c>null</c>.</returns>
    private static string? ExtractTopLevelString(object? state, string propertyName)
    {
        if (state is not JsonElement element || element.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        return element.TryGetProperty(propertyName, out var property) && property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : null;
    }

    /// <summary>
    /// Gets a scalar property as a string from a JSON element.
    /// </summary>
    /// <param name="element">JSON object to read from.</param>
    /// <param name="propertyName">Property name.</param>
    /// <returns>String representation of the property value, or an empty string if absent.</returns>
    internal static string GetString(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var property))
        {
            return string.Empty;
        }

        return property.ValueKind switch
        {
            JsonValueKind.String => property.GetString() ?? string.Empty,
            JsonValueKind.Number => property.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => string.Empty
        };
    }

    /// <summary>
    /// Gets a nullable boolean property from a JSON element.
    /// </summary>
    /// <param name="element">JSON object to read from.</param>
    /// <param name="propertyName">Property name.</param>
    /// <returns>Boolean value when present; otherwise <c>null</c>.</returns>
    internal static bool? GetNullableBool(JsonElement element, string propertyName)
    {
        if (element.TryGetProperty(propertyName, out var property))
        {
            if (property.ValueKind == JsonValueKind.True)
            {
                return true;
            }

            if (property.ValueKind == JsonValueKind.False)
            {
                return false;
            }
        }

        return null;
    }

    /// <summary>
    /// Returns the typed (boolean or number) fields of a masked block element whose value is a sensitive-value token. Typed
    /// readers return <c>null</c> for a token, so the formatters use this set to show the masked placeholder instead of
    /// <c>-</c> (docs/issues/167-rendering-fixes/analysis.md, Maintainer decision 5).
    /// </summary>
    /// <param name="element">A block element read from a masked state.</param>
    /// <param name="prefix">Prefix for the returned field names, such as <c>forks.</c>; empty for direct fields.</param>
    /// <param name="fields">The typed fields to check.</param>
    /// <returns>The masked field names, with <paramref name="prefix"/>.</returns>
    internal static IReadOnlySet<string> MaskedTypedFields(JsonElement element, string prefix, params string[] fields)
    {
        var masked = new HashSet<string>(StringComparer.Ordinal);
        foreach (var field in fields)
        {
            if (element.TryGetProperty(field, out var property)
                && property.ValueKind == JsonValueKind.String
                && SensitiveValueTokens.IsToken(property.GetString()))
            {
                masked.Add(prefix + field);
            }
        }

        return masked;
    }

    /// <summary>
    /// Gets a nullable integer property from a JSON element.
    /// </summary>
    /// <param name="element">JSON object to read from.</param>
    /// <param name="propertyName">Property name.</param>
    /// <returns>Integer value when numeric; otherwise <c>null</c>.</returns>
    internal static int? GetNullableInt(JsonElement element, string propertyName)
    {
        if (element.TryGetProperty(propertyName, out var property) && property.ValueKind == JsonValueKind.Number)
        {
            return property.GetInt32();
        }

        return null;
    }

    /// <summary>
    /// Gets a string array property from a JSON element.
    /// </summary>
    /// <param name="element">JSON object to read from.</param>
    /// <param name="propertyName">Array property name.</param>
    /// <returns>Non-empty string items from the array, or an empty list when absent.</returns>
    internal static IReadOnlyList<string> GetStringArray(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var property) || property.ValueKind != JsonValueKind.Array)
        {
            return Array.Empty<string>();
        }

        var items = new List<string>();
        foreach (var item in property.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String)
            {
                var value = item.GetString();
                if (!string.IsNullOrEmpty(value))
                {
                    items.Add(value);
                }
            }
        }

        return items;
    }
}

/// <summary>
/// Internal record holding extracted variable values from Terraform state.
/// </summary>
internal record BuildDefinitionVariableValues(
    string Name,
    string? Value,
    bool IsSecret,
    bool? AllowOverride,
    IReadOnlyDictionary<string, string>? ExtraAttributes = null)
{
    /// <summary>
    /// Gets the raw <c>secret_value</c>. It is only compared, so the HTML report shows a rotated secret as a changed,
    /// hidden value.
    /// </summary>
    public string? SecretValue { get; init; }

    /// <summary>
    /// Gets the column and extra fields covered by a sensitivity mark of this state; their cells show <c>(sensitive)</c>
    /// (docs/issues/167-rendering-fixes/analysis.md, D2/D3).
    /// </summary>
    public IReadOnlySet<string> MaskedFields { get; init; } = new HashSet<string>();

    /// <summary>
    /// Gets the fields of this instance that are known only after apply. The HTML report shows them when a name occurs more
    /// than once.
    /// </summary>
    public IReadOnlySet<string> UnknownFields { get; init; } = new HashSet<string>();

    /// <summary>
    /// Gets a value indicating whether a per-element sensitivity mark covers the name.
    /// </summary>
    public bool IsNameMasked => MaskedFields.Contains("name");

    /// <summary>
    /// Gets a value indicating whether a per-element sensitivity mark covers the value.
    /// </summary>
    public bool IsValueMasked => MaskedFields.Contains("value");

    /// <summary>
    /// Gets the uncolumned attributes to display, with masked ones replaced by <c>(sensitive)</c>. Comparisons use the
    /// raw <c>ExtraAttributes</c> (code review round 3, major 1).
    /// </summary>
    public IReadOnlyDictionary<string, string>? DisplayExtras => VariableSensitivity.MaskExtras(ExtraAttributes, MaskedFields);
}
