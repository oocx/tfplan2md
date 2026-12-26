using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.HtmlGeneration.Sections;

/// <summary>
/// Writes the scalar and collection drift entries grouped by resource type: within a type scalar groups first, then
/// collection entries by address, as in the markdown report.
/// </summary>
/// <remarks>
/// Related feature: docs/features/145-drift-rendering, 148 (collection drift).
/// </remarks>
internal static class DriftByTypeView
{
    /// <summary>
    /// Writes the entries.
    /// </summary>
    /// <param name="context">The report context.</param>
    internal static void Write(HtmlReportContext context)
    {
        var model = context.Model;
        var resourceTypes = model.Drift.Select(group => group.ResourceType)
            .Concat(model.CollectionDrift.Select(entry => entry.ResourceType))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal);
        foreach (var resourceType in resourceTypes)
        {
            foreach (var group in model.Drift.Where(group => string.Equals(group.ResourceType, resourceType, StringComparison.Ordinal)))
            {
                WriteScalarGroup(context, group);
            }

            foreach (var entry in model.CollectionDrift.Where(entry => string.Equals(entry.ResourceType, resourceType, StringComparison.Ordinal)))
            {
                CollectionDriftView.Write(context, entry);
            }
        }
    }

    /// <summary>
    /// Writes a group of resources whose scalar attribute drifted the same way.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="group">The group.</param>
    private static void WriteScalarGroup(HtmlReportContext context, DriftGroupModel group)
    {
        var html = context.Writer;
        var values = new DriftValues(context, group.ResourceType, [(group.AttributePath, group.Before), (group.AttributePath, group.After)]);
        DriftSection.StartEntry(html, "scalar").Text($"🌀\u00A0{DriftListView.Count(group.Addresses.Count)} ").Code(group.ResourceType)
            .Text(DriftSection.Plural(group.Addresses.Count, " resource — ", " resources — ")).Code(group.AttributePath).Text(": ");
        values.Write(group.AttributePath, group.Before, inSummary: true);
        html.Text(" → ");
        values.Write(group.AttributePath, group.After, inSummary: true);
        html.End();
        WriteAddressList(html, group.Addresses);
        values.End();
        html.End();
    }

    /// <summary>
    /// Writes a list of resource addresses.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="addresses">The addresses.</param>
    private static void WriteAddressList(HtmlWriter html, IReadOnlyList<string> addresses)
    {
        html.Start("ul");
        foreach (var address in addresses)
        {
            html.Start("li").Code(address).End();
        }

        html.End();
    }
}
