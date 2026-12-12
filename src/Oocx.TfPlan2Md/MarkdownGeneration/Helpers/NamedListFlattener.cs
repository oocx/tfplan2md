using System.Collections.Generic;
using System.Text.Json;
using Oocx.TfPlan2Md.Parsing;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// Flattens one plan side into name-keyed <see cref="AttributePath"/> keys, mirroring <see cref="JsonFlattener"/>, and
/// records each value's structured indexed source path.
/// Related feature: docs/features/158-name-matched-object-lists/design.md (section 2).
/// </summary>
internal static class NamedListFlattener
{
    /// <summary>
    /// Flattens one side using structured <see cref="AttributePath"/> keys so literal keys containing dots or brackets
    /// never collide with nested object paths.
    /// </summary>
    /// <param name="root">The side's root value.</param>
    /// <param name="namedLists">The keyed paths of qualifying lists.</param>
    /// <returns>The flattened values keyed by structured name-keyed path.</returns>
    internal static Dictionary<AttributePath, NamedFlatPathEntry> Flatten(
        JsonElement? root,
        IReadOnlySet<AttributePath> namedLists)
    {
        var result = new Dictionary<AttributePath, NamedFlatPathEntry>();
        if (root is { } element)
        {
            Flatten(element, AttributePath.Empty, AttributePath.Empty, namedLists, result);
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
    private static void Flatten(
        JsonElement element,
        AttributePath keyed,
        AttributePath indexed,
        IReadOnlySet<AttributePath> namedLists,
        Dictionary<AttributePath, NamedFlatPathEntry> result)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    Flatten(
                        property.Value,
                        keyed.AppendProperty(property.Name),
                        indexed.AppendProperty(property.Name),
                        namedLists,
                        result);
                }

                break;
            case JsonValueKind.Array:
                var named = namedLists.Contains(keyed);
                var index = 0;
                foreach (var item in element.EnumerateArray())
                {
                    var childKeyed = named
                        ? keyed.AppendNamedElement(item.GetProperty("name").GetString()!)
                        : keyed.AppendIndex(index);
                    Flatten(item, childKeyed, indexed.AppendIndex(index), namedLists, result);
                    index++;
                }

                break;
            case JsonValueKind.String:
                result[keyed] = new NamedFlatPathEntry(indexed, element.GetString(), JsonValueKind.String);
                break;
            case JsonValueKind.Number:
                result[keyed] = new NamedFlatPathEntry(indexed, element.GetRawText(), JsonValueKind.Number);
                break;
            case JsonValueKind.True:
                result[keyed] = new NamedFlatPathEntry(indexed, "true", JsonValueKind.True);
                break;
            case JsonValueKind.False:
                result[keyed] = new NamedFlatPathEntry(indexed, "false", JsonValueKind.False);
                break;
            case JsonValueKind.Null:
                result[keyed] = new NamedFlatPathEntry(indexed, null, JsonValueKind.Null);
                break;
        }
    }
}
