namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Explains the well-known ports of port attributes: the value becomes a button that opens a short explanation on
/// hover, keyboard focus or click. Each distinct value gets one popover, written once at the end of the report.
/// </summary>
/// <remarks>
/// The explanations come from <see cref="WellKnownPorts"/>, compiled into the binary (R6). Only shown values reach this
/// class: a masked value is never explained (R7).
/// Related feature: docs/features/171-html-output/specification.md (§2.5), architecture.md (§3.5.1).
/// </remarks>
internal sealed class PortPopovers(ElementIds ids)
{
    /// <summary>The popover of each explained value, in the order of first use.</summary>
    private readonly List<(string Value, IReadOnlyList<(string Ports, string Text)> Entries, string Id)> _popovers = [];

    /// <summary>
    /// Writes a port value whose well-known ports have an explanation as a button that opens it; writes nothing for any
    /// other value.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="value">The shown value of a port attribute, never a masked one.</param>
    /// <param name="display">The formatted value, such as <c>🔌 443</c>, or <c>null</c> to show the value as it is.</param>
    /// <param name="edit">The wrapping element: <c>del</c>, <c>ins</c> or <c>null</c> for none.</param>
    /// <returns><c>true</c> when the value was written.</returns>
    internal bool TryWrite(HtmlWriter html, string? value, Reporting.Values.DisplayValue? display, string? edit)
    {
        if (string.IsNullOrEmpty(value) || WellKnownPorts.Explain(value) is not { } entries)
        {
            return false;
        }

        var index = _popovers.FindIndex(entry => string.Equals(entry.Value, value, StringComparison.Ordinal));
        var id = index >= 0 ? _popovers[index].Id : ids.Create("pt", value);
        if (index < 0)
        {
            _popovers.Add((value, entries, id));
        }

        if (edit is not null)
        {
            html.Start(edit);
        }

        ValuePopovers.Invoker(html, id, value + ", explain port");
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
    /// Writes the popovers of every explained value. Call it once, after the last resource.
    /// </summary>
    /// <param name="html">The writer.</param>
    internal void WriteAll(HtmlWriter html)
    {
        foreach (var (value, entries, id) in _popovers)
        {
            html.Start("div", "value-popover").Attribute("popover", "hint").Attribute("id", id).Attribute("role", "tooltip")
                .Attribute("aria-label", "Port " + value);
            foreach (var (ports, text) in entries)
            {
                html.Start("p").Start("strong").Text(ports).End().Text(" " + text).End();
            }

            html.End();
        }
    }
}
