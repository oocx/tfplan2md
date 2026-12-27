using System.Globalization;
using Oocx.TfPlan2Md.Diagnostics;

namespace Oocx.TfPlan2Md.HtmlGeneration.Sections;

/// <summary>
/// Writes the <c>--debug</c> section: how the principal mapping file loaded, what it contained, the IDs that failed to
/// resolve, and which template each resource type used.
/// </summary>
/// <remarks>
/// The facts are those of the markdown debug section. Failed resolutions can name a masked principal or role ID; the
/// writer turns its token into <c>(sensitive)</c> like every other text.
/// Related feature: docs/features/026 (debug output), docs/issues/167-rendering-fixes/analysis.md (scope D).
/// </remarks>
internal static class DebugSection
{
    /// <summary>
    /// Writes the section, or nothing when the run has no diagnostics.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="report">The diagnostics, or <c>null</c>.</param>
    internal static void Write(HtmlReportContext context, DiagnosticReport? report)
    {
        if (report is null)
        {
            return;
        }

        var html = context.Writer;
        html.Start("section", "debug").Attribute("aria-labelledby", "debug-heading");
        html.Start("details");
        html.Start("summary").Start("h2").Attribute("id", "debug-heading").Text("🐛\u00A0Debug information").End().End();
        if (!report.PrincipalMappingFileProvided && report.TemplateResolutions.Count == 0 && context.Model.NetworkNames.Usage is null)
        {
            html.Element("p", "No diagnostics collected.");
        }

        if (report.PrincipalMappingFileProvided)
        {
            DebugPrincipalMappingView.Write(html, report);
        }

        if (context.Model.NetworkNames.Usage is { } usage)
        {
            WriteNetworkNames(html, usage);
        }

        if (report.TemplateResolutions.Count > 0)
        {
            html.Element("h3", "Template resolution");
            html.Start("ul");
            foreach (var resolution in report.TemplateResolutions)
            {
                html.Start("li").Code(resolution.ResourceType).Text(": " + resolution.TemplateSource).End();
            }

            html.End();
        }

        html.End();
        html.End();
    }

    private static void WriteNetworkNames(HtmlWriter html, Reporting.Networks.NetworkNameUsage usage)
    {
        html.Element("h3", "Network names");
        html.Start("ul");
        foreach (var (label, items) in usage.Facts())
        {
            html.Start("li").Text(label + (items.Count == 0 ? string.Empty : " – "));
            var separator = string.Empty;
            foreach (var item in items)
            {
                html.Text(separator).Code(item);
                separator = ", ";
            }

            html.End();
        }

        html.End();
    }
}
