using Oocx.TfPlan2Md.HtmlGeneration.Explanations;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Writes an explained value and the popover that explains it.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 10).
/// </remarks>
internal static class ExplanationView
{
    /// <summary>
    /// Writes a value as a button that opens its explanation.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="explanation">The explanation.</param>
    /// <param name="value">The value.</param>
    /// <param name="display">The formatted value, such as <c>🔌 443</c>, or <c>null</c> to show the value as it is.</param>
    /// <param name="edit">The wrapping element: <c>del</c>, <c>ins</c> or <c>null</c> for none.</param>
    internal static void WriteInvoker(HtmlWriter html, ValueExplanation explanation, string value, DisplayValue? display, string? edit)
    {
        if (edit is not null)
        {
            html.Start(edit);
        }

        // The value names the button, and the browser announces the popover as its description.
        ValuePopovers.Invoker(html, explanation.Id, explanation.Port is null ? null : value + ", explain port");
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
    }

    /// <summary>
    /// Writes the popover of an explanation.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="explanation">The explanation.</param>
    internal static void WritePopover(HtmlWriter html, ValueExplanation explanation)
    {
        html.Start("div", explanation.Sides.Any(side => side.Address is not null) ? "value-popover net-popover" : "value-popover");
        if (AddressPopoverView.GroupLabel(explanation) is { } label)
        {
            // A script adds a copy button to the ID. A tooltip cannot hold one, and a hint would close too early to use it.
            html.Attribute("popover").Attribute("id", explanation.Id).Attribute("role", "group").Attribute("aria-label", label);
        }
        else
        {
            html.Attribute("popover", "hint").Attribute("id", explanation.Id).Attribute("role", "tooltip");
        }

        if (explanation.Port is not null)
        {
            html.Attribute("aria-label", "Port " + explanation.Port);
        }

        if (explanation.Sides is [var before, var after])
        {
            WriteSide(html, before, "Before: ", after.Address);
            WriteSide(html, after, "After: ");
        }
        else
        {
            WriteSide(html, explanation.Sides[0], string.Empty);
        }

        foreach (var comparison in explanation.Comparison)
        {
            html.Element("p", comparison);
        }

        html.End();
    }

    /// <summary>
    /// Writes what one value means.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="side">The explained value.</param>
    /// <param name="label">The label of the side, or an empty text.</param>
    /// <param name="next">The address after this one in the same popover, or <c>null</c>.</param>
    private static void WriteSide(HtmlWriter html, ExplainedValue side, string label, ExplainedAddress? next = null)
    {
        foreach (var (ports, text) in side.Ports ?? [])
        {
            html.Start("p").Start("strong").Text(ports).End().Text(" " + text).End();
        }

        if (side.Descriptions.Count == 0 && side.Address is null)
        {
            return;
        }

        html.Start("p").Text(label).Start("strong").Text(side.Value).End().Text(side.Text.Length == 0 ? string.Empty : " " + side.Text).End();
        if (side.Address is { } address)
        {
            AddressPopoverView.Write(html, address, next);
        }

        foreach (var (_, description) in side.Descriptions)
        {
            if (description.Week is { } week)
            {
                WeekView.Write(html, week);
            }
        }
    }
}
