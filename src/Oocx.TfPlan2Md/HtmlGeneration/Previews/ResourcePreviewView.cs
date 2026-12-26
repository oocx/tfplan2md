using System.Globalization;
using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Masking;
using Oocx.TfPlan2Md.Reporting.Models;
using Oocx.TfPlan2Md.Reporting.Tables;

namespace Oocx.TfPlan2Md.HtmlGeneration.Previews;

/// <summary>
/// Writes the previews of the resources that the report links to: what the plan does with the resource, its findings,
/// its role assignments and members, the IDs behind its links, and a link to its card.
/// </summary>
/// <remarks>
/// It shows the same masked rows and states as the cards (R7). The IDs and references exist only here, so print shows the
/// previews at the end of the report.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 4).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Shows every aspect of a resource with the shared value views (docs/features/171-html-output/).")]
internal static class ResourcePreviewView
{
    /// <summary>The most changed attributes, role assignments and members a preview lists.</summary>
    internal const int MaxListed = 5;

    /// <summary>The most changed elements of a collection a preview shows.</summary>
    private const int MaxElements = 3;

    /// <summary>
    /// Writes every collected preview. Call it once, after the last link.
    /// </summary>
    /// <param name="context">The report context.</param>
    internal static void WriteAll(HtmlReportContext context)
    {
        if (context.Previews is not { All.Count: > 0 } previews)
        {
            return;
        }

        var relations = new PreviewRelations(context.Model.PlanResources, previews.Index, context.Insights.Relations);
        foreach (var preview in previews.All)
        {
            Write(context, preview, relations);
        }
    }

    /// <summary>
    /// Writes one preview.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="preview">The preview.</param>
    /// <param name="relations">The role assignments and members of the plan.</param>
    private static void Write(HtmlReportContext context, ResourcePreview preview, PreviewRelations relations)
    {
        // The card shows the resource after merging and filtering, so the preview shows the same.
        var card = context.FindCard(preview.Target.Address);
        var change = card ?? preview.Target;
        var html = context.Writer;
        html.Start("div", "value-popover preview").Attribute("popover").Attribute("id", preview.Id).Attribute("data-print")
            .Attribute("role", "group").Attribute("aria-label", "Preview of " + change.Address);
        html.Start("p");
        if (change.Action != TerraformActions.NoOp)
        {
            html.Element("strong", ActionLabels.Label(change.Action)).Text(" ");
        }

        html.Text(change.Type + " ").Code(change.NameWithInstanceSuffix);
        if (!string.IsNullOrEmpty(change.ModuleAddress))
        {
            html.Text(" in ").Code(change.ModuleAddress);
        }

        html.End();
        using (context.Values.BeginResource(change))
        {
            WriteChange(context, change);
        }

        if (change.CodeAnalysisFindings.Count is > 0 and var findings)
        {
            var worst = change.CodeAnalysisFindings.MaxBy(finding => finding.SeverityRank)!;
            html.Element("p", $"{worst.SeverityIcon}\u00A0{Number(findings)} finding{(findings == 1 ? string.Empty : "s")}");
        }

        PreviewRelationView.Write(context, change, relations);
        WriteIds(html, preview);
        if (card is not null)
        {
            html.Start("p").Link(context.ResourceId(card), "Open resource").End();
        }

        html.End();
    }

    /// <summary>
    /// Writes what the plan does with the resource: up to five changed attributes, or the facts of its summary line.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="change">The resource.</param>
    private static void WriteChange(HtmlReportContext context, ResourceChangeModel change)
    {
        var html = context.Writer;
        if (change.Action == TerraformActions.NoOp)
        {
            html.Element("p", "Not changed by this plan.");
            return;
        }

        if (change.Action is not (TerraformActions.Update or TerraformActions.Replace or TerraformActions.ReplaceKeep))
        {
            html.Start("p");
            ResourceSummaryLine.WriteDetails(html, change, context.Values.SummaryDetails(change), separator: string.Empty);
            html.End();
            return;
        }

        var changed = change.AttributeChanges.Concat(change.MergedInlineAttributeChanges).Where(row => !row.IsUnchanged).ToList();
        if (changed.Count == 0)
        {
            return;
        }

        html.Start("table");
        foreach (var row in changed.Take(MaxListed))
        {
            html.Start("tr").Start("th").Attribute("scope", "row").Text(row.Name).End().Start("td");
            WriteValues(context, change, row);
            html.End().End();
        }

        html.End();
        WriteRest(html, changed.Count - MaxListed);
    }

