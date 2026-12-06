using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Drift;

/// <summary>
/// Compares raw JSON values of an inline collection element and its managed child. The comparison is lenient where
/// Terraform representations legitimately differ: <c>null</c>, <c>""</c>, <c>[]</c> and <c>{}</c> are equal, arrays of
/// primitives compare as multisets (Terraform sets carry no order) and numbers compare by value.
/// Related feature: docs/features/166-drift-noise-reduction/design.md (section 5, Value comparison).
/// </summary>
internal static class DriftValueComparer
{
    /// <summary>
    /// Determines whether a value counts as not present.
    /// </summary>
    /// <param name="value">The value, or <c>null</c> when absent.</param>
    /// <returns><c>true</c> for an absent value, <c>null</c>, <c>""</c>, <c>[]</c> or <c>{}</c>.</returns>
    internal static bool IsEmpty(JsonElement? value) => value is not { } element || element.ValueKind switch
    {
        JsonValueKind.Undefined or JsonValueKind.Null => true,
        JsonValueKind.String => element.GetString()!.Length == 0,
        JsonValueKind.Array => element.GetArrayLength() == 0,
        JsonValueKind.Object => !element.EnumerateObject().Any(),
        _ => false
    };

    /// <summary>
    /// Determines whether two values are equal under the lenient rules.
    /// </summary>
    /// <param name="left">The first value, or <c>null</c> when absent.</param>
    /// <param name="right">The second value, or <c>null</c> when absent.</param>
    /// <returns><c>true</c> when the values are equal.</returns>
    internal static bool AreEqual(JsonElement? left, JsonElement? right)
    {
        var leftEmpty = IsEmpty(left);
        var rightEmpty = IsEmpty(right);
        if (leftEmpty || rightEmpty)
        {
            return leftEmpty && rightEmpty;
        }

        var a = left!.Value;
        var b = right!.Value;
        return (a.ValueKind, b.ValueKind) switch
        {
            (JsonValueKind.Array, JsonValueKind.Array) => ArraysEqual(a, b),
            (JsonValueKind.Object, JsonValueKind.Object) => ObjectsEqual(a, b),
            _ => IsPrimitive(a) && IsPrimitive(b) && string.Equals(PrimitiveKey(a), PrimitiveKey(b), StringComparison.Ordinal)
        };
    }

    /// <summary>
    /// Compares arrays: as multisets when both hold only primitives, otherwise element by element.
    /// </summary>
    private static bool ArraysEqual(JsonElement a, JsonElement b)
    {
        var left = a.EnumerateArray().ToList();
        var right = b.EnumerateArray().ToList();
        if (left.Count != right.Count)
        {
            return false;
        }

        if (left.TrueForAll(IsPrimitive) && right.TrueForAll(IsPrimitive))
        {
            return left.Select(PrimitiveKey).Order(StringComparer.Ordinal)
                .SequenceEqual(right.Select(PrimitiveKey).Order(StringComparer.Ordinal), StringComparer.Ordinal);
        }

        return left.Zip(right).All(pair => AreEqual(pair.First, pair.Second));
    }

    /// <summary>
    /// Compares objects property by property; a property missing on one side counts as empty.
    /// </summary>
    private static bool ObjectsEqual(JsonElement a, JsonElement b)
    {
        var names = a.EnumerateObject().Select(property => property.Name)
            .Union(b.EnumerateObject().Select(property => property.Name), StringComparer.Ordinal);
        return names.All(name => AreEqual(Property(a, name), Property(b, name)));
    }

    /// <summary>
    /// Gets a property value, or <c>null</c> when absent.
    /// </summary>
    private static JsonElement? Property(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) ? value : null;

    /// <summary>
    /// Determines whether a value is a string, number or boolean.
    /// </summary>
    private static bool IsPrimitive(JsonElement element)
        => element.ValueKind is JsonValueKind.String or JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False;

    /// <summary>
    /// Builds a comparison key that keeps kinds apart and compares numbers by value.
    /// </summary>
    private static string PrimitiveKey(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.String => "s:" + element.GetString(),
        JsonValueKind.Number => "n:" + (element.TryGetDecimal(out var number)
            ? number.ToString("G29", System.Globalization.CultureInfo.InvariantCulture)
            : element.GetRawText()),
        JsonValueKind.True => "b:true",
        JsonValueKind.False => "b:false",
        _ => "x:" + element.GetRawText()
    };
}
