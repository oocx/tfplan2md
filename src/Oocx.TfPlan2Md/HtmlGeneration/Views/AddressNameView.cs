using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Writes the name of an address.
/// Related feature: docs/features/171-html-output/specification-network-names.md (§5).
/// </summary>
internal static class AddressNameView
{
    /// <summary>
    /// Writes the name next to its address, or below it in a narrow column.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="name">The name, or <c>null</c>.</param>
    internal static void Write(HtmlWriter html, string? name)
    {
        if (name is not null)
        {
            html.Start("small", "net-name").Text(name).End();
        }
    }

    /// <summary>
    /// Writes the name as a part of a sentence.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="name">The name, or <c>null</c>.</param>
    internal static void WriteInline(HtmlWriter html, string? name)
    {
        if (name is not null)
        {
            html.Text(" (").Start("span", "net-name").Text(name).End().Text(")");
        }
    }

    /// <summary>
    /// Turns the names of a value into text, for a line without a second style.
    /// </summary>
    /// <param name="display">The value.</param>
    /// <returns>The value with its names in brackets.</returns>
    internal static DisplayValue InLine(DisplayValue display)
        => !display.Parts.Any(part => part.AddressName is not null)
            ? display
            : new DisplayValue(display.Parts.SelectMany(part => part.AddressName is { } name ? new[] { part with { AddressName = null }, DisplayPart.Plain($" ({name})") } : [part]).ToList());
}
