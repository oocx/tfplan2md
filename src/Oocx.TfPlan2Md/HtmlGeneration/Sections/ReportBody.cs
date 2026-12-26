using Oocx.TfPlan2Md.Diagnostics;

namespace Oocx.TfPlan2Md.HtmlGeneration.Sections;

/// <summary>
/// Writes the sections of the report body in the order of the markdown report, after the header and the navigator.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/architecture.md (§3.5.2 markup: header, nav, main).
/// </remarks>
internal static class ReportBody
{
    /// <summary>
    /// Writes the header, the navigator and the main content.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="title">The report title.</param>
    /// <param name="diagnostics">The <c>--debug</c> diagnostics, or <c>null</c>.</param>
    internal static void Write(HtmlReportContext context, string title, DiagnosticReport? diagnostics)
    {
        ReportHeaderSection.Write(context, title);
        NavigatorSection.Write(context);
        context.Writer.Start("main");
        ToolbarSection.Write(context);
        SummarySection.Write(context);
        ChecksSection.Write(context);
        ResourceChangesSection.Write(context);
        FindingsSection.WriteOtherFindings(context);
        PlanContextSection.WriteOtherActions(context);
        DriftSection.Write(context);
        PlanContextSection.WritePlanInputs(context);
        PlanContextSection.WriteRefactoring(context);
        OutputsSection.Write(context, context.Model.GlobalOutputs, headingLevel: 2);
        PlanContextSection.WriteFilteredResources(context);
        DebugSection.Write(context, diagnostics);
        context.Writer.End();
        Previews.ResourcePreviewView.WriteAll(context);
        context.Explanations.WriteAll(context.Writer);
    }
}
