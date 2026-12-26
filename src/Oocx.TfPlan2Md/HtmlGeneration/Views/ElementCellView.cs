using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Masking;
using Oocx.TfPlan2Md.Reporting.Tables;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Writes the values of one cell of an <see cref="ElementTable"/>: formatted values, removed and added ones marked, links
/// to large values, and placeholders for masked ones, which are never formatted (R7).
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/architecture.md (§3.3 provider views, §3.5.2 markup).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Writes a rule cell with the shared value, popover and port views (docs/features/171-html-output/).")]
internal static class ElementCellView
{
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

        // One value needs no list: a plain block takes a third of the bytes (R8) and is not announced as a list of one.
        var asList = items.Count + large.Count > 1 || label is not null;
        if (asList)
        {
            context.Writer.Start("ul", "collection");
        }
        else
        {
            context.Writer.Start("div");
        }

        if (label is not null)
        {
            context.Writer.Attribute("data-part", label);
        }

        for (var index = 0; index < items.Count; index++)
        {
            WriteListItem(context.Writer, asList, () => WriteCellItem(context, change, cell.Column, items[index], displays[index], ambiguous, style, OtherSide(items, items[index])));
        }

        foreach (var largeRow in large)
        {
            WriteListItem(context.Writer, asList, () => AttributeCellView.WriteLargeLink(context, largeRow));
        }

