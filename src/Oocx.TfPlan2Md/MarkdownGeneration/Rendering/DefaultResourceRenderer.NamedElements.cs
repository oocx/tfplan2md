using System.Collections.Generic;
using System.Linq;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Rendering;

/// <summary>
/// Element group rows for resources with name-matched lists (layout option B).
/// Related feature: docs/features/158-name-matched-object-lists/design.md (section 6).
/// </summary>
internal sealed partial class DefaultResourceRenderer
{
    /// <summary>Indentation of one nesting level inside a table cell.</summary>
    internal const string NamedElementIndent = "&emsp;&emsp;";

    /// <summary>The attribute that a group header already shows.</summary>
    private const string ElementNameAttribute = "name";

    /// <summary>
    /// Writes rows and element groups of one tree level. Rows outside <paramref name="tableRows"/> (large values,
    /// excluded attributes) are not written, but an element whose only rows are elsewhere still shows its header.
    /// </summary>
    /// <param name="writer">Markdown writer target.</param>
    /// <param name="change">Resource change model.</param>
    /// <param name="items">The level's items in display order.</param>
    /// <param name="tableRows">The rows that belong in this table.</param>
    /// <param name="depth">The nesting depth (0 at the root).</param>
    /// <param name="withMarkers">Whether group headers show change markers (not on create and delete).</param>
    /// <param name="cells">Builds the cells of an attribute row from its name cell.</param>
    private static void WriteNamedRows(
        MarkdownWriter writer,
        ResourceChangeModel change,
        IReadOnlyList<NamedTreeItem> items,
        IReadOnlyCollection<AttributeChangeModel> tableRows,
        int depth,
        bool withMarkers,
        Func<AttributeChangeModel, string, string[]> cells)
    {
        var indent = string.Concat(Enumerable.Repeat(NamedElementIndent, depth));
        foreach (var item in items)
        {
            if (item.Row is { } row)
            {
                if (!tableRows.Contains(row)
                    || (depth > 0 && string.Equals(row.RelativeName, ElementNameAttribute, StringComparison.Ordinal))
                    || (depth == 0 && ShouldSkipTagAttribute(change, row.Name)))
                {
                    continue;
                }

                writer.TableRow(cells(row, indent + MarkdownHelpers.EscapeAttributePath(row.RelativeName)));
                continue;
            }

            var node = item.Node!;
            var marker = withMarkers ? node.Marker + MarkdownHelpers.NonBreakingSpace : string.Empty;
            var header = $"{indent}{marker}**{MarkdownHelpers.EscapeAttributePath(node.Element.ListName)}** {MarkdownHelpers.FormatCodeTable(node.Element.Name)}";
            var headerCells = new string[withMarkers ? 3 : 2];
            Array.Fill(headerCells, string.Empty);
            headerCells[0] = header;
            writer.TableRow(headerCells);
            WriteNamedRows(writer, change, node.Items, tableRows, depth + 1, withMarkers, cells);
        }
    }

    /// <summary>
    /// Determines whether a grouped table has anything to show: a table row or an element group.
    /// </summary>
    /// <param name="items">The root items in the named element tree.</param>
    /// <param name="tableRows">The rows retained for rendering in the table.</param>
    /// <returns><c>true</c> if at least one group header or table row will be rendered.</returns>
    private static bool HasNamedTableContent(IReadOnlyList<NamedTreeItem> items, IReadOnlyCollection<AttributeChangeModel> tableRows)
        => items.Any(item => item.Node is not null || tableRows.Contains(item.Row!));
}
