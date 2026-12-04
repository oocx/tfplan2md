using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using Oocx.TfPlan2Md.Parsing;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// Flattens one plan side into name-keyed paths, mirroring <see cref="JsonFlattener"/>, and records each value's
/// indexed source path.
/// Related feature: docs/features/158-name-matched-object-lists/design.md (section 2).
/// </summary>
internal static class NamedListFlattener
{
    /// <summary>
    /// Flattens one side.
    /// </summary>
    /// <param name="root">The side's root value.</param>
    /// <param name="namedLists">The keyed paths of qualifying lists.</param>
    /// <returns>The flattened values keyed by name-keyed path.</returns>
    internal static Dictionary<string, NamedFlatEntry> Flatten(JsonElement? root, IReadOnlySet<string> namedLists)
    {
        var result = new Dictionary<string, NamedFlatEntry>(System.StringComparer.Ordinal);
        if (root is { } element)
        {
            Flatten(element, string.Empty, string.Empty, namedLists, result);
        }

        return result;
    }

    /// <summary>
    /// Recursively flattens <paramref name="element"/>, recording name-keyed paths and indexed source paths.
    /// </summary>
    /// <param name="element">The current JSON element.</param>
    /// <param name="keyed">The current name-keyed path.</param>
    /// <param name="indexed">The current indexed source path.</param>
    /// <param name="namedLists">The keyed paths of qualifying lists.</param>
    /// <param name="result">Destination dictionary of flattened entries.</param>
    private static void Flatten(JsonElement element, string keyed, string indexed, IReadOnlySet<string> namedLists, Dictionary<string, NamedFlatEntry> result)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    Flatten(property.Value, Join(keyed, property.Name), Join(indexed, property.Name), namedLists, result);
                }

                break;
            case JsonValueKind.Array:
                var named = namedLists.Contains(keyed);
                var index = 0;
                foreach (var item in element.EnumerateArray())
                {
                    var suffix = string.Create(CultureInfo.InvariantCulture, $"[{index}]");
                    var childKeyed = named ? keyed + TerraformKeyPath.FormatKey(item.GetProperty("name").GetString()!) : keyed + suffix;
                    Flatten(item, childKeyed, indexed + suffix, namedLists, result);
                    index++;
                }

                break;
            case JsonValueKind.String:
                result[keyed] = new NamedFlatEntry(indexed, element.GetString());
                break;
            case JsonValueKind.Number:
                result[keyed] = new NamedFlatEntry(indexed, element.GetRawText());
                break;
            case JsonValueKind.True:
            case JsonValueKind.False:
                result[keyed] = new NamedFlatEntry(indexed, element.GetBoolean() ? "true" : "false");
                break;
            case JsonValueKind.Null:
                result[keyed] = new NamedFlatEntry(indexed, null);
                break;
        }
    }

    /// <summary>
    /// Joins a parent path prefix with a child property name.
    /// </summary>
    /// <param name="prefix">The parent path, or empty at root.</param>
    /// <param name="name">The child property name.</param>
    /// <returns>The joined path.</returns>
    private static string Join(string prefix, string name) => prefix.Length == 0 ? name : $"{prefix}.{name}";
}
