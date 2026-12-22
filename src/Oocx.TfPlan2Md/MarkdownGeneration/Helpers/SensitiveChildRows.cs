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
    /// <summary>The cell of a hidden value.</summary>
    private const string HiddenCell = "`" + SensitiveValueTokens.Placeholder + "`";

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
    /// Returns the columns that are hidden, by row name.
    /// </summary>
    private static ILookup<string, string> HiddenCells(List<ChildResourceRow> rows, string nameKey)
        => rows
            .Where(row => row.Values.TryGetValue(nameKey, out var name) && !IsHidden(name))
            .SelectMany(row => row.Values.Where(cell => IsHidden(cell.Value)).Select(cell => (Name: row.Values[nameKey], Column: cell.Key)))
            .ToLookup(entry => entry.Name, entry => entry.Column, StringComparer.Ordinal);

    /// <summary>
    /// Replaces the cells that are hidden in the row of the same name.
    /// </summary>
    private static void Hide(List<ChildResourceRow> rows, string nameKey, ILookup<string, string> hidden)
    {
        for (var index = 0; index < rows.Count; index++)
        {
            var row = rows[index];
            if (!row.Values.TryGetValue(nameKey, out var name) || !hidden.Contains(name))
            {
                continue;
            }

            var values = row.Values.ToDictionary(StringComparer.Ordinal);
            foreach (var column in hidden[name])
            {
                if (values.TryGetValue(column, out var value) && !string.IsNullOrEmpty(value) && value != "-")
                {
                    values[column] = HiddenCell;
                }
            }

            rows[index] = row with { Values = values };
        }
    }

    /// <summary>
    /// Returns whether a cell stands for a sensitive value: it contains a token, or it is the placeholder and nothing else.
    /// A public text that only mentions the placeholder does not count.
    /// </summary>
    private static bool IsHidden(string cell)
        => cell == HiddenCell || SensitiveValueTokens.Resolve(cell) != cell;
}
