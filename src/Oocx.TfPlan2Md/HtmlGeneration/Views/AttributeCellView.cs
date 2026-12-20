using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Writes one value cell of an attribute table: a scalar, a collection, or a link to a large value below the table.
/// </summary>
/// <remarks>
/// Related feature: docs/features/013 (large values), 148 (compact collection diffs).
/// </remarks>
internal static class AttributeCellView
{
    /// <summary>
    /// Writes one value cell.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="table">The table context.</param>
    /// <param name="row">The attribute row.</param>
    /// <param name="beforeSide">Whether the cell shows the value before the change.</param>
    /// <param name="edit">The wrapping element of a changed value: <c>del</c>, <c>ins</c> or <c>null</c>.</param>
    internal static void Write(HtmlWriter html, AttributeTableContext table, AttributeChangeModel row, bool beforeSide, string? edit)
    {
        html.Start("td");
        if (row.IsLarge && !row.IsSensitive)
        {
            var value = beforeSide ? row.Before : row.After;
            if (string.IsNullOrEmpty(value))
            {
                html.Text("-");
            }
            else
            {
                html.Link(LargeValueView.Id(table.ResourceId, table.Change, row), "large value, shown below");
            }
        }
        else if (row.Collection is not null)
        {
            ValueView.WriteCollection(html, row, beforeSide, withMarkers: table.TwoSided);
        }
        else
        {
            ValueView.WriteScalar(html, beforeSide ? row.Before : row.After, row.IsSensitive, edit);
        }

        html.End();
    }
}
