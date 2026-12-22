using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// The part of <see cref="SensitiveMarkSharing"/> that follows a value from one list element into another one.
/// Related issue: docs/issues/173-markdown-sensitive-leaks/analysis.md.
/// </summary>
internal static class SensitiveMovedValues
{
    /// <summary>
    /// Shares the marks of values that left one element and turned up in the same attribute of another one, for example
    /// because the element was renamed. Values that stayed where they were are not considered, so an equal value that was
    /// always public in another element stays visible.
    /// </summary>
    /// <param name="leftElements">The elements of one list.</param>
    /// <param name="rightElements">The elements of the other list.</param>
    /// <param name="pairs">The elements that belong together.</param>
    internal static void Share(
        List<SensitiveListElement> leftElements,
        List<SensitiveListElement> rightElements,
        List<(SensitiveListElement Left, SensitiveListElement Right)> pairs)
    {
        var rightLeaves = CollectMoved(rightElements, pairs.ToLookup(pair => pair.Right, pair => pair.Left)).ToLookup(leaf => leaf.Key);
        foreach (var same in CollectMoved(leftElements, pairs.ToLookup(pair => pair.Left, pair => pair.Right)).GroupBy(leaf => leaf.Key))
        {
            var leaves = same.Concat(rightLeaves[same.Key]).ToList();
            if (rightLeaves.Contains(same.Key) && leaves.Exists(leaf => leaf.IsSensitive))
            {
                leaves.ForEach(leaf => leaf.Marks.Mark());
            }
        }
    }

    /// <summary>
    /// Returns the values of a list that the matching element in the other state does not have in the same attribute.
    /// </summary>
    private static List<Leaf> CollectMoved(List<SensitiveListElement> elements, ILookup<SensitiveListElement, SensitiveListElement> counterparts)
    {
        var moved = new List<Leaf>();
        foreach (var element in elements)
        {
            var leaves = new List<Leaf>();
            CollectLeaves(element.Value, element.Marks, string.Empty, inherited: false, leaves);
            var stayed = new List<Leaf>();
            foreach (var counterpart in counterparts[element].Distinct())
            {
                CollectLeaves(counterpart.Value, counterpart.Marks, string.Empty, inherited: false, stayed);
            }

            var stayedKeys = stayed.Select(leaf => leaf.Key).ToHashSet();
            moved.AddRange(leaves.Where(leaf => !stayedKeys.Contains(leaf.Key)));
        }

        return moved;
    }

    /// <summary>
    /// Collects the strings and numbers of a value. Booleans are left out: they say nothing about where a value went.
    /// </summary>
    private static void CollectLeaves(JsonElement value, SensitiveMarkNode marks, string path, bool inherited, List<Leaf> leaves)
    {
        var isSensitive = inherited || marks.IsMarked;
        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in value.EnumerateObject())
                {
                    CollectLeaves(property.Value, marks.Property(property.Name), $"{path}.{property.Name}", isSensitive, leaves);
                }

                break;
            case JsonValueKind.Array:
                var index = 0;
                foreach (var item in value.EnumerateArray())
                {
                    // Plain entries keep the marks of their own state, see SensitiveMarkSharing.
                    var itemMarks = marks.Item(index++);
                    if (item.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
                    {
                        CollectLeaves(item, itemMarks, $"{path}[]", isSensitive, leaves);
                    }
                }

                break;
            case JsonValueKind.String or JsonValueKind.Number when !SensitiveMarkSharing.IsNoValue(value):
                leaves.Add(new Leaf((path, CollectionValues.Compact(value)), marks, isSensitive));
                break;
        }
    }

    /// <summary>
    /// One string or number in a list element.
    /// </summary>
    /// <param name="Key">The attribute path without indices, and the value.</param>
    /// <param name="Marks">The marks of the value.</param>
    /// <param name="IsSensitive">Whether the value or anything around it is marked.</param>
    private sealed record Leaf((string Path, string Value) Key, SensitiveMarkNode Marks, bool IsSensitive);
}
