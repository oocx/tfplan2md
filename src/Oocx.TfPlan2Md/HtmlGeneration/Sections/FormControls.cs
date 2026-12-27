namespace Oocx.TfPlan2Md.HtmlGeneration.Sections;

/// <summary>
/// Writes the labelled form controls of the toolbar panels.
/// </summary>
/// <remarks>
/// Each control is wrapped in its <c>&lt;label&gt;</c>, so it has an accessible name without an id reference.
/// Related feature: docs/features/171-html-output/architecture.md (§3.5.1).
/// </remarks>
internal static class FormControls
{
    /// <summary>
    /// Writes a labelled checkbox.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="id">The checkbox id.</param>
    /// <param name="isChecked">Whether it starts checked.</param>
    /// <param name="label">The label text.</param>
    /// <param name="count">The count shown after the label, or <c>null</c>.</param>
    internal static void Checkbox(HtmlWriter html, string id, bool isChecked, string label, int? count)
    {
        html.Start("label");
        html.Void("input").Attribute("type", "checkbox").Attribute("id", id);
        if (isChecked)
        {
            html.Attribute("checked");
        }

        html.Text(" " + label);
        if (count is { } value)
        {
            html.Text(" (").Count(value).Text(")");
        }

        html.End();
    }

    /// <summary>
    /// Writes a fieldset of radios; the first starts checked.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="legend">The fieldset legend.</param>
    /// <param name="name">The radio group name.</param>
    /// <param name="ids">The radio ids.</param>
    /// <param name="labels">The radio labels, one per id.</param>
    internal static void Radios(HtmlWriter html, string legend, string name, string[] ids, string[] labels)
    {
        html.Start("fieldset").Element("legend", legend);
        for (var index = 0; index < ids.Length; index++)
        {
            html.Start("label");
            html.Void("input").Attribute("type", "radio").Attribute("name", name).Attribute("id", ids[index]);
            if (index == 0)
            {
                html.Attribute("checked");
            }

            html.Text(" " + labels[index]).End();
        }

        html.End();
    }
}
