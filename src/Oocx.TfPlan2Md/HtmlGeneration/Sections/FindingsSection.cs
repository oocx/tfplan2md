using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.HtmlGeneration.Sections;

/// <summary>
/// Writes static analysis findings: per resource, per module and unmatched, and the processing warnings.
/// </summary>
/// <remarks>
/// Remediation links are shown as text, not as links: the report never links outside itself (R4).
/// Related feature: docs/features/056-static-analysis-integration, 037 and 039 (tool column).
/// </remarks>
internal static class FindingsSection
{
    /// <summary>
    /// Writes the findings of one resource.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="change">The resource.</param>
    internal static void WriteResourceFindings(HtmlWriter html, ResourceChangeModel change)
    {
        if (change.CodeAnalysisFindings.Count > 0)
        {
            WriteTable(html, "🔒\u00A0Security and quality findings", change.CodeAnalysisFindings, withAttribute: true);
        }
    }

    /// <summary>
    /// Writes the findings that belong to no rendered resource: per module, then unmatched.
    /// </summary>
    /// <param name="context">The report context.</param>
    internal static void WriteOtherFindings(HtmlReportContext context)
    {
        var codeAnalysis = context.Model.CodeAnalysis;
        if (codeAnalysis is null || (codeAnalysis.ModuleFindings.Count == 0 && codeAnalysis.UnmatchedFindings.Count == 0))
        {
            return;
        }

        var html = context.Writer;
        html.Start("section", "findings").Attribute("aria-labelledby", "other-findings-heading");
        html.Heading(2, "other-findings-heading", "Other findings");
        foreach (var module in codeAnalysis.ModuleFindings)
        {
            html.Start("h3").Text("📦\u00A0Module ");
            if (string.IsNullOrWhiteSpace(module.ModuleAddress))
            {
                html.Text("root");
            }
            else
            {
                html.Code(module.ModuleAddress);
            }

            html.End();
            WriteTable(html, "Findings", module.Findings, withAttribute: false);
        }

        if (codeAnalysis.UnmatchedFindings.Count > 0)
        {
            html.Element("h3", "Unmatched findings");
            WriteTable(html, "Findings", codeAnalysis.UnmatchedFindings, withAttribute: false);
        }

        html.End();
    }

    /// <summary>
    /// Writes the warnings from processing SARIF files and from deprecated plan items.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="warnings">The warnings.</param>
    internal static void WriteWarnings(HtmlReportContext context, IReadOnlyList<CodeAnalysisWarningModel> warnings)
    {
        if (warnings.Count == 0)
        {
            return;
        }

        var html = context.Writer;
        html.Element("h4", "Warnings");
        html.Start("ul");
        foreach (var warning in warnings)
        {
            html.Start("li");
            if (warning.Source == CodeAnalysisWarningSource.PlanDeprecation)
            {
                html.Text($"⚠️\u00A0Deprecated {warning.SubjectKind ?? "item"} ").Code(warning.SubjectName ?? string.Empty).Text(": " + warning.Message);
            }
            else
            {
                html.Text("⚠️\u00A0Unable to process code analysis file ").Code(warning.FilePath ?? string.Empty).Text(". Error: " + warning.Message);
            }

            html.End();
        }

        html.End();
    }

    /// <summary>
    /// Writes a findings table.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="caption">The caption.</param>
    /// <param name="findings">The findings.</param>
    /// <param name="withAttribute">Whether to show the attribute column.</param>
    private static void WriteTable(HtmlWriter html, string caption, IReadOnlyList<CodeAnalysisFindingModel> findings, bool withAttribute)
    {
        html.Start("table", "findings stacked");
        html.Element("caption", caption);
        html.Start("thead").Start("tr");
        foreach (var header in withAttribute ? new[] { "Severity", "Tool", "Attribute", "Finding", "Remediation" } : ["Severity", "Tool", "Finding", "Remediation"])
        {
            html.Start("th").Attribute("scope", "col").Text(header).End();
        }

        html.End().End();
        html.Start("tbody");
        foreach (var finding in findings)
        {
            html.Start("tr").Attribute("data-severity", finding.Severity.ToLowerInvariant());
            html.Start("th").Attribute("scope", "row").Text($"{finding.SeverityIcon}\u00A0{finding.Severity}").End();
            html.Element("td", string.IsNullOrWhiteSpace(finding.ToolName) ? "-" : finding.ToolName);
            if (withAttribute)
            {
                html.Start("td");
                OptionalCode(html, finding.AttributePath);
                html.End();
            }

            html.Start("td").Text(finding.Message);
            if (!string.IsNullOrWhiteSpace(finding.RuleId))
            {
                html.Text(" (rule ").Code(finding.RuleId).Text(")");
            }

            html.End();
            html.Start("td");
            OptionalCode(html, finding.HelpUri);
            html.End();
            html.End();
        }

        html.End();
        html.End();
    }

    /// <summary>
    /// Writes a value as code, or <c>-</c> when there is none.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="value">The value.</param>
    private static void OptionalCode(HtmlWriter html, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            html.Text("-");
        }
        else
        {
            html.Code(value);
        }
    }
}
