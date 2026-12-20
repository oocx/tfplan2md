using Oocx.TfPlan2Md.HtmlGeneration.Views;

namespace Oocx.TfPlan2Md.HtmlGeneration.Sections;

/// <summary>
/// Writes the resource changes: one section per module with its resources and outputs.
/// </summary>
/// <remarks>
/// Related feature: docs/features/046, 047, 097 (module grouping), docs/features/171-html-output/architecture.md (§3.5.2 markup).
/// </remarks>
internal static class ResourceChangesSection
{
    /// <summary>
    /// Writes the section, or nothing when the plan has no resource changes.
    /// </summary>
    /// <param name="context">The report context.</param>
    internal static void Write(HtmlReportContext context)
    {
        var modules = context.Model.ModuleChanges;
        if (modules.Count == 0)
        {
            return;
        }

        var html = context.Writer;
        html.Start("section", "changes").Attribute("aria-labelledby", "changes-heading");
        html.Heading(2, "changes-heading", "Resource changes");
        foreach (var module in modules)
        {
            var id = context.ModuleId(module);
            var headingId = context.ModuleHeadingId(module);
            html.Start("section", "module").Attribute("id", id).Attribute("aria-labelledby", headingId)
                .Attribute("data-fm", HtmlWriterExtensions.Number(context.Facets.ModuleSlot(module)));
            html.Start("h3").Attribute("id", headingId).Text("📦\u00A0Module ");
            if (string.IsNullOrWhiteSpace(module.ModuleAddress))
            {
                html.Text("root");
            }
            else
            {
                html.Code(module.ModuleAddress);
            }

            html.End();
            foreach (var change in module.Changes)
            {
                ResourceView.Write(context, change, headingLevel: 4);
            }

            OutputsSection.Write(context, module.Outputs, headingLevel: 4);
            html.End();
        }

        html.End();
    }
}
