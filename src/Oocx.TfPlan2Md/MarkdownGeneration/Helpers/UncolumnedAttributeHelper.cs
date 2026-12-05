using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// Shared helper for extracting and formatting non-null uncolumned rule or child attributes in trailing table cells.
/// Related feature: docs/features/163-complete-attribute-rendering/specification.md.
/// </summary>
internal static class UncolumnedAttributeHelper
{
    /// <summary>
    /// Internal tfplan2md metadata property ignored when collecting uncolumned attributes.
    /// </summary>
    private const string MetadataPropertyName = "_tfplan2md_metadata";

    /// <summary>
    /// Extracts non-null, non-empty JSON properties outside the specified excluded key set.
    /// </summary>
    /// <param name="element">The JSON object representing a rule or child item.</param>
    /// <param name="excludedKeys">Property names already displayed in dedicated columns or skipped as foreign keys.</param>
    /// <returns>Dictionary mapping attribute names to compact display strings.</returns>
    internal static IReadOnlyDictionary<string, string> Extract(JsonElement element, IReadOnlySet<string> excludedKeys)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        if (element.ValueKind != JsonValueKind.Object)
        {
            return result;
        }

        foreach (var property in element.EnumerateObject())
        {
            if (string.Equals(property.Name, MetadataPropertyName, StringComparison.OrdinalIgnoreCase)
                || excludedKeys.Contains(property.Name))
            {
                continue;
            }

            if (TryFormatCompactValue(property.Value, out var compact))
            {
                result[property.Name] = compact;
            }
        }

