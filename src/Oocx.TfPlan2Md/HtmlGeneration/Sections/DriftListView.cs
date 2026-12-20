using System.Globalization;
using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.HtmlGeneration.Sections;

/// <summary>
/// Writes the drift entries that list values per resource: drifted collections, likely read-back drift and drift removed by ignore rules.
/// </summary>
/// <remarks>
/// Related feature: docs/features/148 (collection drift), 166-drift-noise-reduction (read-back groups, ignore rules).
/// </remarks>
internal static class DriftListView
{
    /// <summary>
    /// Writes the drifted primitive collections of one resource.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="entry">The entry.</param>
    internal static void WriteCollectionEntry(HtmlWriter html, CollectionDriftModel entry)
    {
        DriftSection.StartEntry(html, "collection").Text("🌀\u00A0").Code(entry.ResourceType).Text(" ").Code(entry.Address)
            .Text($" — {Count(entry.Paths.Count)} changed {DriftSection.Plural(entry.Paths.Count, "collection", "collections")}").End();
        html.Start("dl");
        foreach (var path in entry.Paths)
        {
            html.Start("dt").Code(path.Path).End();
            html.Start("dd");
            var attribute = new AttributeChangeModel { Name = path.Path, Collection = path.Collection, IsSensitive = path.Collection.BeforeState == CollectionState.Masked };
            html.Text("Before: ");
            ValueView.WriteCollection(html, attribute, beforeSide: true, withMarkers: true);
            html.Text("After: ");
            ValueView.WriteCollection(html, attribute, beforeSide: false, withMarkers: true);
            html.End();
        }

        html.End();
        html.End();
    }

    /// <summary>
    /// Writes a group of resources whose attribute went from no value to a value, likely a provider read-back.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="group">The group.</param>
    internal static void WriteReadBackGroup(HtmlWriter html, ReadBackDriftGroupModel group)
    {
        var count = group.Entries.Count;
        DriftSection.StartEntry(html, "read-back").Text($"📖\u00A0{Count(count)} ").Code(group.ResourceType).Text(DriftSection.Plural(count, " resource — ", " resources — "))
            .Code(group.AttributePath).Text(": no value → set, likely provider read-back").End();
        html.Start("ul");
        foreach (var entry in group.Entries)
        {
            html.Start("li").Code(entry.Address).Text(": ");
            DriftSection.Value(html, entry.After);
            html.End();
        }

        html.End();
        html.End();
    }

    /// <summary>
    /// Writes the note about drift removed by ignore rules.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="ignored">The ignored drift.</param>
    internal static void WriteIgnored(HtmlWriter html, IgnoredDriftModel ignored)
    {
        DriftSection.StartEntry(html, "ignored").Text($"🔕\u00A0{Count(ignored.ResourceCount)} {DriftSection.Plural(ignored.ResourceCount, "resource", "resources")} with ignored drift").End();
        html.Start("ul");
        foreach (var rule in ignored.Rules)
        {
            html.Start("li").Code(rule.Rule).Text($" — {Count(rule.Addresses.Count)} {DriftSection.Plural(rule.Addresses.Count, "resource", "resources")}: ");
            for (var index = 0; index < rule.Addresses.Count; index++)
            {
                html.Text(index == 0 ? string.Empty : ", ").Code(rule.Addresses[index]);
            }

            html.End();
        }

        html.End();
        html.End();
    }

    /// <summary>
    /// Formats a count.
    /// </summary>
    /// <param name="count">The count.</param>
    /// <returns>The text.</returns>
    internal static string Count(int count) => count.ToString(CultureInfo.InvariantCulture);
}
