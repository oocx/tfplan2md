using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Helpers;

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
        var value = beforeSide ? row.Before : row.After;
        if (!row.IsSensitive && table.IsMasked(row))
        {
            // A provider secret without a Terraform mark: its text is the raw value, so only the placeholder is shown.
            ValueView.WriteScalar(html, string.IsNullOrEmpty(value) ? value : CollectionElementText.SensitivePlaceholder, isSensitive: true, edit);
        }
        else if (row.IsLarge && !row.IsSensitive)
        {
            if (string.IsNullOrEmpty(value))
            {
                html.Text("-");
            }
            else
            {
                html.Link(table.Report.LargeValueId(row), "large value, shown below");
            }
        }
        else if (row.Collection is not null)
        {
            ValueView.WriteCollection(html, row, beforeSide, withMarkers: table.TwoSided, table.ElementDisplay(row), table.Report.Popovers);
        }
        else
        {
            // A Terraform-sensitive row already holds the masked text.
            ValueView.WriteValue(html, row.IsSensitive ? null : table.Display(row, value), value, row.IsSensitive, edit, table.Report.Popovers);
        }

        html.End();
    }
}
