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
    /// <param name="nameAttribute">The attribute path that selects the formatting of the element names.</param>
    internal static void Write(HtmlReportContext context, ResourceChangeModel change, ElementTable table, string caption, string nameHeader, bool alwaysShowChange = false, string nameAttribute = ElementTableBuilder.NameAttribute)
    {
        var html = context.Writer;
        var twoSided = change.Action is not (TerraformActions.Create or TerraformActions.Delete or TerraformActions.Forget);
        var showChange = twoSided || alwaysShowChange;
        var rows = table.Visible(context.Model.ShowUnchangedValues || !twoSided);
        if (rows.Count == 0)
        {
            return;
        }

        var columns = RuleTableLayout.For(table.Columns);
        html.Start("section", "rule-table").Attribute("aria-label", caption + " of " + change.Address).Attribute("tabindex", "0");
        html.Start("table");
        html.Element("caption", caption);
        html.Start("thead").Start("tr");
        if (showChange)
        {
            // The change icons need no visible header; screen readers still hear it.
            html.Start("th").Attribute("scope", "col").Start("span").Attribute("data-hidden").Text("Change").End().End();
        }

        Header(html, nameHeader, null, span: 1);
        // A ports column shares the header of the addresses beside it (Source, Destination).
        for (var index = 0; index < columns.Count; index++)
        {
            var span = 1;
            while (index + span < columns.Count && string.Equals(columns[index + span].Header, columns[index].Header, StringComparison.Ordinal))
            {
                span++;
            }

            Header(html, columns[index].Header, columns[index].Short, span);
            index += span - 1;
        }

        html.End().End();
        html.Start("tbody");
        foreach (var row in rows)
        {
            var cells = row.Cells.ToDictionary(cell => cell.Column.Header, StringComparer.Ordinal);
            html.Start("tr").Attribute("data-change", ElementChangeIcon.Word(row.Change));
            if (showChange)
            {
                html.Start("td").Attribute("data-style", "icons");
                ElementChangeIcon.Write(html, ElementChangeIcon.Of(row.Change), ElementChangeIcon.Word(row.Change), edit: null);
                html.End();
            }

            html.Start("th").Attribute("scope", "row");
            ElementCellView.WriteItem(context, change, nameAttribute, row.Element.Name, edit: null);
            WriteMarkers(context, change, row.NameRows);
            html.End();
            foreach (var column in columns)
            {
                html.Start("td");
                if (column.IsPorts)
                {
                    html.Attribute("data-ports");
                }

                if (column.Style != RuleCellStyle.Normal)
                {
                    html.Attribute("data-style", column.Style.ToString().ToLowerInvariant());
                }

                var parts = column.Parts.Where(part => cells.ContainsKey(part.Source)).Select(part => (part.Label, Cell: cells[part.Source])).ToList();
                // A merged part without values (no ports, no other attributes) is left out; a cell without any shows -.
                var written = false;
                foreach (var (label, cell) in parts)
                {
                    written |= ElementCellView.WriteCell(context, change, row, cell, twoSided, column.Style, label, skipEmpty: true);
                }

                if (!written)
                {
                    html.Text("-");
                }

                WriteMarkers(context, change, parts.SelectMany(part => part.Cell.Parts).SelectMany(part => part.Rows));
                html.End();
            }

            html.End();
        }

        html.End().End().End();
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
    /// Writes a column header.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="text">The header text.</param>
    /// <param name="abbreviation">A short form shown in place of the text, with the text as its title; or <c>null</c>.</param>
    /// <param name="span">The number of columns the header covers: 2 for addresses and their ports.</param>
    private static void Header(HtmlWriter html, string text, string? abbreviation, int span)
    {
        html.Start("th").Attribute("scope", "col");
        if (span > 1)
        {
            html.Attribute("colspan", HtmlWriterExtensions.Number(span));
        }

        if (abbreviation is null)
        {
            html.Text(text);
        }
        else
        {
            html.Start("abbr").Attribute("title", text).Text(abbreviation).End();
        }

        html.End();
    }
}
