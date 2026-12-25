using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using static Oocx.TfPlan2Md.MarkdownGeneration.MarkdownHelpers;

namespace Oocx.TfPlan2Md.Providers.AzureDevOps.Models;

/// <summary>
/// Extracts variable data from Terraform JSON state for Azure DevOps variable groups.
/// </summary>
/// <remarks>
/// Extracted from VariableGroupViewModelFactory to improve maintainability.
/// Related feature: docs/features/039-azdo-variable-group-template/specification.md.
/// </remarks>
internal static class VariableGroupExtractors
{
    /// <summary>
    /// Variable property names rendered in dedicated table columns.
    /// </summary>
    private static readonly HashSet<string> VariableColumnKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "name",
        "value",
        "enabled",
        "content_type",
        "expires",
        "is_secret",
        "secret_value"
    };

    /// <summary>
    /// Key Vault block property names rendered in dedicated table columns.
    /// </summary>
    private static readonly HashSet<string> KeyVaultColumnKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "name",
        "service_endpoint_id",
        "search_depth"
    };

    /// <summary>
    /// Extracts the variable group name from the provided state JSON.
    /// </summary>
    /// <param name="state">Terraform state object from the plan.</param>
    /// <returns>Name value when present; otherwise null.</returns>
    public static string? ExtractName(object? state)
    {
        if (state is not JsonElement element || element.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        return element.TryGetProperty("name", out var nameProperty) && nameProperty.ValueKind == JsonValueKind.String
            ? nameProperty.GetString()
            : null;
    }

    /// <summary>
    /// Extracts the variable group description from the provided state JSON.
    /// </summary>
    /// <param name="state">Terraform state object from the plan.</param>
    /// <returns>Description value when present; otherwise null.</returns>
    public static string? ExtractDescription(object? state)
    {
        if (state is not JsonElement element || element.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        return element.TryGetProperty("description", out var descProperty) && descProperty.ValueKind == JsonValueKind.String
            ? descProperty.GetString()
            : null;
    }

    /// <summary>
    /// Extracts and merges variables from both variable and secret_variable arrays.
    /// </summary>
    /// <param name="state">Terraform state object containing variable arrays.</param>
    /// <param name="sensitivity">The same side's sensitivity structure, or <c>null</c> when sensitive values are shown.</param>
    /// <param name="unknown">The <c>after_unknown</c> structure when the state is the one after the change.</param>
    /// <returns>Collection of extracted variable values.</returns>
    public static IReadOnlyList<VariableValues> ExtractVariables(object? state, object? sensitivity = null, object? unknown = null)
    {
        if (state is not JsonElement element || element.ValueKind != JsonValueKind.Object)
        {
            return Array.Empty<VariableValues>();
        }

        var variables = new List<VariableValues>();
        ExtractVariablesFromArray(element, "variable", isSecret: false, sensitivity, unknown, variables);
        ExtractVariablesFromArray(element, "secret_variable", isSecret: true, sensitivity, unknown, variables);

        return variables;
    }

    /// <summary>
    /// Extracts Key Vault blocks from the provided state JSON, preserving any uncolumned attributes.
    /// </summary>
    /// <param name="state">Terraform state object from the plan.</param>
    /// <returns>Collection of Key Vault block ViewModels.</returns>
    public static IReadOnlyList<KeyVaultRowViewModel> ExtractKeyVaultBlocks(object? state)
    {
        if (state is not JsonElement element || element.ValueKind != JsonValueKind.Object)
        {
            return Array.Empty<KeyVaultRowViewModel>();
        }

        if (!element.TryGetProperty("key_vault", out var kvElement) || kvElement.ValueKind != JsonValueKind.Array)
        {
            return Array.Empty<KeyVaultRowViewModel>();
        }

        var blocks = new List<KeyVaultRowViewModel>();
        foreach (var blockElement in kvElement.EnumerateArray())
        {
            if (blockElement.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var name = GetString(blockElement, "name");
            var serviceEndpointId = GetString(blockElement, "service_endpoint_id");
            var searchDepth = GetString(blockElement, "search_depth");
            var baseSearchDepth = FormatAttributeValueTable("search_depth", searchDepth, null);
            var extras = UncolumnedAttributeHelper.Extract(blockElement, KeyVaultColumnKeys);

            blocks.Add(new KeyVaultRowViewModel
            {
                Name = FormatAttributeValueTable("name", name, null),
                ServiceEndpointId = FormatAttributeValueTable("service_endpoint_id", serviceEndpointId, null),
                SearchDepth = UncolumnedAttributeHelper.AppendSingle(baseSearchDepth, extras, wrapPlainBaseWithBackticks: false)
            });
        }

        return blocks;
    }

    /// <summary>
    /// Extracts variable entries from a named JSON array property on the variable group state.
    /// </summary>
    /// <param name="root">Variable group JSON object.</param>
    /// <param name="propertyName">Either <c>variable</c> or <c>secret_variable</c>.</param>
    /// <param name="isSecret">Whether items in this array are secret variables.</param>
    /// <param name="sensitivity">The same side's sensitivity structure, or <c>null</c> when sensitive values are shown.</param>
    /// <param name="unknown">The <c>after_unknown</c> structure when the state is the one after the change.</param>
    /// <param name="target">Output list receiving extracted variables.</param>
    private static void ExtractVariablesFromArray(
        JsonElement root,
        string propertyName,
        bool isSecret,
        object? sensitivity,
        object? unknown,
        List<VariableValues> target)
    {
        if (!root.TryGetProperty(propertyName, out var varsElement) || varsElement.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        var index = -1;
        foreach (var varElement in varsElement.EnumerateArray())
        {
            index++;
            if (varElement.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var marks = VariableSensitivity.ElementMarks(sensitivity, propertyName, index);
            var name = GetString(varElement, "name");
            var value = GetString(varElement, "value");
            var enabled = GetNullableBool(varElement, "enabled");
            var contentType = GetString(varElement, "content_type");
            var expires = GetString(varElement, "expires");
            var extras = UncolumnedAttributeHelper.Extract(varElement, VariableColumnKeys);

            // is_secret on a "variable" element masks the value like the secret_variable list; secret_value is never
            // displayed, only compared (docs/issues/167-rendering-fixes/analysis.md, D1).
            target.Add(new VariableValues(name, value, enabled, contentType, expires, isSecret || GetNullableBool(varElement, "is_secret") == true, extras)
            {
                ListName = propertyName,
                SecretValue = GetString(varElement, "secret_value"),
                MaskedFields = VariableSensitivity.MaskedFields(marks, VariableColumnKeys.Concat(extras.Keys)),
                UnknownFields = VariableSensitivity.MarkedFields(VariableSensitivity.ElementMarks(unknown, propertyName, index), VariableColumnKeys)
            });
        }
    }

    /// <summary>
    /// Gets a scalar property as a string from a JSON element.
    /// </summary>
    /// <param name="element">The JSON element.</param>
    /// <param name="propertyName">The property name.</param>
    /// <returns>The string value or empty string.</returns>
    private static string GetString(JsonElement element, string propertyName)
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
    /// <param name="element">The JSON element.</param>
    /// <param name="propertyName">The property name.</param>
    /// <returns>The boolean value or null.</returns>
    private static bool? GetNullableBool(JsonElement element, string propertyName)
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
}
