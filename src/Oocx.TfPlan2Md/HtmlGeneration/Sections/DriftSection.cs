using System.Globalization;
using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.HtmlGeneration.Sections;

/// <summary>
/// Writes drift detected outside Terraform, in the order of the markdown report: attention entries, scalar and
/// collection drift by resource type, groups that managed children account for, likely read-back drift, then the note
/// about ignored drift.
/// </summary>
/// <remarks>
/// Related feature: docs/features/145-drift-rendering, 148 (collection drift), 166-drift-noise-reduction.
/// </remarks>
internal static class DriftSection
{
    /// <summary>
    /// Writes the section, or nothing when there is no drift.
    /// </summary>
    /// <param name="context">The report context.</param>
    internal static void Write(HtmlReportContext context)
    {
        var model = context.Model;
        if (!model.HasDrift)
        {
            return;
        }

        var html = context.Writer;
        html.Start("section", "drift").Attribute("aria-labelledby", "drift-heading");
        html.Heading(2, "drift-heading", "🌀\u00A0Drift detected");
        foreach (var entry in model.AttentionDrift)
        {
            ClassifiedDriftView.WriteAttention(html, entry);
        }

        DriftByTypeView.Write(html, model);

        foreach (var group in model.MatchedDrift)
        {
            ClassifiedDriftView.WriteMatched(html, group);
        }

        foreach (var group in model.ReadBackDrift)
        {
            DriftListView.WriteReadBackGroup(html, group);
        }

        if (model.IgnoredDrift is { } ignored)
        {
            DriftListView.WriteIgnored(html, ignored);
        }

        html.End();
    }

    /// <summary>
    /// Returns the singular or the plural form for a count.
    /// </summary>
    /// <param name="count">The count.</param>
    /// <param name="singular">The singular form.</param>
    /// <param name="plural">The plural form.</param>
    /// <returns>The form.</returns>
    internal static string Plural(int count, string singular, string plural) => count == 1 ? singular : plural;

    /// <summary>
    /// Writes a drift value as code; a missing value reads "no value".
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="value">The value.</param>
    internal static void Value(HtmlWriter html, string? value)
    {
        if (value is null)
        {
            html.Text("no value");
        }
        else
        {
            html.Code(value);
        }
    }

    /// <summary>
    /// Opens a drift entry: a <c>&lt;details&gt;</c> element whose summary the caller writes.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="kind">The entry kind for the <c>data-drift</c> attribute.</param>
    /// <returns>The same writer, for chaining.</returns>
    internal static HtmlWriter StartEntry(HtmlWriter html, string kind)
        => html.Start("details").Attribute("data-drift", kind).Start("summary");

}
