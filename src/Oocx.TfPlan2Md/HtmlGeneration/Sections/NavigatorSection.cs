using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.HtmlGeneration.Sections;

/// <summary>
/// Writes the module and resource navigator: one entry per module with its change counts, and a deep link per resource.
/// </summary>
/// <remarks>
/// The navigator is plain links, so it works without scripts; the stylesheet highlights the section in view and draws
/// the symbols of the actions and severities. An entry leads with the resource's name, then its type, and marks its
/// findings; its tooltip is the full address.
/// Related feature: docs/features/171-html-output/specification.md (§2.5 module/resource navigator).
/// </remarks>
internal static class NavigatorSection
{
    /// <summary>
    /// Writes the navigator, or nothing when the plan has no resource changes.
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
        html.Start("nav", "navigator").Attribute("aria-labelledby", "navigator-heading");
        html.Heading(2, "navigator-heading", "Resources");
        html.Start("ol");
        var labels = new NavigatorLabels(modules.SelectMany(module => module.Changes).SelectMany(ResourceFacetKeys.WithMergedChildren));
        foreach (var module in modules)
        {
            var resources = module.Changes.SelectMany(ResourceFacetKeys.WithMergedChildren).ToList();
            html.Start("li").Attribute("data-fm", HtmlWriterExtensions.Number(context.Facets.ModuleSlot(module)));
            html.Start("details").Attribute("open");
            html.Start("summary");
            html.Start("a").Attribute("href", "#" + context.ModuleId(module));
            WriteBreakableAddress(html, ModuleLabel(module.ModuleAddress));
            html.End();
            NavigatorCounts.Write(html, resources, NavigatorFindings.Distinct(resources));
            html.End();
            WriteEntries(context, labels, module.Changes);
            html.End();
            html.End();
        }

        html.End();
        html.End();
    }

    /// <summary>
    /// Writes one link per resource, with the child resources merged into a resource nested below it.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="labels">The entry labels.</param>
    /// <param name="changes">The resources.</param>
    private static void WriteEntries(HtmlReportContext context, NavigatorLabels labels, IReadOnlyList<ResourceChangeModel> changes)
    {
        var html = context.Writer;
        html.Start("ol");
        foreach (var change in changes)
        {
            html.Start("li").Attribute("data-action", change.Action);
            ResourceFacetKeys.WriteAttributes(html, context.Facets, change);
            var (name, type) = labels.Of(change);
            html.Start("a").Attribute("href", "#" + context.ResourceId(change)).Attribute("title", change.ModuleRelativeHeadingScope);
            html.Start("span").Element("em", name).Text(" ");
            if (type.Length > 0)
            {
                html.Element("small", type);
            }

            html.End();
            NavigatorFindings.Write(html, change.CodeAnalysisFindings);
            html.End();
            if (change.MergedChildResources.Count > 0)
            {
                WriteEntries(context, labels, change.MergedChildResources);
            }

            html.End();
        }

        html.End();
    }

    /// <summary>
    /// Writes an address with a line-break opportunity after each dot, so a long address in the narrow navigator wraps
    /// between its parts instead of inside a name.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="address">The address.</param>
    private static void WriteBreakableAddress(HtmlWriter html, string address)
    {
        var parts = address.Split('.');
        for (var index = 0; index < parts.Length; index++)
        {
            if (index > 0)
            {
                html.Text(".").Void("wbr");
            }

            html.Text(parts[index]);
        }
    }

    /// <summary>
    /// Returns the label of a module: <c>root</c> or its address.
    /// </summary>
    /// <param name="moduleAddress">The module address, empty for the root module.</param>
    /// <returns>The label.</returns>
    internal static string ModuleLabel(string moduleAddress)
        => string.IsNullOrWhiteSpace(moduleAddress) ? "root" : moduleAddress;
}
