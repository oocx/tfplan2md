using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Helpers;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Writes one value cell of an attribute table: a scalar, a collection, or a link to a large value below the table,
/// with a preview of the value on hover.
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
                WriteLargeLink(table.Report, row);
            }
        }
        else if (row.Collection is not null)
        {
            ValueView.WriteCollection(html, row, beforeSide, withMarkers: table.TwoSided, table.ElementDisplay(row), table.Report.Popovers, Ports(table, row));
        }
        else
        {
            // A Terraform-sensitive row already holds the masked text.
            ValueView.WriteValue(html, row.IsSensitive ? null : table.Display(row, value, beforeSide), value, row.IsSensitive, edit, table.Report.Popovers, Ports(table, row));
        }

        html.End();
    }

    /// <summary>
    /// Writes the link that stands in for a large value: hover or focus shows a short preview (<see cref="LargeValueView"/>
    /// writes it), and the link goes to the full value.
    /// </summary>
    /// <param name="context">The report context, which knows the ids.</param>
    /// <param name="row">The large attribute row.</param>
    internal static void WriteLargeLink(HtmlReportContext context, AttributeChangeModel row)
        => context.Writer.Start("a").Attribute("href", "#" + context.LargeValueId(row))
            .Attribute("interestfor", context.LargePreviewId(row)).Text("large value, shown below").End();

    /// <summary>
    /// Returns the port explanations for a port attribute.
    /// </summary>
    /// <param name="table">The table context.</param>
    /// <param name="row">The attribute row.</param>
    /// <returns>The report's port explanations, or <c>null</c> when the attribute holds no ports.</returns>
    private static PortPopovers? Ports(AttributeTableContext table, AttributeChangeModel row)
        => WellKnownPorts.IsPortAttribute(row.SourcePath) ? table.Report.Ports : null;
}
