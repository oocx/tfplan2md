using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Masking;
using Oocx.TfPlan2Md.Reporting.Tables;

namespace Oocx.TfPlan2Md.HtmlGeneration.Previews;

/// <summary>
/// Writes the lists of a preview: the role assignments and members that a resource has in this plan.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 4).
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Shows the values of any resource with the shared value views (docs/features/171-html-output/).")]
internal static class PreviewRelationView
{
    /// <summary>
    /// Writes the role assignments and members of the resource in this plan, at most five of each.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="change">The resource.</param>
    /// <param name="relations">The role assignments and members of the plan.</param>
    internal static void Write(HtmlReportContext context, ResourceChangeModel change, PreviewRelations relations)
    {
        var html = context.Writer;
        foreach (var group in relations.Of(change))
        {
            html.Start("p").Element("strong", group.Key + " in this plan").End();
            html.Start("ul");
            foreach (var entry in group.Take(ResourcePreviewView.MaxListed))
            {
                html.Start("li");
                using (context.Values.BeginResource(entry.Source))
                {
                    WriteEntry(context, entry);
                }

                html.End();
            }

            html.End();
            ResourcePreviewView.WriteRest(html, group.Count() - ResourcePreviewView.MaxListed);
            if (relations.IsIncomplete(group.Key))
            {
                html.Element("p", "Not listed: those whose target is sensitive or not known yet.");
            }
        }
    }

    /// <summary>
    /// Writes one role assignment or member.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="entry">The entry.</param>
    private static void WriteEntry(HtmlReportContext context, PreviewRelations.Entry entry)
    {
        var html = context.Writer;
        var edit = entry.Action switch
        {
            TerraformActions.Create => "ins",
            TerraformActions.Delete => "del",
            _ => null,
        };
        WriteValue(context, entry, entry.Attribute, entry.Value ?? KnownAfterApplyChip.Prefix + ")", edit);
        if (entry.Scope is not null)
        {
            html.Text(" on ");
            WriteValue(context, entry, entry.Relation.ScopeAttribute!, entry.Scope, edit: null);
        }
    }

    /// <summary>
    /// Writes a value of a role assignment or member.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="entry">The entry.</param>
    /// <param name="attribute">The attribute.</param>
    /// <param name="value">The value from the masked state.</param>
    /// <param name="edit">The wrapping element, or <c>null</c>.</param>
    private static void WriteValue(HtmlReportContext context, PreviewRelations.Entry entry, string attribute, string value, string? edit)
    {
        var masked = ElementState.IsMasked(value);
        var display = masked ? null : context.Values.Format(entry.Source, attribute, value);
        ValueView.WriteValue(context.Writer, display, masked ? SensitiveValueTokens.Placeholder : value, masked, edit);
    }
}
