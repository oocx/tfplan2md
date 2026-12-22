using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// The part of <see cref="SensitiveMarkSharing"/> that follows a value from one attribute of an object into another one.
/// Related issue: docs/issues/173-markdown-sensitive-leaks/analysis.md.
/// </summary>
internal static class SensitiveAttributeMoves
{
    /// <summary>
    /// Shares the marks of texts that left one attribute of an object and turned up in another one, for example because a
    /// security rule uses <c>source_address_prefixes</c> instead of <c>source_address_prefix</c>.
    /// </summary>
    /// <param name="left">One object.</param>
    /// <param name="leftMarks">The marks of <paramref name="left"/>.</param>
    /// <param name="right">The other object.</param>
    /// <param name="rightMarks">The marks of <paramref name="right"/>.</param>
    internal static void Share(JsonElement left, SensitiveMarkNode leftMarks, JsonElement right, SensitiveMarkNode rightMarks)
    {
        var leftTexts = CollectTexts(left, leftMarks);
        var rightTexts = CollectTexts(right, rightMarks);
        var leftKeys = leftTexts.Select(leaf => leaf.Key).ToHashSet();
        var rightKeys = rightTexts.Select(leaf => leaf.Key).ToHashSet();
        var arrived = rightTexts.Where(leaf => !leftKeys.Contains(leaf.Key)).ToLookup(leaf => leaf.Key.Value, StringComparer.Ordinal);
        foreach (var same in leftTexts.Where(leaf => !rightKeys.Contains(leaf.Key)).GroupBy(leaf => leaf.Key.Value, StringComparer.Ordinal))
        {
            SensitiveLeaf.MarkAll(same, arrived[same.Key]);
        }
    }

    /// <summary>
    /// Collects the texts that are direct attributes of an object, or entries of a plain list in it.
    /// </summary>
    private static List<SensitiveLeaf> CollectTexts(JsonElement value, SensitiveMarkNode marks)
    {
        var texts = new List<SensitiveLeaf>();
        foreach (var property in value.EnumerateObject())
        {
            var propertyMarks = marks.Property(property.Name);
            if (property.Value.ValueKind == JsonValueKind.Array)
            {
                texts.AddRange(property.Value.EnumerateArray()
                    .Select((item, index) => (item, index))
                    .Where(entry => IsText(entry.item))
                    .Select(entry => ToLeaf(property.Name, entry.item, propertyMarks.Item(entry.index), propertyMarks.IsMarked)));
            }
            else if (IsText(property.Value))
            {
                texts.Add(ToLeaf(property.Name, property.Value, propertyMarks, inherited: false));
            }
        }

        return texts;
    }

    /// <summary>
    /// Creates the entry for one text.
    /// </summary>
    private static SensitiveLeaf ToLeaf(string path, JsonElement value, SensitiveMarkNode marks, bool inherited)
        => new((path, value.GetString()!), marks, inherited || marks.IsMarked);

    /// <summary>
    /// Returns whether a value is a text that is not empty.
    /// </summary>
    private static bool IsText(JsonElement value) => value.ValueKind == JsonValueKind.String && !SensitiveMarkSharing.IsNoValue(value);
}
