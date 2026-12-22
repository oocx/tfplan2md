using System.Globalization;
using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.HtmlGeneration.Sections;

/// <summary>
/// Writes the drift entries that list resources: likely read-back drift and drift removed by ignore rules.
/// </summary>
/// <remarks>
/// Related feature: docs/features/166-drift-noise-reduction (read-back groups, ignore rules).
/// </remarks>
internal static class DriftListView
{
    /// <summary>
    /// Writes a group of resources whose attribute went from no value to a value, likely a provider read-back.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="group">The group.</param>
    internal static void WriteReadBackGroup(HtmlReportContext context, ReadBackDriftGroupModel group)
    {
        var html = context.Writer;
        var values = new DriftValues(context, group.ResourceType, group.Entries.Select(entry => (group.AttributePath, entry.After)));
        var count = group.Entries.Count;
        DriftSection.StartEntry(html, "read-back").Text($"📖\u00A0{Count(count)} ").Code(group.ResourceType).Text(DriftSection.Plural(count, " resource — ", " resources — "))
            .Code(group.AttributePath).Text(": no value → set, likely provider read-back").End();
        html.Start("ul");
        foreach (var entry in group.Entries)
        {
            html.Start("li").Code(entry.Address).Text(": ");
            values.Write(group.AttributePath, entry.After);
            html.End();
        }

        html.End();
        values.End();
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