    /// <summary>
    /// Writes both sides of a changed attribute.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="change">The resource.</param>
    /// <param name="row">The row.</param>
    private static void WriteValues(HtmlReportContext context, ResourceChangeModel change, AttributeChangeModel row)
    {
        var html = context.Writer;
        if (row.IsLarge)
        {
            html.Text("large value changed");
            return;
        }

        if (row.Collection is { } collection)
        {
            WriteElements(html, collection);
            return;
        }

        WriteSide(context, change, row, beforeSide: true);
        html.Text(" → ");
        WriteSide(context, change, row, beforeSide: false);
    }

    /// <summary>
    /// Writes one side of a changed attribute.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="change">The resource.</param>
    /// <param name="row">The row.</param>
    /// <param name="beforeSide">Whether to write the value before the change.</param>
    private static void WriteSide(HtmlReportContext context, ResourceChangeModel change, AttributeChangeModel row, bool beforeSide)
    {
        var value = beforeSide ? row.Before : row.After;
        var hidden = row.IsHidden(beforeSide);
        ValueView.WriteValue(context.Writer, hidden ? null : context.Values.Format(change, row.SourcePath, value), value, hidden, beforeSide ? "del" : "ins");
    }

    /// <summary>
    /// Writes the first removed and added elements of a collection.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="collection">The collection.</param>
    private static void WriteElements(HtmlWriter html, CollectionChangeModel collection)
    {
        var changed = collection.Before.Where(element => element.Status == CollectionElementStatus.Removed)
            .Concat(collection.After.Where(element => element.Status == CollectionElementStatus.Added)).ToList();
        if (changed.Count == 0)
        {
            html.Text("changed");
            return;
        }

        foreach (var element in changed.Take(MaxElements))
        {
            var text = Reporting.Helpers.CollectionElementText.Of(element, collection.HasMixedKinds);
            ValueView.WriteScalar(html, text, element.IsMasked, element.Status == CollectionElementStatus.Removed ? "del" : "ins");
            html.Text(" ");
        }

        if (changed.Count > MaxElements)
        {
            html.Text($"and {Number(changed.Count - MaxElements)} more");
        }
    }

    /// <summary>
    /// Writes what the links leave out: references, IDs of resolved names and full resource IDs.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="preview">The preview.</param>
    private static void WriteIds(HtmlWriter html, ResourcePreview preview)
    {
        foreach (var reference in preview.References)
        {
            WriteId(html, "Known after apply: ", reference);
        }

        foreach (var identity in preview.Identities)
        {
            html.Start("p").Start("strong").Text(identity.Name).End().End();
            WriteId(html, "ID ", identity.Id);
            html.Element("p", "Source: " + identity.Source);
        }

        foreach (var (id, readable) in preview.ResourceIds)
        {
            if (readable is not null)
            {
                html.Start("p");
                ValueView.WriteParts(html, readable);
                html.End();
            }

            WriteId(html, "Full ID ", id);
        }
    }

    /// <summary>
    /// Writes a text that can be copied.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="label">The label.</param>
    /// <param name="value">The text.</param>
    private static void WriteId(HtmlWriter html, string label, string value)
        => html.Start("p").Text(label).StartCode(value).Attribute("data-copy").Text(value).End().End();

    /// <summary>
    /// Writes how many entries a list leaves out.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="count">The number; nothing is written for zero or less.</param>
    internal static void WriteRest(HtmlWriter html, int count)
    {
        if (count > 0)
        {
            html.Element("p", $"and {Number(count)} more");
        }
    }

    /// <summary>
    /// Formats a number.
    /// </summary>
    /// <param name="value">The number.</param>
    /// <returns>The digits.</returns>
    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}
