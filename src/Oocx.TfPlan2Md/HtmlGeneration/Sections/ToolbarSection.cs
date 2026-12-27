using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.HtmlGeneration.Sections;

/// <summary>
/// Writes the sticky toolbar: the change counts, the live count of shown resources, the filter and view panels, and
/// the search field that the script shows. Before it comes the tally, a hidden list that the live count counts.
/// </summary>
/// <remarks>
/// Every control is a native form control, so the toolbar works with scripts blocked (R5). The stylesheet reacts to
/// the controls with <c>:has()</c>; nothing is removed from the document. The live count is a CSS counter: each tally
/// entry that a filter leaves visible increments it, and the toolbar shows it, because the tally comes first in
/// document order. The tally mirrors the navigator (modules, resources, merged children), so it counts what the
/// filters show whatever is open, closed or laid out.
/// Related feature: docs/features/171-html-output/specification.md (§2.5), architecture.md (§3.5.1).
/// </remarks>
internal static class ToolbarSection
{
    /// <summary>
    /// Writes the tally and the toolbar, when the report has resources.
    /// </summary>
    /// <param name="context">The report context.</param>
    internal static void Write(HtmlReportContext context)
    {
        if (context.Model.ModuleChanges.Count == 0)
        {
            return;
        }

        TallySection.Write(context);
        var html = context.Writer;
        html.Start("search", "toolbar").Attribute("aria-label", "Filters and view");
        html.Start("div");
        WriteTotals(context);
        html.Start("p");
        html.Start("strong").Attribute("data-slot", "shown").End();
        html.Text(" of ").Count(context.Facets.Total).Text(context.Facets.Total == 1 ? " resource shown" : " resources shown");
        html.End();
        html.Start("button").Attribute("type", "button").Attribute("popovertarget", ToolbarIds.FiltersPanel).Text("⚙️\u00A0Filters").End();
        html.Start("button").Attribute("type", "button").Attribute("popovertarget", ToolbarIds.ViewPanel).Text("👁️\u00A0View").End();
        html.Start("label").Attribute("hidden").Text("🔎\u00A0Search ");
        html.Void("input").Attribute("type", "search").Attribute("id", ToolbarIds.Search).Attribute("placeholder", context.Model.NetworkNames.IsEmpty ? "address or summary" : "address, summary or network")
            .Attribute("autocomplete", "off");
        html.End();
        FilterPanel.Write(context);
        ViewPanel.Write(context);
        html.End();
        html.End();
    }

    /// <summary>
    /// Writes the change counts of the summary, which stay in view while the page scrolls.
    /// </summary>
    /// <param name="context">The report context.</param>
    private static void WriteTotals(HtmlReportContext context)
    {
        var html = context.Writer;
        var summary = context.Model.Summary;
        html.Start("p").Start("a").Attribute("href", "#summary-heading").Text("Summary").End();
        foreach (var (action, count) in new[]
        {
            (TerraformActions.Delete, summary.ToDestroy.Count),
            (TerraformActions.Replace, summary.ToReplace.Count),
            (TerraformActions.ReplaceKeep, summary.ToReplaceKeep.Count),
            (TerraformActions.Update, summary.ToChange.Count),
            (TerraformActions.Create, summary.ToAdd.Count),
            (TerraformActions.Forget, summary.ToForget.Count),
        })
        {
            if (count > 0)
            {
                html.Text(" ").Start("span").Attribute("data-action", action).Attribute("title", ActionLabels.Word(action))
                    .Text(ActionLabels.Icon(action) + "\u00A0").Count(count).End();
            }
        }

        html.End();
    }

}
