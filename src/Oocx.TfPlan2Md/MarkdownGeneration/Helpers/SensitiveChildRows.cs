using System;
using System.Collections.Generic;
using System.Linq;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// Hides a value in both rows of a child that moves between a block in its parent and a resource of its own, when one of
/// the two resources marks the value.
/// Related issue: docs/issues/173-markdown-sensitive-leaks/analysis.md.
/// </summary>
internal static class SensitiveChildRows
{
    /// <summary>
    /// Shares the hidden cells of rows that have the same name. The first column holds the name.
    /// </summary>
    /// <param name="inlineRows">The rows of the blocks in the parent.</param>
    /// <param name="separateRows">The rows of the child resources.</param>
    /// <param name="columns">The columns of the table.</param>
    internal static void Share(List<ChildResourceRow> inlineRows, List<ChildResourceRow> separateRows, IReadOnlyList<ChildTableColumn> columns)
    {
        if (columns.Count == 0 || inlineRows.Count == 0 || separateRows.Count == 0)
        {
            return;
        }

        var nameKey = columns[0].PropertyName;
        var inlineHidden = HiddenCells(inlineRows, nameKey);
        var separateHidden = HiddenCells(separateRows, nameKey);
        Hide(inlineRows, nameKey, separateHidden);
        Hide(separateRows, nameKey, inlineHidden);
    }

    /// <summary>
    /// Returns the hidden cells by row name and column.
    /// </summary>
    private static ILookup<string, KeyValuePair<string, string>> HiddenCells(List<ChildResourceRow> rows, string nameKey)
        => rows
            .Where(row => row.Values.TryGetValue(nameKey, out var name) && !IsHidden(name))
            .SelectMany(row => row.Values.Where(cell => IsHidden(cell.Value)).Select(cell => (Name: row.Values[nameKey], Cell: cell)))
            .ToLookup(entry => entry.Name, entry => entry.Cell, StringComparer.Ordinal);

    /// <summary>
    /// Replaces the cells that are hidden in the row of the same name.
    /// </summary>
    private static void Hide(List<ChildResourceRow> rows, string nameKey, ILookup<string, KeyValuePair<string, string>> hidden)
    {
        for (var index = 0; index < rows.Count; index++)
        {
            var row = rows[index];
            if (!row.Values.TryGetValue(nameKey, out var name) || !hidden.Contains(name))
            {
                continue;
            }

            var values = row.Values.ToDictionary(StringComparer.Ordinal);
            foreach (var (column, placeholder) in hidden[name])
            {
                if (values.TryGetValue(column, out var value) && !string.IsNullOrEmpty(value) && value != "-")
                {
                    values[column] = placeholder;
                }
            }

            rows[index] = row with { Values = values };
        }
    }

    /// <summary>
    /// Returns whether a cell shows a placeholder for a sensitive value.
    /// </summary>
    private static bool IsHidden(string? cell)
        => SensitiveValueTokens.Resolve(cell)?.Contains(SensitiveValueTokens.Placeholder, StringComparison.Ordinal) == true;
}
