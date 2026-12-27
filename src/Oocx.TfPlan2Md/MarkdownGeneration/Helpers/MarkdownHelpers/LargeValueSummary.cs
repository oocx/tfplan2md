using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.MarkdownGeneration;

/// <summary>
/// Helper functions for summarizing large attribute value changes.
/// </summary>
internal static partial class MarkdownHelpers
{
    /// <summary>
    /// Builds the summary string for a set of large attributes.
    /// Related feature: docs/features/006-large-attribute-value-display/specification.md.
    /// </summary>
    /// <param name="attributes">Collection of attribute change objects with name/before/after.</param>
    /// <returns>Summary string like "Large values: policy (3 lines, 2 changed)" or empty when none.</returns>
    public static string LargeAttributesSummary(object? attributes)
    {
        var attrList = ToAttributeList(attributes);
        if (attrList.Count == 0)
        {
            return string.Empty;
        }

        var parts = new List<string>();
        foreach (var attr in attrList)
        {
            var before = attr.Before ?? string.Empty;
            var after = attr.After ?? string.Empty;

            var totalLines = attr.CollectionTotalLines ?? CountTotalLines(before, after);
            var changedLines = attr.CollectionChangedLines ?? CountChangedLines(before, after);

            var totalLabel = totalLines == 1 ? "line" : "lines";
            var changedLabel = changedLines == 1 ? "change" : "changes";
            parts.Add($"{EncodeKeyedPathText(attr.Name)} ({totalLines} {totalLabel}, {changedLines} {changedLabel})");
        }

        return $"Large values: {string.Join(", ", parts)}";
    }

    /// <summary>
    /// Converts raw attribute change objects into strongly typed attribute change info entries.
    /// </summary>
    /// <param name="attributes">Attributes passed from the rendering context.</param>
    /// <returns>List of attribute change information.</returns>
    private static List<AttributeChangeInfo> ToAttributeList(object? attributes)
    {
        var list = new List<AttributeChangeInfo>();

        if (attributes is null)
        {
            return list;
        }

        if (attributes is IEnumerable enumerable && attributes is not string)
        {
            foreach (var item in enumerable)
            {
                if (item is null)
                {
                    continue;
                }

                list.Add(ToAttributeChangeInfo(item));
            }
        }

        return list;
    }

    /// <summary>
    /// Creates a typed attribute change entry from a dynamic object.
    /// </summary>
    /// <param name="item">The raw item to map.</param>
    /// <returns>Attribute change information instance.</returns>
    private static AttributeChangeInfo ToAttributeChangeInfo(object item)
    {
        if (item is AttributeChangeModel attrModel)
        {
            return attrModel.Collection is { } collection
                ? new AttributeChangeInfo(
                    attrModel.Name,
                    attrModel.Before,
                    attrModel.After,
                    Math.Max(collection.Before.Count, collection.After.Count),
                    CountCollectionChanges(collection))
                : new AttributeChangeInfo(attrModel.Name, attrModel.Before, attrModel.After);
        }

        if (item is AttributeChangeInfo info)
        {
            return info;
        }

        if (item is IReadOnlyDictionary<string, object?> readOnlyDictionary)
        {
            return FromDictionary(readOnlyDictionary);
        }

        if (item is IDictionary<string, object?> dictionary)
        {
            return FromDictionary(dictionary);
        }

        return new AttributeChangeInfo(string.Empty, item.ToString(), item.ToString());
    }

    private static AttributeChangeInfo FromDictionary(IReadOnlyDictionary<string, object?> data)
    {
        var name = data.TryGetValue("name", out var n) ? n?.ToString() ?? string.Empty : string.Empty;
        var before = data.TryGetValue("before", out var b) ? b?.ToString() : null;
        var after = data.TryGetValue("after", out var a) ? a?.ToString() : null;

        return new AttributeChangeInfo(name, before, after);
    }

    private static AttributeChangeInfo FromDictionary(IDictionary<string, object?> data)
    {
        var name = data.TryGetValue("name", out var n) ? n?.ToString() ?? string.Empty : string.Empty;
        var before = data.TryGetValue("before", out var b) ? b?.ToString() : null;
        var after = data.TryGetValue("after", out var a) ? a?.ToString() : null;

        return new AttributeChangeInfo(name, before, after);
    }

    /// <summary>
    /// Counts total unique lines across before and after values.
    /// Empty or absent sides contribute zero lines so single-sided create/delete attributes count accurately.
    /// </summary>
    /// <param name="before">The original value.</param>
    /// <param name="after">The updated value.</param>
    /// <returns>Total distinct line count.</returns>
    private static int CountTotalLines(string before, string after)
    {
        var beforeLines = SplitSummaryLines(before);
        var afterLines = SplitSummaryLines(after);
        var set = new HashSet<string>(beforeLines, StringComparer.Ordinal);
        foreach (var line in afterLines)
        {
            set.Add(line);
        }

        return set.Count;
    }

    /// <summary>
    /// Counts the number of changed lines between before and after values using diff tracking.
    /// Empty or absent sides contribute zero lines so single-sided create/delete attributes do not count an artificial blank removal/addition.
    /// </summary>
    /// <param name="before">Original value.</param>
    /// <param name="after">Updated value.</param>
    /// <returns>Number of lines marked as added or removed.</returns>
    private static int CountChangedLines(string before, string after)
    {
        var beforeLines = SplitSummaryLines(before);
        var afterLines = SplitSummaryLines(after);
        var diff = BuildLineDiff(beforeLines, afterLines);
        return diff.Count(d => d.Kind != DiffKind.Unchanged);
    }

    /// <summary>
    /// Splits a non-empty value into lines for summary statistics, returning an empty array for empty values.
    /// </summary>
    /// <param name="value">Raw attribute value.</param>
    /// <returns>Line array, or empty array when <paramref name="value"/> is empty.</returns>
    private static string[] SplitSummaryLines(string value)
        => string.IsNullOrEmpty(value) ? [] : SplitLines(value);

    /// <summary>
    /// Counts removed, added and unknown occurrences of a collection, plus one when the order changed and one when
    /// the after side is unknown as a whole (Terraform never marks a before value unknown). An unknown value is always a
    /// change (docs/features/148-compact-collection-diffs/specification.md), so it never reads as 0 changes.
    /// </summary>
    /// <param name="collection">The collection diff.</param>
    /// <returns>The number of changes shown in the large-value summary.</returns>
    private static int CountCollectionChanges(CollectionChangeModel collection)
    {
        var occurrences = collection.Before.Concat(collection.After)
            .Count(element => element.Status is CollectionElementStatus.Removed
                or CollectionElementStatus.Added
                or CollectionElementStatus.Unknown);
        var wholeUnknown = collection.AfterState == CollectionState.Unknown ? 1 : 0;
        return occurrences + wholeUnknown + (collection.OrderChanged ? 1 : 0);
    }
}
