using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.HtmlGeneration.Sections;

/// <summary>
/// Writes the toolbar's view panel: a popover with the section, attribute, diff layout and theme options.
/// </summary>
/// <remarks>
/// The options are radios and checkboxes that the stylesheet reads with <c>:has()</c>.
/// Related feature: docs/features/171-html-output/specification.md (§2.5), architecture.md (§3.5.1).
/// </remarks>
internal static class ViewPanel
{
    /// <summary>
    /// Writes the view panel: sections open or closed, changed attributes only, the diff layout and the theme. None of
    /// it is remembered: the report cannot store anything in the PR Artifacts sandbox.
    /// </summary>
    /// <param name="context">The report context.</param>
    internal static void Write(HtmlReportContext context)
    {
        var html = context.Writer;
        html.Start("div").Attribute("popover").Attribute("id", ToolbarIds.ViewPanel);
        html.Element("h2", "View");
        FormControls.Radios(html, "Resource sections", "sections", ToolbarIds.Sections, ["As rendered", "Expand all", "Collapse all"]);
        if (HasUnchangedRows(context.Model))
        {
            html.Start("fieldset").Element("legend", "Attributes");
            FormControls.Checkbox(html, ToolbarIds.ChangedOnly, isChecked: false, "Changed attributes only", count: null);
            html.End();
        }

        FormControls.Radios(html, "Large value changes", "diff", ToolbarIds.DiffLayouts, ["Inline", "Side by side"]);
        FormControls.Radios(html, "Theme", "theme", ToolbarIds.Themes, ["Auto", "Light", "Dark"]);
        html.Element("p", "Print (Ctrl+P) opens every section and prints all resources, whatever the filters.");
        html.Start("p").Attribute("id", ToolbarIds.KeyboardHelp).Attribute("hidden")
            .Text("Keys: ").Start("kbd").Text("j").End().Text(" / ").Start("kbd").Text("k").End().Text(" next or previous resource, ")
            .Start("kbd").Text("e").End().Text(" open or close it, ").Start("kbd").Text("/").End().Text(" search.").End();
        html.End();
    }

    /// <summary>
    /// Checks whether any attribute table has an unchanged row, which the "changed attributes only" option hides.
    /// </summary>
    /// <param name="model">The review model.</param>
    /// <returns><c>true</c> when the run kept unchanged values (<c>--show-unchanged-values</c>) and some exist.</returns>
    private static bool HasUnchangedRows(ReportModel model)
        => model.ShowUnchangedValues && model.ModuleChanges
            .SelectMany(module => module.Changes.SelectMany(ResourceFacetKeys.WithMergedChildren))
            .Any(change => change.AttributeChanges.Concat(change.MergedInlineAttributeChanges).Concat(change.SecondaryAttributeChanges)
                .Any(row => row.IsUnchanged));
}
