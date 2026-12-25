using System.Globalization;
using Oocx.TfPlan2Md.HtmlGeneration.Views;

namespace Oocx.TfPlan2Md.HtmlGeneration.Sections;

/// <summary>
/// Writes the sections about the plan beyond its resource changes: other actions, plan inputs, the refactoring summary
/// and resources hidden by attribute filters.
/// </summary>
/// <remarks>
/// Related feature: docs/features/122-terraform-1-15-support (actions, relevant attributes), 118 (refactoring),
/// 107/103 (Azure ID case filter).
/// </remarks>
internal static class PlanContextSection
{
    /// <summary>
    /// Writes the actions that attach to no rendered resource: invoke actions and lifecycle actions of unchanged
    /// resources, with their details.
    /// </summary>
    /// <param name="context">The report context.</param>
    internal static void WriteOtherActions(HtmlReportContext context)
    {
        var other = context.Model.OtherActions;
        var count = (other?.InvokeActions.Count ?? 0) + (other?.LifecycleOrphanActions.Count ?? 0);
        if (count == 0)
        {
            return;
        }

        var html = context.Writer;
        html.Start("section", "plan-context").Attribute("aria-labelledby", "other-actions-heading");
        html.Heading(2, "other-actions-heading", "🎬\u00A0Other actions");
        if (other!.InvokeActions.Count > 0)
        {
            html.Element("h3", "Invoke actions");
            ActionInvocationView.WriteAll(context, other.InvokeActions);
        }

        if (other.LifecycleOrphanActions.Count > 0)
        {
            html.Element("h3", "Lifecycle actions without a matching resource change");
            ActionInvocationView.WriteAll(context, other.LifecycleOrphanActions);
        }

        html.End();
    }

    /// <summary>
    /// Writes the existing values the plan read but that are not tied to a specific change.
    /// </summary>
    /// <param name="context">The report context.</param>
    internal static void WritePlanInputs(HtmlReportContext context)
    {
        var attributes = context.Model.RelevantAttributes;
        if (attributes.Count == 0)
        {
            return;
        }

        var html = context.Writer;
        html.Start("section", "plan-context").Attribute("aria-labelledby", "plan-inputs-heading");
        html.Start("details");
        html.Start("summary").Start("h2").Attribute("id", "plan-inputs-heading")
            .Text($"🔗\u00A0Other plan inputs ({attributes.Count.ToString(CultureInfo.InvariantCulture)}) — read by this plan but not tied to a specific change")
            .End().End();
        html.Element("p", "These existing values were read to compute the plan. If they change before apply, the plan may be stale.");
        html.Start("ul");
        foreach (var attribute in attributes)
        {
            html.Start("li").Code(attribute.Resource + "." + attribute.AttributePath).End();
        }

        html.End();
        html.End();
        html.End();
    }

    /// <summary>
    /// Writes the refactoring summary: imports and moves with their status.
    /// </summary>
    /// <param name="context">The report context.</param>
    internal static void WriteRefactoring(HtmlReportContext context)
    {
        var operations = context.Model.RefactoringOperations;
        if (operations.Count == 0)
        {
            return;
        }

        var html = context.Writer;
        html.Start("section", "plan-context").Attribute("aria-labelledby", "refactoring-heading");
        html.Heading(2, "refactoring-heading", "Refactoring summary");
        html.Start("table", "stacked").Start("thead").Start("tr");
        foreach (var header in new[] { "Operation", "Resource", "Details", "Status" })
        {
            html.Start("th").Attribute("scope", "col").Text(header).End();
        }

        html.End().End().Start("tbody");
        foreach (var operation in operations)
        {
            var isImport = string.Equals(operation.Operation, "Import", StringComparison.Ordinal);
            html.Start("tr");
            html.Element("td", isImport ? "📥\u00A0Import" : "🔀\u00A0Move");
            html.Start("th").Attribute("scope", "row").Code(operation.Address);
            if (!string.IsNullOrWhiteSpace(operation.DisplayIdentity))
            {
                html.Text(" — ").Code(operation.DisplayIdentity);
            }

            html.End();
            html.Start("td").Code(operation.Details).End();
            var alreadyApplied = isImport ? "⚠️\u00A0Already imported" : "⚠️\u00A0Already moved";
            html.Element("td", operation.IsAlreadyApplied ? alreadyApplied : "✅\u00A0Ready");
            html.End();
        }

        html.End().End();
        html.End();
    }

    /// <summary>
    /// Writes the note about resources whose only changes were filtered out.
    /// </summary>
    /// <param name="context">The report context.</param>
    internal static void WriteFilteredResources(HtmlReportContext context)
    {
        var count = context.Model.FilteredResourceCount;
        if (count == 0)
        {
            return;
        }

        var plural = count != 1;
        context.Writer.Start("p", "note").Attribute("role", "note")
            .Text($"ℹ️\u00A0{count.ToString(CultureInfo.InvariantCulture)} resource{(plural ? "s" : string.Empty)} with only filtered changes (e.g. Azure resource ID casing differences) {(plural ? "are" : "is")} not shown. Use ")
            .Code("--no-ignore-azure-id-case-changes").Text(" to see all changes.").End();
    }
}