        context.Writer.End();
        return true;
    }

    /// <summary>
    /// Writes a value as an item of the cell's list, or as it is when the cell has no list.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="asList">Whether the cell writes a list.</param>
    /// <param name="write">Writes the value.</param>
    private static void WriteListItem(HtmlWriter html, bool asList, Action write)
    {
        if (asList)
        {
            html.Start("li");
        }

        write();
        if (asList)
        {
            html.End();
        }
    }

    /// <summary>
    /// Writes one value of a cell.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="change">The resource.</param>
    /// <param name="column">The column.</param>
    /// <param name="item">The value with its attribute and how it changed.</param>
    /// <param name="display">Its formatted form, or <c>null</c>.</param>
    /// <param name="ambiguous">The resource names that stand for more than one ID in the cell.</param>
    /// <param name="style">How the values are shown.</param>
    /// <param name="other">The value on the other side of the change, or <c>null</c>.</param>
    private static void WriteCellItem(HtmlReportContext context, ResourceChangeModel change, ElementColumn column, CellItem item, DisplayValue? display, HashSet<string> ambiguous, RuleCellStyle style, string? other)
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
        WriteItem(context, change, column.FormatAs ?? attribute, value, display, edit, style == RuleCellStyle.Icons, compact, other);
    }

    /// <summary>
    /// Returns the value a removed or added value is compared with: the only one on the other side, when both sides have
    /// one changed value that the report shows.
    /// </summary>
    /// <param name="items">The values of the cell.</param>
    /// <param name="item">The value.</param>
    /// <returns>The other value, or <c>null</c>.</returns>
    private static string? OtherSide(List<CellItem> items, CellItem item)
        => item.Edit is not null && items.Count(candidate => candidate.Edit is not null) == 2
            && items.Find(candidate => candidate.Edit is not null && candidate.Edit != item.Edit) is { Unknown: false } other && !ElementState.IsMasked(other.Value)
                ? other.Value
                : null;

    /// <summary>
    /// Returns the resource names that stand for more than one ID in a cell. Two different resource IDs with the same name
    /// in one cell (removed and added after a move to another resource group, or kept and added) keep their readable form,
    /// so the cell shows what differs.
    /// </summary>
    /// <param name="values">The values of the cell.</param>
    /// <param name="displays">Their formatted forms.</param>
    /// <returns>The names.</returns>
    private static HashSet<string> AmbiguousNames(List<string> values, List<DisplayValue?> displays)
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
    private static DisplayValue? Format(HtmlReportContext context, ResourceChangeModel change, ElementCell cell, string attribute, string value)
        => ElementState.IsMasked(value) ? null : context.Values.Format(change, cell.Column.FormatAs ?? attribute, value);

    /// <summary>
    /// Returns the values of a cell: one side, or the removed values then the after values with the added ones marked.
    /// The comparison covers the whole cell, so a value that moves between the attributes of one column (an NSG rule's
    /// <c>source_port_range</c> to <c>source_port_ranges</c>) stays unmarked.
    /// </summary>
    /// <param name="cell">The cell.</param>
    /// <param name="useBefore">Whether a one-sided cell shows the before side.</param>
    /// <param name="compare">Whether to mark removed and added values.</param>
    /// <returns>The values with their attribute, wrapping element and whether they are known only after apply.</returns>
    private static List<CellItem> CellItems(ElementCell cell, bool useBefore, bool compare)
    {
        var before = cell.Parts.SelectMany(part => part.Before.Select(value => new CellItem(part.Attribute, value, null, false))).ToList();
        var after = cell.Parts.SelectMany(part => part.After.Select(value => new CellItem(part.Attribute, value, null, false))).ToList();
        var unknown = useBefore ? [] : cell.Parts.SelectMany(part => part.Unknown.Select(value => new CellItem(part.Attribute, value, null, true))).ToList();
        if (!compare)
        {
            return [.. useBefore ? before : after, .. unknown];
        }

        var items = new List<CellItem>();
        var remaining = after.ConvertAll(item => item.Value);
        items.AddRange(before.Where(item => !remaining.Remove(item.Value)).Select(item => item with { Edit = "del" }));
        var kept = before.ConvertAll(item => item.Value);
        items.AddRange(after.Select(item => kept.Remove(item.Value) ? item : item with { Edit = "ins" }));
        items.AddRange(unknown.Select(item => item with { Edit = "ins" }));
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
        => WriteItem(context, change, attributePath, value, ElementState.IsMasked(value) ? null : context.Values.Format(change, attributePath, value), edit, iconOnly: false, compact: false);

    /// <summary>
    /// Writes one formatted value; a masked value only as its placeholder.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="change">The resource.</param>
    /// <param name="attributePath">The attribute path, which decides how the value is explained.</param>
    /// <param name="value">The value from the masked state.</param>
    /// <param name="display">The formatted value, or <c>null</c>.</param>
    /// <param name="edit">The wrapping element: <c>del</c>, <c>ins</c> or <c>null</c>.</param>
    /// <param name="iconOnly">Whether a value with an icon shows only the icon, with the value as its accessible name.</param>
    /// <param name="compact">Whether an Azure resource ID shows as one chip with its details in a popover.</param>
    /// <param name="other">The value on the other side of the change, or <c>null</c>.</param>
    private static void WriteItem(HtmlReportContext context, ResourceChangeModel change, string attributePath, string value, DisplayValue? display, string? edit, bool iconOnly, bool compact, string? other = null)
    {
        if (ElementState.IsMasked(value))
        {
            ValueView.WriteScalar(context.Writer, SensitiveValueTokens.Placeholder, isSensitive: true, edit);
            return;
        }

        if (iconOnly && SplitIcon(display) is var (icon, name))
        {
            ElementChangeIcon.Write(context.Writer, icon, name, edit);
            return;
        }

        if (compact && context.Popovers.TryWriteCompact(context.Writer, value, display, edit))
        {
            return;
        }

        var explanation = context.Explain(change, attributePath).Find(value, other, beforeSide: edit == "del");
        ValueView.WriteValue(context.Writer, display, value, isSensitive: false, edit, context.Popovers, explanation);
    }

    /// <summary>
    /// Splits a formatted value of one code part into its leading icon and its text (<c>⬇️ Inbound</c>).
    /// </summary>
    /// <param name="display">The formatted value.</param>
    /// <returns>The icon and the text, or <c>null</c> when the value has no leading icon.</returns>
    private static (string Icon, string Name)? SplitIcon(DisplayValue? display)
    {
        if (display?.Parts is not [{ Kind: DisplayPartKind.Code, Text: var text }] || display.Identities.Count > 0)
        {
            return null;
        }

        var space = text.AsSpan().IndexOfAny(' ', '\u00A0');
        return space > 0 && space < text.Length - 1 && !char.IsLetterOrDigit(text, 0) ? (text[..space], text[(space + 1)..]) : null;
    }

    /// <summary>
    /// One value of a cell.
    /// </summary>
    /// <param name="Attribute">The value's attribute.</param>
    /// <param name="Value">The value.</param>
    /// <param name="Edit">The wrapping element: <c>del</c>, <c>ins</c> or <c>null</c>.</param>
    /// <param name="Unknown">Whether the value is known only after apply.</param>
    private sealed record CellItem(string Attribute, string Value, string? Edit, bool Unknown);
}
