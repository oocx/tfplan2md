using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Writes the rows of a resource with name-matched lists: element header rows, each followed by the element's rows.
/// </summary>
/// <remarks>
/// Related feature: docs/features/158-name-matched-object-lists/design.md (section 6).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Writes the named-element tree with the shared row, marker and value views (docs/features/171-html-output/).")]
internal static class NamedRowsView
{
    /// <summary>The attribute that names a list element; its row is the element header, as in markdown.</summary>
    private const string ElementNameAttribute = "name";

    /// <summary>
    /// Writes a named-element tree and then the rows it does not show, so no attribute is lost (ADR-013). Each top-level
    /// element is a row group (<c>&lt;tbody&gt;</c>) of its own, so its header cell heads exactly its rows (WCAG H63);
    /// rows between elements share a group. The table's first group is open on entry and the last one on return.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="table">The table context.</param>
    /// <param name="tree">The tree.</param>
    internal static void WriteTree(HtmlWriter html, AttributeTableContext table, NamedElementTree tree)
    {
        var group = RowGroup.Empty;
        foreach (var item in tree.Items)
        {
            if (item.Row is { } row)
            {
                if (!table.IsTag(row))
                {
                    group = Enter(html, group, RowGroup.Rows);
                    AttributeRowView.WriteRow(html, table, row, row.Name, 0);
                }

                continue;
            }

            group = Enter(html, group, RowGroup.Element);
            WriteElement(html, table, item.Node!, depth: 0);
        }

        var missing = RowsMissingFromTree(table, tree);
        if (missing.Count > 0)
        {
            Enter(html, group, RowGroup.Rows);
            AttributeRowView.WriteRows(html, table, missing);
        }
    }

    /// <summary>
    /// Starts a new row group unless the open one is empty or takes the same kind of rows.
    /// </summary>
    private static RowGroup Enter(HtmlWriter html, RowGroup open, RowGroup next)
    {
        if (open == RowGroup.Element || (open == RowGroup.Rows && next == RowGroup.Element))
        {
            html.End().Start("tbody");
        }

        return next;
    }

    /// <summary>
    /// Writes the items of a nested level of a named-element tree: rows, and element headers followed by their items.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="table">The table context.</param>
    /// <param name="items">The items.</param>
    /// <param name="depth">The nesting depth, at least 1.</param>
    private static void WriteTreeItems(HtmlWriter html, AttributeTableContext table, IReadOnlyList<NamedTreeItem> items, int depth)
    {
        foreach (var item in items)
        {
            if (item.Row is { } row)
            {
                if (!string.Equals(row.RelativeName, ElementNameAttribute, StringComparison.Ordinal))
                {
                    AttributeRowView.WriteRow(html, table, row, row.RelativeName, depth);
                }

                continue;
            }

            WriteElement(html, table, item.Node!, depth);
        }
    }

    /// <summary>
    /// Writes an element header row and the element's items. A chain of elements that each hold only the next one
    /// (<c>application_rule_collection app-web › rule web-out › http_headers X-Env</c>) is one header row with the path,
    /// so the nesting reads at a glance and the rows below it are not indented level after level.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="table">The table context.</param>
    /// <param name="node">The element node.</param>
    /// <param name="depth">The nesting depth.</param>
    private static void WriteElement(HtmlWriter html, AttributeTableContext table, NamedElementNode node, int depth)
    {
        var chain = new List<NamedElementNode> { node };
        while (SoleChild(chain[^1]) is { } child)
        {
            chain.Add(child);
        }

        var last = chain[^1];

        // A top-level header heads its row group; a nested one sits inside its parent's group and labels its own row.
        html.Start("tr").Attribute("data-element", last.Status.ToString().ToLowerInvariant()).Attribute("data-depth", AttributeRowView.Depth(depth));
        html.Start("th").Attribute("scope", depth == 0 ? "rowgroup" : "row").Attribute("colspan", table.TwoSided ? "3" : "2");
        for (var index = 0; index < chain.Count; index++)
        {
            var segment = chain[index];
            if (index > 0)
            {
                html.Text(" › ");
            }

            // The marker is written where it changes along the path: an added rule inside a changed collection.
            if (table.TwoSided && (index == 0 || !string.Equals(segment.Marker, chain[index - 1].Marker, StringComparison.Ordinal)))
            {
                html.Text(segment.Marker + "\u00A0");
            }

            html.Text(segment.Element.ListName + " ").Code(segment.Element.Name);
        }

        html.End();
        html.End();
        WriteTreeItems(html, table, last.Items, depth + 1);
    }

    /// <summary>
    /// Returns the only thing an element holds when that is another element; its name row does not count, because the
    /// header shows the name.
    /// </summary>
    /// <param name="node">The element node.</param>
    /// <returns>The child element, or <c>null</c>.</returns>
    private static NamedElementNode? SoleChild(NamedElementNode node)
    {
        var shown = node.Items.Where(item => item.Row is null || !string.Equals(item.Row.RelativeName, ElementNameAttribute, StringComparison.Ordinal)).ToList();
        return shown is [{ Node: { } child }] ? child : null;
    }

    /// <summary>
    /// Returns the rows that the named-element tree does not show.
    /// </summary>
    /// <param name="table">The table context.</param>
    /// <param name="tree">The tree.</param>
    /// <returns>The rows, in plan order.</returns>
    private static List<AttributeChangeModel> RowsMissingFromTree(AttributeTableContext table, NamedElementTree tree)
    {
        var shown = new HashSet<AttributeChangeModel>(); // Rows compare by reference.
        Collect(tree.Items, shown);
        return [.. table.Change.AttributeChanges.Where(row => !shown.Contains(row) && !table.Claimed.Contains(row) && !table.IsTag(row) && !IsHiddenUnchanged(row, table))];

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

    /// <summary>
    /// What the open row group holds.
    /// </summary>
    private enum RowGroup
    {
        /// <summary>Nothing yet.</summary>
        Empty,

        /// <summary>Attribute rows outside any element.</summary>
        Rows,

        /// <summary>One top-level element.</summary>
        Element,
    }
}