        return result;
    }

    /// <summary>
    /// Appends uncolumned attributes to a single-state cell using balanced inline code spans.
    /// Returns <paramref name="baseCell"/> unchanged when <paramref name="extras"/> is empty.
    /// </summary>
    /// <param name="baseCell">The existing base cell value (either plain or formatted).</param>
    /// <param name="extras">Uncolumned attributes extracted from the item JSON.</param>
    /// <param name="wrapPlainBaseWithBackticks">
    /// True when <paramref name="baseCell"/> may be unbackticked plain text (e.g., from child extractors)
    /// so combining lines with <c>&lt;br&gt;</c> preserves balanced inline code spans.
    /// </param>
    /// <returns>The combined cell value.</returns>
    internal static string AppendSingle(
        string baseCell,
        IReadOnlyDictionary<string, string> extras,
        bool wrapPlainBaseWithBackticks)
    {
        if (extras.Count == 0)
        {
            return baseCell;
        }

        var lines = new List<string>(extras.Count + 1);
        if (!string.IsNullOrEmpty(baseCell) && !string.Equals(baseCell, "-", StringComparison.Ordinal))
        {
            var shouldWrap = wrapPlainBaseWithBackticks && !baseCell.Contains('`', StringComparison.Ordinal);
            lines.Add(shouldWrap
                ? MarkdownHelpers.FormatCodeTable(baseCell)
                : baseCell);
        }

        var keys = new List<string>(extras.Keys);
        keys.Sort(StringComparer.Ordinal);
        foreach (var key in keys)
        {
            lines.Add(MarkdownHelpers.FormatCodeTable($"{key}: {extras[key]}"));
        }

        return string.Join("<br>", lines);
    }

    /// <summary>
    /// Appends before/after diffs and unchanged entries for uncolumned attributes to a diff cell.
    /// Returns <paramref name="baseDiffCell"/> unchanged when both sides have no extra attributes.
    /// </summary>
    /// <param name="baseDiffCell">The base diff cell computed for the column.</param>
    /// <param name="beforeExtras">Uncolumned attributes extracted from the before JSON.</param>
    /// <param name="afterExtras">Uncolumned attributes extracted from the after JSON.</param>
    /// <param name="format">Diff format (<see cref="LargeValueFormat"/>).</param>
    /// <returns>The combined diff cell value.</returns>
    internal static string AppendDiff(
        string baseDiffCell,
        IReadOnlyDictionary<string, string> beforeExtras,
        IReadOnlyDictionary<string, string> afterExtras,
        LargeValueFormat format)
    {
        if (beforeExtras.Count == 0 && afterExtras.Count == 0)
        {
            return baseDiffCell;
        }

        var allKeys = CollectSortedUnionKeys(beforeExtras, afterExtras);
        var unchangedLines = new List<string>();
        var beforeChangedLines = new List<string>();
        var afterChangedLines = new List<string>();

        foreach (var key in allKeys)
        {
            var hasBefore = beforeExtras.TryGetValue(key, out var beforeValue);
            var hasAfter = afterExtras.TryGetValue(key, out var afterValue);

            if (hasBefore && hasAfter && string.Equals(beforeValue, afterValue, StringComparison.Ordinal))
            {
                unchangedLines.Add(MarkdownHelpers.FormatCodeTable($"{key}: {afterValue}"));
                continue;
            }

            if (hasBefore)
            {
                beforeChangedLines.Add($"{key}: {beforeValue}");
            }

            if (hasAfter)
            {
                afterChangedLines.Add($"{key}: {afterValue}");
            }
        }

        var parts = new List<string>();
        if (!string.IsNullOrEmpty(baseDiffCell) && !string.Equals(baseDiffCell, "-", StringComparison.Ordinal))
        {
            parts.Add(baseDiffCell);
        }

        parts.AddRange(unchangedLines);

        if (beforeChangedLines.Count > 0 || afterChangedLines.Count > 0)
        {
            parts.Add(MarkdownHelpers.FormatItemListDiff(beforeChangedLines, afterChangedLines, format));
        }

        return string.Join("<br>", parts);
    }

    /// <summary>
    /// Compares two extra-attribute dictionaries for exact ordinal equality.
    /// </summary>
    /// <param name="before">The before extra-attribute dictionary.</param>
    /// <param name="after">The after extra-attribute dictionary.</param>
    /// <returns><c>true</c> when both contain identical key-value pairs; otherwise <c>false</c>.</returns>
    internal static bool DictionariesEqual(IReadOnlyDictionary<string, string> before, IReadOnlyDictionary<string, string> after)
    {
        if (before.Count != after.Count)
        {
            return false;
        }

        foreach (var kv in before)
        {
            if (!after.TryGetValue(kv.Key, out var other) || !string.Equals(kv.Value, other, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Merges two extra-attribute dictionaries using ordinal key semantics, returning the non-empty dictionary directly when possible.
    /// </summary>
    /// <param name="primary">Primary extra-attribute dictionary.</param>
    /// <param name="secondary">Secondary extra-attribute dictionary whose keys overwrite matching primary keys.</param>
    /// <returns>Merged read-only dictionary containing entries from both sources.</returns>
    internal static IReadOnlyDictionary<string, string> Merge(
        IReadOnlyDictionary<string, string> primary,
        IReadOnlyDictionary<string, string> secondary)
    {
        if (secondary.Count == 0)
        {
            return primary;
        }

        if (primary.Count == 0)
        {
            return secondary;
        }

        var merged = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var kv in primary)
        {
            merged[kv.Key] = kv.Value;
        }

        foreach (var kv in secondary)
        {
            merged[kv.Key] = kv.Value;
        }

        return merged;
    }

    /// <summary>
    /// Collects and sorts the union of keys present across before and after extra-attribute dictionaries.
    /// </summary>
    /// <param name="beforeExtras">Before-side keys.</param>
    /// <param name="afterExtras">After-side keys.</param>
    /// <returns>Sorted unique keys.</returns>
    private static List<string> CollectSortedUnionKeys(
        IReadOnlyDictionary<string, string> beforeExtras,
        IReadOnlyDictionary<string, string> afterExtras)
    {
        var keys = new List<string>(beforeExtras.Count + afterExtras.Count);
        foreach (var key in beforeExtras.Keys)
        {
            keys.Add(key);
        }

        foreach (var key in afterExtras.Keys)
        {
            if (!beforeExtras.ContainsKey(key))
            {
                keys.Add(key);
            }
        }

        keys.Sort(StringComparer.Ordinal);
        return keys;
    }

    /// <summary>
    /// Formats a non-null, non-empty JSON property value compactly.
    /// </summary>
    /// <param name="value">The JSON value to inspect.</param>
    /// <param name="compact">The resulting compact string representation.</param>
    /// <returns><c>true</c> if the value carries non-empty data; otherwise <c>false</c>.</returns>
    private static bool TryFormatCompactValue(JsonElement value, out string compact)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Null:
            case JsonValueKind.Undefined:
                compact = string.Empty;
                return false;
            case JsonValueKind.String:
                var text = value.GetString();
                if (string.IsNullOrEmpty(text))
                {
                    compact = string.Empty;
                    return false;
                }

                compact = text;
                return true;
            case JsonValueKind.Number:
                compact = value.GetRawText();
                return true;
            case JsonValueKind.True:
                compact = "true";
                return true;
            case JsonValueKind.False:
                compact = "false";
                return true;
            case JsonValueKind.Array:
                if (value.GetArrayLength() == 0)
                {
                    compact = string.Empty;
                    return false;
                }

                compact = CollectionValues.Compact(value);
                return true;
            case JsonValueKind.Object:
                using (var enumerator = value.EnumerateObject())
                {
                    if (!enumerator.MoveNext())
                    {
                        compact = string.Empty;
                        return false;
                    }
                }

                compact = CollectionValues.Compact(value);
                return true;
            default:
                compact = value.ToString();
                return !string.IsNullOrEmpty(compact);
        }
    }
}
