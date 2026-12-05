using System;
using System.Collections.Generic;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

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
    /// <returns>Collection of extracted variable values.</returns>
    public static IReadOnlyList<BuildDefinitionVariableValues> ExtractVariables(object? state)
    {
        if (state is not JsonElement element || element.ValueKind != JsonValueKind.Object)
        {
            return Array.Empty<BuildDefinitionVariableValues>();
        }

        var variables = new List<BuildDefinitionVariableValues>();
        if (element.TryGetProperty("variable", out var varsElement) && varsElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var varElement in varsElement.EnumerateArray())
            {
                if (varElement.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                variables.Add(new BuildDefinitionVariableValues(
                    GetString(varElement, "name"),
                    GetString(varElement, "value"),
                    GetNullableBool(varElement, "is_secret") ?? false,
                    GetNullableBool(varElement, "allow_override"),
                    UncolumnedAttributeHelper.Extract(varElement, VariableColumnKeys)));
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
    IReadOnlyDictionary<string, string>? ExtraAttributes = null);
