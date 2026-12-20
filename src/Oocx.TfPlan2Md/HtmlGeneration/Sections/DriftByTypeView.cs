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
    /// <param name="html">The writer.</param>
    /// <param name="model">The review model.</param>
    internal static void Write(HtmlWriter html, ReportModel model)
    {
        var resourceTypes = model.Drift.Select(group => group.ResourceType)
            .Concat(model.CollectionDrift.Select(entry => entry.ResourceType))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal);
        foreach (var resourceType in resourceTypes)
        {
            foreach (var group in model.Drift.Where(group => string.Equals(group.ResourceType, resourceType, StringComparison.Ordinal)))
            {
                WriteScalarGroup(html, group);
            }

            foreach (var entry in model.CollectionDrift.Where(entry => string.Equals(entry.ResourceType, resourceType, StringComparison.Ordinal)))
            {
                DriftListView.WriteCollectionEntry(html, entry);
            }
        }
    }

    /// <summary>
    /// Writes a group of resources whose scalar attribute drifted the same way.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="group">The group.</param>
    private static void WriteScalarGroup(HtmlWriter html, DriftGroupModel group)
    {
        DriftSection.StartEntry(html, "scalar").Text($"🌀\u00A0{DriftListView.Count(group.Addresses.Count)} ").Code(group.ResourceType)
            .Text(DriftSection.Plural(group.Addresses.Count, " resource — ", " resources — ")).Code(group.AttributePath).Text(": ");
        DriftSection.Value(html, group.Before);
        html.Text(" → ");
        DriftSection.Value(html, group.After);
        html.End();
        WriteAddressList(html, group.Addresses);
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
