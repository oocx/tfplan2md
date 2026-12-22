using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Drift;

/// <summary>
/// Defensive JSON access for drift classification: every lookup returns <c>null</c> or <c>false</c> on an unexpected
/// shape instead of throwing, because refreshed state content must never fail a report.
/// Related feature: docs/features/166-drift-noise-reduction/design.md (section 5).
/// </summary>
internal static class DriftJson
{
    /// <summary>
    /// Gets a property of a JSON object.
    /// </summary>
    /// <param name="element">The object, or <c>null</c>.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The property value, or <c>null</c> when absent or when the element is not an object.</returns>
    internal static JsonElement? Property(JsonElement? element, string name)
        => element is { ValueKind: JsonValueKind.Object } value && value.TryGetProperty(name, out var property) ? property : null;

    /// <summary>
    /// Gets a string property of a JSON object.
    /// </summary>
    /// <param name="element">The object, or <c>null</c>.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The string value, or <c>null</c> when missing or not a string.</returns>
    internal static string? StringProperty(JsonElement? element, string name)
        => Property(element, name) is { ValueKind: JsonValueKind.String } property ? property.GetString() : null;

    /// <summary>
    /// Finds the object with the given <c>name</c> in an array property.
    /// </summary>
    /// <param name="parent">The parent object, or <c>null</c>.</param>
    /// <param name="collection">The array property.</param>
    /// <param name="name">The element name.</param>
    /// <returns>The element object, or <c>null</c> when not found.</returns>
    internal static JsonElement? FindNamedElement(JsonElement? parent, string collection, string name)
        => Property(parent, collection) is { ValueKind: JsonValueKind.Array } array
            ? array.EnumerateArray().Cast<JsonElement?>().FirstOrDefault(item => string.Equals(StringProperty(item, "name"), name, StringComparison.Ordinal))
            : null;

    /// <summary>
    /// Returns a value at a flattened path, or the whole top-level property when the path is not a scalar leaf.
    /// </summary>
    /// <param name="values">The resource values.</param>
    /// <param name="path">The flattened attribute path.</param>
    /// <param name="property">The top-level property containing the path.</param>
    /// <returns>The display value, or <c>null</c> when absent.</returns>
    internal static string? ValueAt(JsonElement values, string path, string property)
    {
        if (Parsing.AttributePath.TryParseDisplay(path, out var parsed)
            && JsonFlattener.ConvertToFlatPathDictionary(values).TryGetValue(parsed, out var leaf))
        {
            return leaf;
        }

        if (JsonFlattener.ConvertToFlatDictionary(values).TryGetValue(path, out leaf))
        {
            return leaf;
        }

        return Property(values, property) is { } value ? CollectionValues.Compact(value) : null;
    }

    /// <summary>
    /// Determines whether a <c>sensitive_values</c> map marks anything inside a top-level property.
    /// </summary>
    /// <param name="sensitiveValues">The sensitivity map, or <c>null</c>.</param>
    /// <param name="property">The top-level property.</param>
    /// <returns><c>true</c> when any value inside the property is sensitive.</returns>
    internal static bool IsSensitive(JsonElement? sensitiveValues, string property)
        => sensitiveValues is { ValueKind: JsonValueKind.True }
            || (Property(sensitiveValues, property) is { } marker && ContainsTrue(marker));

    /// <summary>
    /// Determines whether a sensitivity marker tree contains <c>true</c>.
    /// </summary>
    private static bool ContainsTrue(JsonElement marker) => marker.ValueKind switch
    {
        JsonValueKind.True => true,
        JsonValueKind.Object => marker.EnumerateObject().Any(property => ContainsTrue(property.Value)),
        JsonValueKind.Array => marker.EnumerateArray().Any(ContainsTrue),
        _ => false
    };
}
