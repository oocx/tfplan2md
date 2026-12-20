using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.HtmlGeneration.Sections;

/// <summary>
/// Writes the code analysis summary: the status, the counts by severity, the tools used and the warnings.
/// </summary>
/// <remarks>
/// Related feature: docs/features/056-static-analysis-integration, 037 and 039 (tools).
/// </remarks>
internal static class CodeAnalysisSummaryView
{
    /// <summary>
    /// Writes the code analysis summary: the status, the counts by severity and the tools used.
    /// </summary>
    /// <param name="context">The report context.</param>
    internal static void Write(HtmlReportContext context)
    {
        var codeAnalysis = context.Model.CodeAnalysis;
        if (codeAnalysis is null)
        {
            return;
        }

        var html = context.Writer;
        html.Heading(3, "code-analysis-heading", "Code analysis");
        var summary = codeAnalysis.Summary;
        if (summary.TotalCount == 0 && codeAnalysis.Warnings.Count == 0)
        {
            html.Element("p", "No code analysis findings were reported.");
        }
        else
        {
            html.Element("p", CodeAnalysisStatus(summary));
            SummarySection.WriteCountTable(
                html,
                "Findings by severity",
                "Severity",
                [
                    ("🚨\u00A0Critical", new ActionSummary(summary.CriticalCount, summary.CriticalResourceTypes)),
                    ("⚠️\u00A0High", new ActionSummary(summary.HighCount, summary.HighResourceTypes)),
                    ("⚠️\u00A0Medium", new ActionSummary(summary.MediumCount, summary.MediumResourceTypes)),
                    ("ℹ️\u00A0Low", new ActionSummary(summary.LowCount, summary.LowResourceTypes)),
                    ("ℹ️\u00A0Informational", new ActionSummary(summary.InformationalCount, summary.InformationalResourceTypes)),
                ],
                total: null);
        }

        if (codeAnalysis.Tools.Count > 0)
        {
            html.Start("p").Text("Tools used: ");
            for (var index = 0; index < codeAnalysis.Tools.Count; index++)
            {
                html.Text(index == 0 ? string.Empty : ", ").Text(codeAnalysis.Tools[index].DisplayName);
            }

            html.End();
        }

        FindingsSection.WriteWarnings(context, codeAnalysis.Warnings);
    }

    /// <summary>
    /// Returns the status sentence of the code analysis summary, worded like the markdown report.
    /// </summary>
    /// <param name="summary">The findings summary.</param>
    /// <returns>The sentence.</returns>
    private static string CodeAnalysisStatus(CodeAnalysisSummaryModel summary)
    {
        if (summary.CriticalCount > 0)
        {
            return $"Status: 🚨\u00A0{summary.CriticalCount.ToString(System.Globalization.CultureInfo.InvariantCulture)} critical findings require attention";
        }

        return summary.HighCount > 0
            ? $"Status: ⚠️\u00A0{summary.HighCount.ToString(System.Globalization.CultureInfo.InvariantCulture)} high findings require attention"
            : "Status: ✅\u00A0No critical or high findings";
    }
}
