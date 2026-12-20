using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Writes the rows of a resource with name-matched lists: element header rows, each followed by the element's rows.
/// </summary>
/// <remarks>
/// Related feature: docs/features/158-name-matched-object-lists/design.md (section 6).
/// </remarks>
internal static class NamedRowsView
{
    /// <summary>The attribute that names a list element; its row is the element header, as in markdown.</summary>
    private const string ElementNameAttribute = "name";

    /// <summary>
    /// Writes the items of one level of a named-element tree: rows, and element headers followed by their items.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="table">The table context.</param>
    /// <param name="items">The items.</param>
    /// <param name="depth">The nesting depth.</param>
    internal static void WriteTreeItems(HtmlWriter html, AttributeTableContext table, IReadOnlyList<NamedTreeItem> items, int depth)
    {
        foreach (var item in items)
        {
            if (item.Row is { } row)
            {
                var isElementName = depth > 0 && string.Equals(row.RelativeName, ElementNameAttribute, StringComparison.Ordinal);
                if (!isElementName && !(depth == 0 && table.IsTag(row)))
                {
                    AttributeRowView.WriteRow(html, table, row, depth == 0 ? row.Name : row.RelativeName, depth);
                }

                continue;
            }

            var node = item.Node!;
            if (depth == 0)
            {
                // Each top-level element is a row group of its own, so its header cell heads exactly its rows (WCAG H63).
                html.End().Start("tbody");
            }

            html.Start("tr").Attribute("data-element", node.Status.ToString().ToLowerInvariant()).Attribute("data-depth", AttributeRowView.Depth(depth));
            html.Start("th").Attribute("scope", "rowgroup").Attribute("colspan", table.TwoSided ? "3" : "2");
            if (table.TwoSided)
            {
                html.Text(node.Marker + "\u00A0");
            }

            html.Text(node.Element.ListName + " ").Code(node.Element.Name).End();
            html.End();
            WriteTreeItems(html, table, node.Items, depth + 1);
            if (depth == 0)
            {
                html.End().Start("tbody");
            }
        }
    }

    /// <summary>
    /// Writes the rows that the named-element tree does not show, so no attribute is lost (ADR-013).
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="table">The table context.</param>
    /// <param name="tree">The tree.</param>
    internal static void WriteRowsMissingFromTree(HtmlWriter html, AttributeTableContext table, NamedElementTree tree)
    {
        var shown = new HashSet<AttributeChangeModel>(ReferenceEqualityComparer.Instance);
        Collect(tree.Items, shown);
        AttributeRowView.WriteRows(html, table, table.Change.AttributeChanges.Where(row => !shown.Contains(row) && !table.IsTag(row) && !IsHiddenUnchanged(row, table)));

        static void Collect(IReadOnlyList<NamedTreeItem> items, HashSet<AttributeChangeModel> shown)
        {
            foreach (var item in items)
            {
                if (item.Row is { } row)
                {
                    shown.Add(row);
                }
                else
                {
                    Collect(item.Node!.Items, shown);
                }
            }
        }
    }

    /// <summary>
    /// Decides whether the tree left out an unchanged row on purpose because unchanged values are hidden.
    /// </summary>
    /// <param name="row">The row.</param>
    /// <param name="table">The table context.</param>
    /// <returns><c>true</c> when the row is unchanged in a two-sided table.</returns>
    private static bool IsHiddenUnchanged(AttributeChangeModel row, AttributeTableContext table) => row.IsUnchanged && table.TwoSided;
}
