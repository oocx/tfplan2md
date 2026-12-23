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
        var rightMoved = CollectMoved(rightElements, pairs.ToLookup(pair => pair.Right, pair => pair.Left));
        var leftMoved = CollectMoved(leftElements, pairs.ToLookup(pair => pair.Left, pair => pair.Right));
        HideCopies(leftElements, rightMoved);
        HideCopies(rightElements, leftMoved);
        var rightLeaves = rightMoved.ToLookup(leaf => leaf.Key);
        foreach (var same in leftMoved.GroupBy(leaf => leaf.Key))
        {
            SensitiveLeaf.MarkAll(same, rightLeaves[same.Key]);
        }

        var matched = pairs.SelectMany(pair => new[] { pair.Left, pair.Right }).ToHashSet();
        ShareTextsOfUnmatched(leftElements.Where(element => !matched.Contains(element)), rightElements.Where(element => !matched.Contains(element)));
    }

    /// <summary>
    /// Hides a text that is only in one state of an element when the same attribute of any element had it as a secret in the
    /// other state: the secret can stay where it was while another element gets a copy of it.
    /// </summary>
    private static void HideCopies(List<SensitiveListElement> elements, List<SensitiveLeaf> moved)
    {
        var secrets = CollectTexts(elements).Where(leaf => leaf.IsSensitive).Select(leaf => leaf.Key).ToHashSet();
        foreach (var copy in moved.Where(leaf => secrets.Contains(leaf.Key)))
        {
            copy.Marks.Mark();
        }
    }

    /// <summary>
    /// Shares the marks of texts between elements without a counterpart, whatever attribute they are in: an element can be
    /// renamed together with its attribute.
    /// </summary>
    private static void ShareTextsOfUnmatched(IEnumerable<SensitiveListElement> left, IEnumerable<SensitiveListElement> right)
    {
        var arrived = CollectTexts(right).ToLookup(leaf => leaf.Key.Value);
        foreach (var same in CollectTexts(left).GroupBy(leaf => leaf.Key.Value))
        {
            SensitiveLeaf.MarkAll(same, arrived[same.Key]);
        }
    }

    /// <summary>
    /// Collects the texts of elements. Numbers are left out, because equal numbers are often not the same value.
    /// </summary>
    private static List<SensitiveLeaf> CollectTexts(IEnumerable<SensitiveListElement> elements)
    {
        var leaves = new List<SensitiveLeaf>();
        foreach (var element in elements)
        {
            CollectLeaves(element.Value, element.Marks, string.Empty, inherited: false, leaves, withFlags: false);
        }

        return leaves.FindAll(leaf => leaf.Key.Value.StartsWith('"'));
    }

    /// <summary>
    /// Returns the values of a list that the matching element in the other state does not have in the same attribute.
    /// </summary>
    private static List<SensitiveLeaf> CollectMoved(List<SensitiveListElement> elements, ILookup<SensitiveListElement, SensitiveListElement> counterparts)
    {
        var moved = new List<SensitiveLeaf>();
        foreach (var element in elements)
        {
            var leaves = new List<SensitiveLeaf>();
            var isUnmatched = !counterparts.Contains(element);
            CollectLeaves(element.Value, element.Marks, string.Empty, inherited: false, leaves, isUnmatched);
            var stayed = new List<SensitiveLeaf>();
            foreach (var counterpart in counterparts[element].Distinct())
            {
                CollectLeaves(counterpart.Value, counterpart.Marks, string.Empty, inherited: false, stayed, withFlags: false);
            }

            var stayedKeys = stayed.Select(leaf => leaf.Key).ToHashSet();
            moved.AddRange(leaves.Where(leaf => !stayedKeys.Contains(leaf.Key)));
        }

        return moved;
    }

    /// <summary>
    /// Collects the texts and numbers of a value. Flags are only collected for an element without a counterpart, which can be
    /// a renamed one: in matched elements they say nothing about where a value went.
    /// </summary>
    private static void CollectLeaves(JsonElement value, SensitiveMarkNode marks, string path, bool inherited, List<SensitiveLeaf> leaves, bool withFlags)
    {
        var isSensitive = inherited || marks.IsMarked;
        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in value.EnumerateObject())
                {
                    CollectLeaves(property.Value, marks.Property(property.Name), $"{path}.{property.Name}", isSensitive, leaves, withFlags);
                }

                break;
            case JsonValueKind.Array when !SensitiveListElement.IsPlainList(value):
                var index = 0;
                foreach (var item in value.EnumerateArray())
                {
                    CollectLeaves(item, marks.Item(index++), $"{path}[]", isSensitive, leaves, withFlags);
                }

                break;
            case JsonValueKind.True or JsonValueKind.False when withFlags:
            case JsonValueKind.String or JsonValueKind.Number when !SensitiveJsonValue.IsNoValue(value):
                leaves.Add(new SensitiveLeaf((path, CollectionValues.Compact(value)), marks, isSensitive));
                break;
        }
    }
}
