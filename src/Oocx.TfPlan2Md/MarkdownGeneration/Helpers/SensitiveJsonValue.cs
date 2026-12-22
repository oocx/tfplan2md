using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// Reads JSON values for <see cref="SensitiveMarkSharing"/>.
/// Related issue: docs/issues/173-markdown-sensitive-leaks/analysis.md.
/// </summary>
internal static class SensitiveJsonValue
{
    /// <summary>
    /// Reads the properties of an object once, because a lookup in the JSON itself searches all of them.
    /// </summary>
    /// <param name="value">The object.</param>
    /// <returns>The properties by name.</returns>
    internal static Dictionary<string, JsonElement> ReadProperties(JsonElement value)
    {
        var properties = new Dictionary<string, JsonElement>(System.StringComparer.Ordinal);
        foreach (var property in value.EnumerateObject())
        {
            properties[property.Name] = property.Value;
        }

        return properties;
    }

    /// <summary>
    /// Returns whether there is nothing to hide: null, an empty string or an empty list or object.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns><see langword="true"/> when the value is empty.</returns>
    internal static bool IsNoValue(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Null or JsonValueKind.Undefined => true,
        JsonValueKind.String => value.ValueEquals(string.Empty),
        JsonValueKind.Array => value.GetArrayLength() == 0,
        JsonValueKind.Object => !value.EnumerateObject().Any(),
        _ => false
    };

    /// <summary>
    /// Marks a whole value. A list of blocks that has marks of its own keeps them instead: every reader checks a mark on
    /// the whole list in both states, and Azure DevOps ignores that mark for its variables and relies on the single marks
    /// (docs/issues/167-rendering-fixes/analysis.md, D2).
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="marks">The marks of the value.</param>
    internal static void MarkWhole(JsonElement value, SensitiveMarkNode marks)
    {
        var isMarkedBlockList = marks.HasMarks
            && value.ValueKind == JsonValueKind.Array
            && value.EnumerateArray().Any(item => item.ValueKind == JsonValueKind.Object);
        if (!isMarkedBlockList)
        {
            marks.Mark();
        }
    }
}
