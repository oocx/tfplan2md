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
    /// <summary>The attribute names whose values format like another attribute's, as in the markdown rule tables.</summary>
    private static readonly Dictionary<string, string> FormatAliases = new(StringComparer.Ordinal)
    {
        ["protocols"] = "protocol",
    };

    /// <summary>
    /// Writes a table.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="change">The resource.</param>
    /// <param name="table">The table.</param>
    /// <param name="caption">The caption, which also names the scroll region.</param>
    /// <param name="nameHeader">The header of the element name column.</param>
    internal static void Write(HtmlReportContext context, ResourceChangeModel change, ElementTable table, string caption, string nameHeader)
    {
        var html = context.Writer;
        var twoSided = change.Action is not (TerraformActions.Create or TerraformActions.Delete or TerraformActions.Forget);
        var rows = table.Visible(context.Model.ShowUnchangedValues || !twoSided);
        if (rows.Count == 0)
        {
            return;
        }

        html.Start("section", "rule-table").Attribute("aria-label", caption).Attribute("tabindex", "0");
        html.Start("table");
        html.Element("caption", caption);
        html.Start("thead").Start("tr");
        if (twoSided)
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
            if (twoSided)
            {
                html.Element("td", ChangeLabel(row.Change));
            }

            html.Start("th").Attribute("scope", "row");
            WriteItem(context, change, ElementTableBuilder.NameAttribute, row.Element.Name, edit: null);
            html.End();
            foreach (var cell in row.Cells)
            {
                html.Start("td");
                WriteCell(context, change, row, cell, twoSided);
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
        var items = new List<(string Attribute, string Value, string? Edit, bool Unknown)>();
        var useBefore = row.Change is ElementRowChange.Removed || (!twoSided && change.Action is TerraformActions.Delete or TerraformActions.Forget);
        foreach (var part in cell.Parts)
        {
            AddItems(items, part, useBefore, compare: twoSided && row.Change == ElementRowChange.Changed && part.IsChanged);
        }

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
                WriteItem(context, change, FormatName(attribute), value, edit);
            }

            context.Writer.End();
        }

        context.Writer.End();
    }

    /// <summary>
    /// Adds the values of one attribute of a cell: one side, or the removed values then the after values with the
    /// added ones marked.
    /// </summary>
    /// <param name="items">The cell's values.</param>
    /// <param name="part">The attribute's values.</param>
    /// <param name="useBefore">Whether a one-sided cell shows the before side.</param>
    /// <param name="compare">Whether to mark removed and added values.</param>
    private static void AddItems(List<(string Attribute, string Value, string? Edit, bool Unknown)> items, ElementCellPart part, bool useBefore, bool compare)
    {
        if (!compare)
        {
            items.AddRange((useBefore ? part.Before : part.After).Select(value => (part.Attribute, value, (string?)null, false)));
            if (!useBefore && part.UnknownAfter is { } unknownText)
            {
                items.Add((part.Attribute, unknownText, null, true));
            }

            return;
        }

        var remaining = part.After.ToList();
        items.AddRange(part.Before.Where(value => !remaining.Remove(value)).Select(value => (part.Attribute, value, (string?)"del", false)));
        var kept = part.Before.ToList();
        items.AddRange(part.After.Select(value => (part.Attribute, value, kept.Remove(value) ? null : (string?)"ins", false)));
        if (part.UnknownAfter is { } unknown)
        {
            items.Add((part.Attribute, unknown, "ins", true));
        }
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
    /// Returns the attribute name that selects the formatting of an element attribute: the attribute itself, as the
    /// markdown rule tables format it, or its singular for a list of protocols.
    /// </summary>
    /// <param name="attribute">The attribute, relative to the element.</param>
    /// <returns>The attribute name.</returns>
    private static string FormatName(string attribute)
        => FormatAliases.TryGetValue(attribute, out var alias) ? alias : attribute;

    /// <summary>
    /// Writes a column header.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="text">The header text.</param>
    private static void Header(HtmlWriter html, string text) => html.Start("th").Attribute("scope", "col").Text(text).End();
}
