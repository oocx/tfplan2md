using System.Text.Json;
using Oocx.TfPlan2Md.Reporting.Masking;

namespace Oocx.TfPlan2Md.Reporting.Tables;

/// <summary>
/// Reads the values of a named element from the masked state, and the sensitivity marks beside it.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/architecture.md (§3.4).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Reads JSON of every kind; most of the coupling is System.Text.Json and its enumerators.")]
internal static class ElementState
{
    /// <summary>
    /// Reads the values of an attribute: each element of an array, or a scalar as one value. Objects and arrays inside
    /// an array are written as JSON. Empty strings are left out: providers write them for unset attributes, such as the
    /// singular prefix of an NSG rule that uses the plural list.
    /// </summary>
    /// <param name="element">The element object, or <c>null</c>.</param>
    /// <param name="attribute">The attribute.</param>
    /// <returns>The values; empty when the attribute is absent or null.</returns>
    internal static IReadOnlyList<string> ReadValues(JsonElement? element, string attribute)
    {
        if (element is not { ValueKind: JsonValueKind.Object } obj || !obj.TryGetProperty(attribute, out var value))
        {
            return [];
        }

        if (value.ValueKind == JsonValueKind.Array)
        {
            return value.EnumerateArray().Select(ItemText).Where(text => !string.IsNullOrEmpty(text)).OfType<string>().ToList();
        }

        return ItemText(value) is { Length: > 0 } scalar ? [scalar] : [];
    }

    /// <summary>
    /// Returns the text of one value of an attribute: a scalar as it is, a nested block in a short readable form.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The text, or <c>null</c> for <c>null</c> and undefined values.</returns>
    private static string? ItemText(JsonElement value)
        => value.ValueKind == JsonValueKind.Object ? ObjectText(value) : Scalar(value);

    /// <summary>
    /// Returns a nested block in a short readable form: <c>X-Env = prod</c> for a block of only a name and a value
    /// (HTTP headers, settings), otherwise <c>{ key = value, … }</c> with its non-null attributes in plan order.
    /// </summary>
    /// <param name="block">The block.</param>
    /// <returns>The text.</returns>
    internal static string ObjectText(JsonElement block)
    {
        var properties = block.EnumerateObject().Where(property => property.Value.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined)).ToList();
        if (properties.Count == 2
            && properties.Find(property => property.Name == ElementTableBuilder.NameAttribute) is { Value.ValueKind: JsonValueKind.String } name
            && properties.Find(property => property.Name == "value") is { Name: "value" } pairValue
            && pairValue.Value.ValueKind is not (JsonValueKind.Object or JsonValueKind.Array))
        {
            return $"{name.Value.GetString()} = {Scalar(pairValue.Value)}";
        }

        return "{ " + string.Join(", ", properties.Select(property => $"{property.Name} = {Scalar(property.Value)}")) + " }";
    }

    /// <summary>
    /// Returns the text of a scalar JSON value, or the JSON text of an object or array.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The text, or <c>null</c> for <c>null</c> and undefined values.</returns>
    internal static string? Scalar(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString(),
        JsonValueKind.Number => value.GetRawText(),
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        JsonValueKind.Object or JsonValueKind.Array => value.GetRawText(),
        _ => null,
    };

    /// <summary>
    /// Returns whether a value read from the masked state is masked.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns><c>true</c> for a sensitive-value token or placeholder.</returns>
    internal static bool IsMasked(string value)
        => SensitiveValueTokens.IsToken(value) || string.Equals(value, SensitiveValueTokens.Placeholder, StringComparison.Ordinal);

    /// <summary>
    /// Returns whether a sensitivity tree marks a value sensitive: the value itself, any part of it, or a block that
    /// holds it.
    /// </summary>
    /// <param name="tree">The <c>before_sensitive</c> or <c>after_sensitive</c> tree.</param>
    /// <param name="path">The indexed path of the value, such as <c>network_rule_collection[0].rule[1].description</c>.</param>
    /// <returns><c>true</c> when the value is sensitive.</returns>
    internal static bool IsSensitiveAt(object? tree, string path)
    {
        if (tree is not JsonElement current)
        {
            return false;
        }

        foreach (var step in path.Split(['.', '[', ']'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (current.ValueKind == JsonValueKind.True)
            {
                return true;
            }

            var next = current.ValueKind switch
            {
                JsonValueKind.Object when current.TryGetProperty(step, out var property) => property,
                JsonValueKind.Array when int.TryParse(step, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var index)
                    && index < current.GetArrayLength() => current[index],
                _ => (JsonElement?)null,
            };
            if (next is not { } found)
            {
                return false;
            }

            current = found;
        }

        return ContainsTrue(current);
    }

    /// <summary>
    /// Returns whether a sensitivity subtree marks anything sensitive.
    /// </summary>
    /// <param name="node">The subtree.</param>
    /// <returns><c>true</c> when the subtree holds <c>true</c>.</returns>
    private static bool ContainsTrue(JsonElement node) => node.ValueKind switch
    {
        JsonValueKind.True => true,
        JsonValueKind.Array => node.EnumerateArray().Any(ContainsTrue),
        JsonValueKind.Object => node.EnumerateObject().Any(property => ContainsTrue(property.Value)),
        _ => false,
    };

    /// <summary>
    /// Returns the JSON value at an indexed path such as <c>network_rule_collection[0].rule[1]</c>.
    /// </summary>
    /// <param name="root">The state object.</param>
    /// <param name="path">The path, or <c>null</c>.</param>
    /// <returns>The value, or <c>null</c> when the path does not resolve.</returns>
    internal static JsonElement? Navigate(object? root, string? path)
    {
        if (root is not JsonElement current || string.IsNullOrEmpty(path))
        {
            return null;
        }

        foreach (var segment in path.Split('.'))
        {
            var bracket = segment.IndexOf('[', StringComparison.Ordinal);
            var name = bracket < 0 ? segment : segment[..bracket];
            if (name.Length > 0 && (current.ValueKind != JsonValueKind.Object || !current.TryGetProperty(name, out current)))
            {
                return null;
            }

            if (bracket >= 0 && !TryIndex(segment[bracket..], ref current))
            {
                return null;
            }
        }

        return current;
    }

    /// <summary>
    /// Applies the indexes of a path segment such as <c>[0][1]</c>.
    /// </summary>
    /// <param name="indexes">The indexes.</param>
    /// <param name="current">The value, replaced by the indexed element.</param>
    /// <returns><c>false</c> when an index is not valid.</returns>
    private static bool TryIndex(string indexes, ref JsonElement current)
    {
        foreach (var text in indexes.Split(['[', ']'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (current.ValueKind != JsonValueKind.Array
                || !int.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var index)
                || index >= current.GetArrayLength())
            {
                return false;
            }

            current = current[index];
        }

        return true;
    }
}
