using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Tables;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Writes an <see cref="ElementTable"/>: one row per named element (a rule), with a change column on two-sided
/// changes, the element name as row header and one cell per column.
/// </summary>
/// <remarks>
/// Values are formatted like attribute values (semantic icons, resolved names with their popovers, port explanations);
/// a removed value is a <c>&lt;del&gt;</c> and an added one an <c>&lt;ins&gt;</c>. Masked values are never formatted
/// (R7). A wide table scrolls inside a focusable, labelled region.
/// Related feature: docs/features/171-html-output/architecture.md (§3.3 provider views, §3.5.2 markup), docs/features/002,
/// 012 and 040 (firewall and NSG rule tables).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Writes a provider rule table with the shared value, popover and port views (docs/features/171-html-output/).")]
internal static class ElementTableView
{
    /// <summary>
    /// Writes a table.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="change">The resource.</param>
    /// <param name="table">The table.</param>
    /// <param name="caption">The caption, which also names the scroll region.</param>
    /// <param name="nameHeader">The header of the element name column.</param>
    /// <param name="alwaysShowChange">Whether the change column is written on create and destroy too, as the markdown NSG table does.</param>
    internal static void Write(HtmlReportContext context, ResourceChangeModel change, ElementTable table, string caption, string nameHeader, bool alwaysShowChange = false)
    {
        var html = context.Writer;
        var twoSided = change.Action is not (TerraformActions.Create or TerraformActions.Delete or TerraformActions.Forget);
        var showChange = twoSided || alwaysShowChange;
        var rows = table.Visible(context.Model.ShowUnchangedValues || !twoSided);
        if (rows.Count == 0)
        {
            return;
        }

        html.Start("section", "rule-table").Attribute("aria-label", caption + " of " + change.Address).Attribute("tabindex", "0");
        html.Start("table");
        html.Element("caption", caption);
        html.Start("thead").Start("tr");
        if (showChange)
        {
            Header(html, "Change");
        }

        Header(html, nameHeader);
        foreach (var column in table.Columns)
        {
            Header(html, column.Header);
        }

        html.End().End();
        html.Start("tbody");
        foreach (var row in rows)
        {
            html.Start("tr").Attribute("data-change", ChangeAttribute(row.Change));
            if (showChange)
            {
                html.Element("td", ChangeLabel(row.Change));
            }

            html.Start("th").Attribute("scope", "row");
            WriteItem(context, change, ElementTableBuilder.NameAttribute, row.Element.Name, edit: null);
            WriteMarkers(context, change, row.NameRows);
            html.End();
            foreach (var cell in row.Cells)
            {
                html.Start("td");
                WriteCell(context, change, row, cell, twoSided);
                WriteMarkers(context, change, cell.Parts.SelectMany(part => part.Rows));
                html.End();
            }

            html.End();
        }

        html.End().End().End();
    }

    /// <summary>
    /// Writes the values of a cell: one side on create and destroy, the removed and added values otherwise.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="change">The resource.</param>
    /// <param name="row">The row.</param>
    /// <param name="cell">The cell.</param>
    /// <param name="twoSided">Whether the table compares two sides.</param>
    internal static void WriteCell(HtmlReportContext context, ResourceChangeModel change, ElementRow row, ElementCell cell, bool twoSided)
    {
        cell = Masked(context, change, cell);
        var useBefore = row.Change is ElementRowChange.Removed || (!twoSided && change.Action is TerraformActions.Delete or TerraformActions.Forget);
        var items = CellItems(cell, useBefore, compare: twoSided && row.Change == ElementRowChange.Changed && cell.IsChanged);

        if (items.Count == 0)
        {
            context.Writer.Text("-");
            return;
        }

        context.Writer.Start("ul", "collection");
        foreach (var (attribute, value, edit, unknown) in items)
        {
            context.Writer.Start("li");
            if (unknown)
            {
                ValueView.WriteScalar(context.Writer, value, isSensitive: false, edit);
            }
            else
            {
                if (cell.Column.Labelled)
                {
                    context.Writer.Text(attribute + ": ");
                }

                WriteItem(context, change, cell.Column.FormatAs ?? attribute, value, edit);
            }

            context.Writer.End();
        }

        context.Writer.End();
    }

    /// <summary>
    /// Masks the parts whose claimed rows the report masks (a sensitive row or the secret policy), as the generic table
    /// masks those rows.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="change">The resource.</param>
    /// <param name="cell">The cell.</param>
    /// <returns>The cell with the masked parts replaced by placeholders.</returns>
    private static ElementCell Masked(HtmlReportContext context, ResourceChangeModel change, ElementCell cell)
    {
        if (!cell.Parts.Any(part => part.Rows.Any(row => context.Values.IsMasked(change, row))))
        {
            return cell;
        }

        var parts = cell.Parts.Select(part => part.Rows.Any(row => context.Values.IsMasked(change, row)) ? part.Masked() : part).ToList();
        return cell with { Parts = parts };
    }

