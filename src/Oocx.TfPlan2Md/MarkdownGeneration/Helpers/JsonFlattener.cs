using System.Collections.Generic;
using System.Text.Json;
using Oocx.TfPlan2Md.Parsing;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// Flattens JSON objects into key-value dictionaries for attribute processing.
/// </summary>
/// <remarks>
/// Extracted from ReportModelBuilder to reduce class coupling.
/// </remarks>
internal static class JsonFlattener
{
    /// <summary>
    /// Converts a JSON object or element to a flat dictionary keyed by structured <see cref="AttributePath"/> so
    /// nested objects and literal map keys containing delimiters never collide.
    /// </summary>
    /// <param name="obj">The object to flatten (typically a <see cref="JsonElement"/>).</param>
    /// <param name="prefix">Optional prefix path; defaults to <see cref="AttributePath.Empty"/>.</param>
    /// <returns>A flat dictionary keyed by structured attribute path.</returns>
    internal static Dictionary<AttributePath, string?> ConvertToFlatPathDictionary(object? obj, AttributePath? prefix = null)
    {
        Dictionary<AttributePath, string?> result = [];
        if (obj is JsonElement element)
        {
            FlattenJsonElement(element, prefix ?? AttributePath.Empty, result);
        }

        return result;
    }

    /// <summary>
    /// Converts a JSON object or element to a flat dictionary with dotted key paths.
    /// </summary>
    /// <param name="obj">The object to flatten (typically a JsonElement).</param>
    /// <param name="prefix">The key prefix for nested properties.</param>
    /// <returns>A flat dictionary where keys represent JSON paths.</returns>
    public static Dictionary<string, string?> ConvertToFlatDictionary(object? obj, string prefix = "")
    {
        Dictionary<string, string?> result = [];
        if (obj is null)
        {
            return result;
        }

        if (obj is JsonElement element)
        {
            FlattenJsonElement(element, prefix, result);
        }

        return result;
    }

    /// <summary>
    /// Recursively flattens a <see cref="JsonElement"/> into a structured-path dictionary.
    /// </summary>
    private static void FlattenJsonElement(JsonElement element, AttributePath prefix, Dictionary<AttributePath, string?> result)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    FlattenJsonElement(property.Value, prefix.AppendProperty(property.Name), result);
                }

                break;
            case JsonValueKind.Array:
                var index = 0;
                foreach (var item in element.EnumerateArray())
                {
                    FlattenJsonElement(item, prefix.AppendIndex(index), result);
                    index++;
                }

                break;
            case JsonValueKind.String:
                result[prefix] = element.GetString();
                break;
            case JsonValueKind.Number:
                result[prefix] = element.GetRawText();
                break;
            case JsonValueKind.True:
            case JsonValueKind.False:
                result[prefix] = element.GetBoolean().ToString().ToLowerInvariant();
                break;
            case JsonValueKind.Null:
                result[prefix] = null;
                break;
        }
    }

    private static void FlattenJsonElement(JsonElement element, string prefix, Dictionary<string, string?> result)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    var key = string.IsNullOrEmpty(prefix) ? property.Name : $"{prefix}.{property.Name}";
                    FlattenJsonElement(property.Value, key, result);
                }
                break;
            case JsonValueKind.Array:
                var index = 0;
                foreach (var item in element.EnumerateArray())
                {
                    var key = $"{prefix}[{index}]";
                    FlattenJsonElement(item, key, result);
                    index++;
                }
                break;
            case JsonValueKind.String:
                result[prefix] = element.GetString();
                break;
            case JsonValueKind.Number:
                result[prefix] = element.GetRawText();
                break;
            case JsonValueKind.True:
            case JsonValueKind.False:
                result[prefix] = element.GetBoolean().ToString().ToLowerInvariant();
                break;
            case JsonValueKind.Null:
                result[prefix] = null;
                break;
        }
    }

    /// <summary>
    /// Gets a value from a flattened state dictionary, returning <c>null</c> when the key is absent.
    /// </summary>
    /// <param name="state">The flattened state dictionary produced by <see cref="ConvertToFlatDictionary"/>.</param>
    /// <param name="key">The attribute key to look up.</param>
    /// <returns>The stored value when the key is present; otherwise <c>null</c>.</returns>
    public static string? GetValue(Dictionary<string, string?> state, string key)
        => state.TryGetValue(key, out var value) ? value : null;
}
