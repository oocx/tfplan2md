namespace Oocx.TfPlan2Md.HtmlGeneration.Sections;

/// <summary>
/// Writes the toolbar's filter panel: a popover with one checkbox per action group, findings, same change, module, provider and resource type.
/// </summary>
/// <remarks>
/// The stylesheet hides what an unchecked box names (§3.5.1); "Show all" is a reset button, so it needs no script either.
/// Related feature: docs/features/171-html-output/specification.md (§2.5 filters).
/// </remarks>
internal static class FilterPanel
{
    /// <summary>
    /// Writes the filter panel: one checkbox per action group, findings, same change, module, provider and type.
    /// </summary>
    /// <param name="context">The report context.</param>
    internal static void Write(HtmlReportContext context)
    {
        var html = context.Writer;
        var facets = context.Facets;
        html.Start("div").Attribute("popover").Attribute("id", ToolbarIds.FiltersPanel);
        html.Start("form");
        html.Element("h2", "Filters");
        html.Start("fieldset").Element("legend", "Action");
        foreach (var action in facets.Actions)
        {
            var label = action.Label == ResourceFacetKeys.OtherActions ? "⏺️\u00A0No change or other" : ActionLabels.Label(action.Label);
            FormControls.Checkbox(html, ToolbarIds.Action(action.Label), isChecked: true, label, action.Count);
        }

        html.End();
        if (facets.WithFindings > 0)
        {
            html.Start("fieldset").Element("legend", "Findings");
            FormControls.Checkbox(html, ToolbarIds.FindingsOnly, isChecked: false, "Only resources with findings", facets.WithFindings);
            html.End();
        }

        if (facets.WithSameChange > 0)
        {
            html.Start("fieldset").Element("legend", "Same change");
            FormControls.Checkbox(html, ToolbarIds.HideSame, isChecked: false, "Hide resources with the same change", facets.WithSameChange);
            html.End();
        }

        WriteSlots(html, "Module", "fm", facets.Modules);
        WriteSlots(html, "Provider", "fp", facets.Providers);
        WriteSlots(html, "Resource type", "ft", facets.Types);
        html.Start("button").Attribute("type", "reset").Text("Show all").End();
        html.End();
        html.End();
    }

    /// <summary>
    /// Writes one fieldset of slot checkboxes, unless the facet has a single value, which leaves nothing to filter.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="legend">The fieldset legend.</param>
    /// <param name="prefix">The slot id prefix.</param>
    /// <param name="values">The facet's entries.</param>
    private static void WriteSlots(HtmlWriter html, string legend, string prefix, IReadOnlyList<FacetValue> values)
    {
        if (values.Count < 2)
        {
            return;
        }

        html.Start("fieldset").Element("legend", legend);
        foreach (var value in values)
        {
            html.Start("label");
            html.Void("input").Attribute("type", "checkbox").Attribute("id", ToolbarIds.Slot(prefix, value.Slot)).Attribute("checked");
            html.Text(" ").Code(value.Label).Text(" (").Count(value.Count).Text(")");
            html.End();
        }

        html.End();
    }
}