    /// <summary>
    /// Writes the annotations of claimed rows that the generic table would have written: a replacement marker and the
    /// code-analysis findings on the attribute.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="change">The resource.</param>
    /// <param name="rows">The claimed rows.</param>
    internal static void WriteMarkers(HtmlReportContext context, ResourceChangeModel change, IEnumerable<AttributeChangeModel> rows)
    {
        var table = new AttributeTableContext(change, context);
        foreach (var row in rows)
        {
            AttributeMarkers.Write(context.Writer, table, row, row.Name);
        }
    }

    /// <summary>
    /// Returns the values of a cell: one side, or the removed values then the after values with the added ones marked.
    /// The comparison covers the whole cell, so a value that moves between the attributes of one column (an NSG rule's
    /// <c>source_port_range</c> to <c>source_port_ranges</c>) stays unmarked.
    /// </summary>
    /// <param name="cell">The cell.</param>
    /// <param name="useBefore">Whether a one-sided cell shows the before side.</param>
    /// <param name="compare">Whether to mark removed and added values.</param>
    /// <returns>The values with their attribute, wrapping element and whether they are known only after apply.</returns>
    private static List<(string Attribute, string Value, string? Edit, bool Unknown)> CellItems(ElementCell cell, bool useBefore, bool compare)
    {
        var before = cell.Parts.SelectMany(part => part.Before.Select(value => (part.Attribute, Value: value))).ToList();
        var after = cell.Parts.SelectMany(part => part.After.Select(value => (part.Attribute, Value: value))).ToList();
        var unknown = useBefore ? [] : cell.Parts.SelectMany(part => part.Unknown.Select(value => (part.Attribute, Value: value))).ToList();
        var items = new List<(string Attribute, string Value, string? Edit, bool Unknown)>();
        if (!compare)
        {
            items.AddRange((useBefore ? before : after).Select(item => (item.Attribute, item.Value, (string?)null, false)));
            items.AddRange(unknown.Select(item => (item.Attribute, item.Value, (string?)null, true)));
            return items;
        }

        var remaining = after.ConvertAll(item => item.Value);
        items.AddRange(before.Where(item => !remaining.Remove(item.Value)).Select(item => (item.Attribute, item.Value, (string?)"del", false)));
        var kept = before.ConvertAll(item => item.Value);
        items.AddRange(after.Select(item => (item.Attribute, item.Value, kept.Remove(item.Value) ? null : (string?)"ins", false)));
        items.AddRange(unknown.Select(item => (item.Attribute, item.Value, (string?)"ins", true)));
        return items;
    }

    /// <summary>
    /// Writes one value with its display parts, port explanation and popovers; a masked value only as its placeholder.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="change">The resource.</param>
    /// <param name="attributePath">The attribute path that selects the formatting.</param>
    /// <param name="value">The value from the masked state.</param>
    /// <param name="edit">The wrapping element: <c>del</c>, <c>ins</c> or <c>null</c>.</param>
    internal static void WriteItem(HtmlReportContext context, ResourceChangeModel change, string attributePath, string value, string? edit)
    {
        if (ElementTableBuilder.IsMasked(value))
        {
            ValueView.WriteScalar(context.Writer, Reporting.Masking.SensitiveValueTokens.Placeholder, isSensitive: true, edit);
            return;
        }

        var ports = WellKnownPorts.IsPortAttribute(attributePath) ? context.Ports : null;
        ValueView.WriteValue(context.Writer, context.Values.Format(change, attributePath, value), value, isSensitive: false, edit, context.Popovers, ports);
    }

    /// <summary>
    /// Returns the value of the <c>data-change</c> attribute of a row, which the stylesheet and filters read.
    /// </summary>
    /// <param name="change">The row change.</param>
    /// <returns>The attribute value.</returns>
    internal static string ChangeAttribute(ElementRowChange change) => change switch
    {
        ElementRowChange.Added => "added",
        ElementRowChange.Removed => "removed",
        ElementRowChange.Changed => "changed",
        _ => "unchanged",
    };

    /// <summary>
    /// Returns the icon and word of a row change; the word keeps the change readable without the icon (R11).
    /// </summary>
    /// <param name="change">The row change.</param>
    /// <returns>The label.</returns>
    internal static string ChangeLabel(ElementRowChange change) => change switch
    {
        ElementRowChange.Added => $"{ActionIcons.Add}\u00A0added",
        ElementRowChange.Removed => $"{ActionIcons.Delete}\u00A0removed",
        ElementRowChange.Changed => $"{ActionIcons.Update}\u00A0changed",
        _ => $"{ActionIcons.Unchanged}\u00A0unchanged",
    };

    /// <summary>
    /// Writes a column header.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="text">The header text.</param>
    private static void Header(HtmlWriter html, string text) => html.Start("th").Attribute("scope", "col").Text(text).End();
}
