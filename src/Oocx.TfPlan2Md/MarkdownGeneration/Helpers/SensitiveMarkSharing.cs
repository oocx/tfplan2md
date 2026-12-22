using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// The shared masking rule for two states of one resource: a value marked sensitive in one state is sensitive in the
/// other state too, wherever it is there.
/// </summary>
/// <remarks>
/// Terraform marks values by position, but the report matches list elements by name or by value. A view that found an
/// element at another index read the wrong mark and showed the value. Sharing the marks once, before anything is built,
/// means no view has to know where the element was in the other state.
/// Related issue: docs/issues/173-markdown-sensitive-leaks/analysis.md.
/// </remarks>
internal static class SensitiveMarkSharing
{
    /// <summary>
    /// Adds the marks of each state to the same values of the other state.
    /// </summary>
    /// <param name="left">One state.</param>
    /// <param name="leftMarks">The marks of <paramref name="left"/>.</param>
    /// <param name="right">The other state.</param>
    /// <param name="rightMarks">The marks of <paramref name="right"/>.</param>
    internal static void Share(JsonElement left, SensitiveMarkNode leftMarks, JsonElement right, SensitiveMarkNode rightMarks)
    {
        var isWholeMarked = leftMarks.IsMarked || rightMarks.IsMarked;
        if (!isWholeMarked && (IsNoValue(left) || IsNoValue(right) || !(leftMarks.HasMarks || rightMarks.HasMarks)))
        {
            return;
        }

        if (!isWholeMarked && left.ValueKind == JsonValueKind.Object && right.ValueKind == JsonValueKind.Object)
        {
            ShareObjects(left, leftMarks, right, rightMarks);
        }
        else if (!isWholeMarked && left.ValueKind == JsonValueKind.Array && right.ValueKind == JsonValueKind.Array)
        {
            ShareLists(left, leftMarks, right, rightMarks);
        }
        else
        {
            // The whole value is marked, or it changed its form, for example from an object to JSON text, so that single
            // marks cannot be mapped.
            MarkWhole(left, leftMarks);
            MarkWhole(right, rightMarks);
        }
    }

    /// <summary>
    /// Shares the marks of two objects by property. A property that one object lacks counts as an empty value, so a mark on
    /// the empty side still hides the value of the other side.
    /// </summary>
    private static void ShareObjects(JsonElement left, SensitiveMarkNode leftMarks, JsonElement right, SensitiveMarkNode rightMarks)
    {
        var names = left.EnumerateObject().Concat(right.EnumerateObject()).Select(property => property.Name);
        foreach (var name in names.Distinct(System.StringComparer.Ordinal))
        {
            _ = left.TryGetProperty(name, out var leftValue);
            _ = right.TryGetProperty(name, out var rightValue);
            Share(leftValue, leftMarks.Property(name), rightValue, rightMarks.Property(name));
        }

        SensitiveAttributeMoves.Share(left, leftMarks, right, rightMarks);
    }

    /// <summary>
    /// Marks a whole value. A list of blocks that has marks of its own keeps them instead: every reader checks a mark on
    /// the whole list in both states, and Azure DevOps ignores that mark for its variables and relies on the single marks
    /// (docs/issues/167-rendering-fixes/analysis.md, D2).
    /// </summary>
    private static void MarkWhole(JsonElement value, SensitiveMarkNode marks)
    {
        var isMarkedBlockList = marks.HasMarks
            && value.ValueKind == JsonValueKind.Array
            && value.EnumerateArray().Any(item => item.ValueKind == JsonValueKind.Object);
        if (!isMarkedBlockList)
        {
            marks.Mark();
        }
    }

    /// <summary>
    /// Shares the marks of two lists of objects or lists.
    /// </summary>
    /// <remarks>
    /// Plain texts and numbers in a list keep the marks of their own state: the Maintainer decided that such an entry is
    /// masked per side (docs/features/148-compact-collection-diffs/specification.md, "Sensitive Values in Collections").
    /// </remarks>
    private static void ShareLists(JsonElement left, SensitiveMarkNode leftMarks, JsonElement right, SensitiveMarkNode rightMarks)
    {
        var leftElements = SensitiveListElement.ReadContainers(left, leftMarks);
        var rightElements = SensitiveListElement.ReadContainers(right, rightMarks);
        var pairs = SensitiveListPairing.Pair(leftElements, rightElements, out var ambiguous);
        foreach (var pair in pairs)
        {
            Share(pair.Left.Value, pair.Left.Marks, pair.Right.Value, pair.Right.Marks);
        }

        ambiguous.ForEach(SensitiveMarkSpreading.Spread);
        SensitiveMovedValues.Share(leftElements, rightElements, pairs);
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
}
