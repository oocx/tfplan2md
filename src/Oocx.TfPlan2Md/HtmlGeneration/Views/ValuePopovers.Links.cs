using Oocx.TfPlan2Md.HtmlGeneration.Previews;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// The values that lead to another resource: references known only after apply, IDs and names. They open the resource's
/// preview when it is in the plan.
/// </summary>
internal sealed partial class ValuePopovers
{
    /// <summary>
    /// Writes a value that is known only after apply and references a resource as a compact chip: the reference's short
    /// name (<c>⏳ new_a</c>), whose popover holds the whole reference (171 second round of preview feedback, item 3).
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="reference">The reference, such as <c>azurerm_ip_group.new_a</c>.</param>
    /// <param name="displayName">The display name of the referenced resource, or <c>null</c> for its Terraform name.</param>
    /// <returns><c>true</c> when the chip was written; <c>false</c> outside a resource.</returns>
    internal bool TryWriteUnknown(HtmlWriter html, string reference, string? displayName = null)
    {
        if (!_frames.TryPeek(out var frame))
        {
            return false;
        }

        if (previews?.ByReference(frame.Change, reference) is { } preview)
        {
            preview.AddReference(reference);
            WriteUnknownChip(html, preview.Id, displayName ?? KnownAfterApplyChip.ShortName(reference));
            return true;
        }

        var entry = frame.Unknowns.Find(candidate => string.Equals(candidate.Value, reference, StringComparison.Ordinal));
        if (entry is null)
        {
            entry = new ResourceIdEntry(reference, ids.Next("kaa"))
            {
                Name = KnownAfterApplyChip.ShortName(reference),
            };
            frame.Unknowns.Add(entry);
        }

        if (displayName is not null)
        {
            entry.Name = displayName;
        }

        WriteUnknownChip(html, entry.Id, entry.Name!);
        return true;
    }

    /// <summary>
    /// Writes the chip of a value that is known only after apply.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="popoverId">The id of the popover with the whole reference.</param>
    /// <param name="name">The name of the referenced resource.</param>
    private static void WriteUnknownChip(HtmlWriter html, string popoverId, string name)
    {
        var text = KnownAfterApplyChip.Icon + "\u00A0" + name;
        Invoker(html, popoverId, name + ", known after apply, show reference");
        html.StartCode(text).Attribute("data-kind", "unknown").Text(text).End().End();
    }

    /// <summary>
    /// Writes a value that is the ID of another resource of the plan, or its name when the attribute's configuration
    /// references it, as a button that opens the resource's preview.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="path">The attribute path, or <c>null</c> to look only for an ID.</param>
    /// <param name="value">The value, never a masked one.</param>
    /// <param name="display">The formatted value, or <c>null</c>. One that opens a popover itself is left alone.</param>
    /// <param name="edit">The wrapping element: <c>del</c>, <c>ins</c> or <c>null</c>.</param>
    /// <returns><c>true</c> when the value was written.</returns>
    internal bool TryWriteLink(HtmlWriter html, string? path, string? value, DisplayValue? display, string? edit)
    {
        if (previews is null || string.IsNullOrEmpty(value) || KnownAfterApplyChip.Is(value) || !_frames.TryPeek(out var frame)
            || (display is not null && !ShowsWhole(display, value)))
        {
            return false;
        }

        var preview = previews.ById(frame.Change, value);
        if (preview is null && path is not null && frame.Change is not null)
        {
            preview = previews.ByName(frame.Change, path, value);
        }

        if (preview is null)
        {
            return false;
        }

        if (edit is not null)
        {
            html.Start(edit);
        }

        // The value names the button, and it is complete, so the preview need not repeat it.
        Invoker(html, preview.Id, label: null);
        if (display is null)
        {
            html.Code(value);
        }
        else
        {
            ValueView.WriteParts(html, display);
        }

        html.End();
        if (edit is not null)
        {
            html.End();
        }

        return true;
    }

    /// <summary>
    /// Returns whether a formatted value still shows the whole value and opens no popover itself, such as
    /// <c>👤 7c9e…</c> or the same with <c>(User)</c> after it.
    /// </summary>
    /// <param name="display">The formatted value.</param>
    /// <param name="value">The value.</param>
    /// <returns><c>true</c> when one code part holds the value and no part names an identity.</returns>
    private static bool ShowsWhole(DisplayValue display, string value)
        => display.Parts.All(part => part.Identity is null)
            && display.Parts.Where(part => part.Kind == DisplayPartKind.Code).ToList() is [var code]
            && code.Text.Contains(value, StringComparison.Ordinal);
}
