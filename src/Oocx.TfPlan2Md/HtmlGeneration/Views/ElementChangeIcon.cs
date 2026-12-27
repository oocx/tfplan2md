using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Tables;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// The icon and the word of a row change, and icons that carry their word as accessible name.
/// </summary>
internal static class ElementChangeIcon
{
    /// <summary>
    /// Writes an icon with a name: the name is its accessible name and its tooltip, so the icon never stands alone (R11).
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="icon">The icon.</param>
    /// <param name="name">The name.</param>
    /// <param name="edit">The wrapping element: <c>del</c>, <c>ins</c> or <c>null</c>.</param>
    internal static void Write(HtmlWriter html, string icon, string name, string? edit)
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
    internal static string Word(ElementRowChange change) => change switch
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
    internal static string Of(ElementRowChange change) => change switch
    {
        ElementRowChange.Added => ActionIcons.Add,
        ElementRowChange.Removed => ActionIcons.Delete,
        ElementRowChange.Changed => ActionIcons.Update,
        _ => ActionIcons.Unchanged,
    };
}
