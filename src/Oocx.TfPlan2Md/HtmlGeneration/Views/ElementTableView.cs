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
            html.Start("tr").Attribute("data-change", ChangeAttribute(row.Change));
            if (showChange)
            {
                html.Start("td").Attribute("data-style", "icons");
                Icon(html, ChangeIcon(row.Change), ChangeAttribute(row.Change), edit: null);
                html.End();
            }

            html.Start("th").Attribute("scope", "row");
            WriteItem(context, change, nameAttribute, row.Element.Name, edit: null);
            WriteMarkers(context, change, row.NameRows);
            html.End();
            foreach (var column in columns)
            {
                html.Start("td").Attribute("data-label", column.Label);
                if (column.Style != RuleCellStyle.Normal)
                {
                    html.Attribute("data-style", column.Style.ToString().ToLowerInvariant());
                }

                var parts = column.Parts.Where(part => cells.ContainsKey(part.Source)).Select(part => (part.Label, Cell: cells[part.Source])).ToList();
                // A merged part without values (no ports, no other attributes) is left out; a cell without any shows -.
                var written = false;
                foreach (var (label, cell) in parts)
                {
                    written |= WriteCell(context, change, row, cell, twoSided, column.Style, label, skipEmpty: true);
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
    /// Writes the values of a cell: one side on create and destroy, the removed and added values otherwise.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="change">The resource.</param>
    /// <param name="row">The row.</param>
    /// <param name="cell">The cell.</param>
    /// <param name="twoSided">Whether the table compares two sides.</param>
    /// <param name="style">How the values are shown.</param>
    /// <param name="label">The label of a merged part, such as <c>ports</c>, or <c>null</c>.</param>
    /// <param name="skipEmpty">Whether to write nothing, instead of <c>-</c>, when the cell has no values.</param>
    /// <returns><c>true</c> when the cell had values.</returns>
    internal static bool WriteCell(HtmlReportContext context, ResourceChangeModel change, ElementRow row, ElementCell cell, bool twoSided, RuleCellStyle style = RuleCellStyle.Normal, string? label = null, bool skipEmpty = false)
    {
        cell = Masked(context, change, cell);
        var large = cell.Parts.Select(part => part.Large).OfType<AttributeChangeModel>().ToList();
        if (large.Count > 0)
        {
            cell = cell with { Parts = cell.Parts.Where(part => part.Large is null).ToList() };
        }

        var useBefore = row.Change is ElementRowChange.Removed || (!twoSided && change.Action is TerraformActions.Delete or TerraformActions.Forget);
        var items = CellItems(cell, useBefore, compare: twoSided && row.Change == ElementRowChange.Changed && cell.IsChanged);

        if (items.Count == 0 && large.Count == 0)
        {
            if (!skipEmpty)
            {
                context.Writer.Text("-");
            }

            return false;
        }

        var displays = items.ConvertAll(item => item.Unknown ? null : Format(context, change, cell, item.Attribute, item.Value));
        var ambiguous = AmbiguousNames(items.ConvertAll(item => item.Value), displays);

        context.Writer.Start("ul", "collection");
        if (label is not null)
        {
            context.Writer.Attribute("data-part", label);
        }

        for (var index = 0; index < items.Count; index++)
        {
            context.Writer.Start("li");
            WriteCellItem(context, cell.Column, items[index], displays[index], ambiguous, style);
            context.Writer.End();
        }

        foreach (var largeRow in large)
        {
            context.Writer.Start("li");
            AttributeCellView.WriteLargeLink(context, largeRow);
            context.Writer.End();
        }

        context.Writer.End();
        return true;
    }

    /// <summary>
    /// Writes one value of a cell.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="column">The column.</param>
    /// <param name="item">The value with its attribute and how it changed.</param>
    /// <param name="display">Its formatted form, or <c>null</c>.</param>
    /// <param name="ambiguous">The resource names that stand for more than one ID in the cell.</param>
    /// <param name="style">How the values are shown.</param>
    private static void WriteCellItem(HtmlReportContext context, ElementColumn column, (string Attribute, string Value, string? Edit, bool Unknown) item, Reporting.Values.DisplayValue? display, HashSet<string> ambiguous, RuleCellStyle style)
    {
        var (attribute, value, edit, unknown) = item;
        if (unknown)
        {
            ValueView.WriteScalar(context.Writer, value, isSensitive: false, edit, context.Popovers);
            return;
        }

        if (column.Labelled)
        {
            context.Writer.Text(attribute + ": ");
        }

        var compact = !ambiguous.Contains(ValuePopovers.CompactName(value, display) ?? string.Empty);
        WriteItem(context, column.FormatAs ?? attribute, value, display, edit, style == RuleCellStyle.Icons, compact);
    }

    /// <summary>
    /// Returns the resource names that stand for more than one ID in a cell. Two different resource IDs with the same name
    /// in one cell (removed and added after a move to another resource group, or kept and added) keep their readable form,
    /// so the cell shows what differs.
    /// </summary>
    /// <param name="values">The values of the cell.</param>
    /// <param name="displays">Their formatted forms.</param>
    /// <returns>The names.</returns>
    private static HashSet<string> AmbiguousNames(List<string> values, List<Reporting.Values.DisplayValue?> displays)
        => values.Select((value, index) => (Value: value, Name: ValuePopovers.CompactName(value, displays[index])))
            .Where(item => item.Name is not null)
            .GroupBy(item => item.Name!, StringComparer.Ordinal)
            .Where(group => group.Select(item => item.Value).Distinct(StringComparer.Ordinal).Count() > 1)
            .Select(group => group.Key)
            .ToHashSet(StringComparer.Ordinal);

    /// <summary>
    /// Returns the formatted form of a cell value, or <c>null</c> for a masked value, which is never formatted (R7).
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="change">The resource.</param>
    /// <param name="cell">The cell.</param>
    /// <param name="attribute">The value's attribute.</param>
    /// <param name="value">The value.</param>
    /// <returns>The formatted value, or <c>null</c>.</returns>
    private static Reporting.Values.DisplayValue? Format(HtmlReportContext context, ResourceChangeModel change, ElementCell cell, string attribute, string value)
        => ElementTableBuilder.IsMasked(value) ? null : context.Values.Format(change, cell.Column.FormatAs ?? attribute, value);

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
        => WriteItem(context, attributePath, value, ElementTableBuilder.IsMasked(value) ? null : context.Values.Format(change, attributePath, value), edit, iconOnly: false, compact: false);

    /// <summary>
    /// Writes one formatted value; a masked value only as its placeholder.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="attributePath">The attribute path, which decides whether the value is a port.</param>
    /// <param name="value">The value from the masked state.</param>
    /// <param name="display">The formatted value, or <c>null</c>.</param>
    /// <param name="edit">The wrapping element: <c>del</c>, <c>ins</c> or <c>null</c>.</param>
    /// <param name="iconOnly">Whether a value with an icon shows only the icon, with the value as its accessible name.</param>
    /// <param name="compact">Whether an Azure resource ID shows as one chip with its details in a popover.</param>
    private static void WriteItem(HtmlReportContext context, string attributePath, string value, Reporting.Values.DisplayValue? display, string? edit, bool iconOnly, bool compact)
    {
        if (ElementTableBuilder.IsMasked(value))
        {
            ValueView.WriteScalar(context.Writer, Reporting.Masking.SensitiveValueTokens.Placeholder, isSensitive: true, edit);
            return;
        }

        if (iconOnly && SplitIcon(display) is var (icon, name))
        {
            Icon(context.Writer, icon, name, edit);
            return;
        }

        if (compact && context.Popovers.TryWriteCompact(context.Writer, value, display, edit))
        {
            return;
        }

        var ports = WellKnownPorts.IsPortAttribute(attributePath) ? context.Ports : null;
        ValueView.WriteValue(context.Writer, display, value, isSensitive: false, edit, context.Popovers, ports);
    }

    /// <summary>
    /// Splits a formatted value of one code part into its leading icon and its text (<c>⬇️ Inbound</c>).
    /// </summary>
    /// <param name="display">The formatted value.</param>
    /// <returns>The icon and the text, or <c>null</c> when the value has no leading icon.</returns>
    private static (string Icon, string Name)? SplitIcon(Reporting.Values.DisplayValue? display)
    {
        if (display?.Parts is not [{ Kind: Reporting.Values.DisplayPartKind.Code, Text: var text }] || display.Identities.Count > 0)
        {
            return null;
        }

        var space = text.AsSpan().IndexOfAny(' ', '\u00A0');
        return space > 0 && space < text.Length - 1 && !char.IsLetterOrDigit(text, 0) ? (text[..space], text[(space + 1)..]) : null;
    }

    /// <summary>
    /// Writes an icon with a name: the name is its accessible name and its tooltip, so the icon never stands alone (R11).
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="icon">The icon.</param>
    /// <param name="name">The name.</param>
    /// <param name="edit">The wrapping element: <c>del</c>, <c>ins</c> or <c>null</c>.</param>
    private static void Icon(HtmlWriter html, string icon, string name, string? edit)
    {
        if (edit is not null)
        {
            html.Start(edit);
        }

        html.Start("span").Attribute("role", "img").Attribute("aria-label", name).Attribute("title", name).Text(icon).End();
        if (edit is not null)
        {
            html.End();
        }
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
    /// Returns the icon of a row change; its word is the accessible name and tooltip (R11).
    /// </summary>
    /// <param name="change">The row change.</param>
    /// <returns>The icon.</returns>
    internal static string ChangeIcon(ElementRowChange change) => change switch
    {
        ElementRowChange.Added => ActionIcons.Add,
        ElementRowChange.Removed => ActionIcons.Delete,
        ElementRowChange.Changed => ActionIcons.Update,
        _ => ActionIcons.Unchanged,
    };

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
