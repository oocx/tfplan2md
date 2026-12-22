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
        if (!isWholeMarked && (SensitiveJsonValue.IsNoValue(left) || SensitiveJsonValue.IsNoValue(right) || !(leftMarks.HasMarks || rightMarks.HasMarks)))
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
            SensitiveJsonValue.MarkWhole(left, leftMarks);
            SensitiveJsonValue.MarkWhole(right, rightMarks);
        }
    }

    /// <summary>
    /// Shares the marks of two objects by property. A property that one object lacks counts as an empty value, so a mark on
    /// the empty side still hides the value of the other side.
    /// </summary>
    private static void ShareObjects(JsonElement left, SensitiveMarkNode leftMarks, JsonElement right, SensitiveMarkNode rightMarks)
    {
        var leftValues = SensitiveJsonValue.ReadProperties(left);
        var rightValues = SensitiveJsonValue.ReadProperties(right);
        foreach (var name in leftValues.Keys.Union(rightValues.Keys, System.StringComparer.Ordinal))
        {
            Share(leftValues.GetValueOrDefault(name), leftMarks.Property(name), rightValues.GetValueOrDefault(name), rightMarks.Property(name));
        }

        SensitiveAttributeMoves.Share(left, leftMarks, right, rightMarks);
    }

    /// <summary>
    /// Shares the marks of two lists.
    /// </summary>
    /// <remarks>
    /// When both lists have only texts, numbers and flags, the entries keep the marks of their own state: the Maintainer
    /// decided that such an entry is masked per side
    /// (docs/features/148-compact-collection-diffs/specification.md, "Sensitive Values in Collections").
    /// </remarks>
    private static void ShareLists(JsonElement left, SensitiveMarkNode leftMarks, JsonElement right, SensitiveMarkNode rightMarks)
    {
        if (SensitiveListElement.IsPlainList(left) && SensitiveListElement.IsPlainList(right))
        {
            return;
        }

        var leftElements = SensitiveListElement.ReadAll(left, leftMarks);
        var rightElements = SensitiveListElement.ReadAll(right, rightMarks);
        var pairs = SensitiveListPairing.Pair(leftElements, rightElements, out var ambiguous);
        foreach (var pair in pairs)
        {
            Share(pair.Left.Value, pair.Left.Marks, pair.Right.Value, pair.Right.Marks);
        }

        ambiguous.ForEach(SensitiveMarkSpreading.Spread);
        SensitiveMovedValues.Share(leftElements, rightElements, pairs);
    }
}
