using Oocx.TfPlan2Md.Reporting;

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
        var hidden = row.IsHidden(beforeSide);
        if (row.IsLarge && !hidden)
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
            ValueView.WriteCollection(html, row, beforeSide, withMarkers: table.TwoSided, table.ElementDisplay(row), table.Report.Popovers, table.Report.Explain(table.Change, row.SourcePath));
        }
        else
        {
            // A hidden side already holds the masked text.
            var otherValue = beforeSide ? row.After : row.Before;
            var other = row.IsHidden(!beforeSide) ? null : otherValue;
            var explanation = hidden ? null : table.Report.Explain(table.Change, row.SourcePath).Find(value, other, beforeSide);
            var display = hidden ? null : table.Display(row, value, beforeSide);
            if (hidden || explanation is not null || !table.Report.Popovers.TryWriteLink(html, row.SourcePath, value, display, edit))
            {
                ValueView.WriteValue(html, display, value, hidden, edit, table.Report.Popovers, explanation);
            }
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
}
