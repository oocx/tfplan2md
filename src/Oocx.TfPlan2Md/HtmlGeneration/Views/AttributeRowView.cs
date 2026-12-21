using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Writes attribute rows: the attribute name with its markers, and one or two value cells.
/// </summary>
/// <remarks>
/// Each row carries <c>data-change</c> (<c>added</c>, <c>removed</c>, <c>changed</c>, <c>unchanged</c>) for CSS and
/// the alpha.2 filters. Related feature: docs/features/010 (unchanged values), 146 (generic attribute tables).
/// </remarks>
internal static class AttributeRowView
{
    /// <summary>
    /// Writes rows at the top level.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="table">The table context.</param>
    /// <param name="rows">The rows.</param>
    internal static void WriteRows(HtmlWriter html, AttributeTableContext table, IEnumerable<AttributeChangeModel> rows)
    {
        foreach (var row in rows)
        {
            WriteRow(html, table, row, row.Name, depth: 0);
        }
    }

    /// <summary>
    /// Writes one attribute row.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="table">The table context.</param>
    /// <param name="row">The attribute row.</param>
    /// <param name="label">The attribute name shown in the row header.</param>
    /// <param name="depth">The nesting depth.</param>
    /// <param name="writeLabel">Writes the row header's text instead of <paramref name="label"/>, or <c>null</c>.</param>
    internal static void WriteRow(HtmlWriter html, AttributeTableContext table, AttributeChangeModel row, string label, int depth, Action<HtmlWriter>? writeLabel = null)
    {
        html.Start("tr").Attribute("data-change", ChangeKind(row));
        if (depth > 0)
        {
            html.Attribute("data-depth", Depth(depth));
        }

        html.Start("th").Attribute("scope", "row");
        if (writeLabel is null)
        {
            html.Text(label);
        }
        else
        {
            writeLabel(html);
        }

        AttributeMarkers.Write(html, table, row, label);
        html.End();

        if (table.TwoSided)
        {
            var changed = !row.IsUnchanged;
            AttributeCellView.Write(html, table, row, beforeSide: true, changed ? "del" : null);
            AttributeCellView.Write(html, table, row, beforeSide: false, changed ? "ins" : null);
        }
        else
        {
            AttributeCellView.Write(html, table, row, beforeSide: table.Change.Action is TerraformActions.Delete or TerraformActions.Forget, edit: null);
        }

        html.End();
    }

    /// <summary>
    /// Returns how a row changed, for the <c>data-change</c> attribute.
    /// </summary>
    /// <param name="row">The row.</param>
    /// <returns><c>unchanged</c>, <c>added</c>, <c>removed</c> or <c>changed</c>.</returns>
    private static string ChangeKind(AttributeChangeModel row)
    {
        if (row.IsUnchanged)
        {
            return "unchanged";
        }

        if (row.Before is null)
        {
            return "added";
        }

        return row.After is null ? "removed" : "changed";
    }

    /// <summary>
    /// Formats a nesting depth for the <c>data-depth</c> attribute; deeper levels share the last indent step.
    /// </summary>
    /// <param name="depth">The depth.</param>
    /// <returns>The attribute value.</returns>
    internal static string Depth(int depth) => Math.Min(depth, 4).ToString(System.Globalization.CultureInfo.InvariantCulture);
}
