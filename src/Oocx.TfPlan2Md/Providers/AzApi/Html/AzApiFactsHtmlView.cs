using System;
using System.Linq;
using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.Providers.AzApi.Models;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Masking;

namespace Oocx.TfPlan2Md.Providers.AzApi.Html;

/// <summary>
/// Writes the facts of an AzAPI resource as a definition list, with a link to the documentation of its type.
/// </summary>
/// <remarks>
/// The link is the only link out of the report. The reader may click it; the report itself requests nothing (R4).
/// Related feature: docs/features/028-azapi-resource-template, 033-azure-api-doc-mapping,
/// docs/features/171-html-output/architecture.md (§3.4 Security).
/// </remarks>
internal static class AzApiFactsHtmlView
{
    /// <summary>
    /// Writes the facts.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="change">The resource.</param>
    /// <param name="facts">The facts.</param>
    /// <param name="documentationUrl">The documentation of the resource type, or <c>null</c>.</param>
    internal static void Write(HtmlReportContext context, ResourceChangeModel change, AzApiFacts facts, string? documentationUrl)
    {
        if (facts.Fields.Count == 0 && facts.Tags.Count == 0 && documentationUrl is null)
        {
            return;
        }

        var html = context.Writer;
        var typeFact = facts.Fields.FirstOrDefault(fact => string.Equals(fact.Attribute, "type", StringComparison.Ordinal));
        html.Start("dl", "rule-header");
        foreach (var fact in facts.Fields)
        {
            html.Start("div").Element("dt", fact.Label).Start("dd");
            FactValueView.Write(context, change, fact.Attribute, fact.Value, fact.Row);
            if (fact.Row is { } row)
            {
                ElementTableView.WriteMarkers(context, change, [row]);
            }

            // The link belongs to the type; a changed type is in the attribute table, so the link gets a line of its own.
            if (fact == typeFact && documentationUrl is not null)
            {
                WriteDocumentationLink(html.Text(" "), documentationUrl);
            }

            html.End().End();
        }

        if (typeFact is null && documentationUrl is not null)
        {
            html.Start("div").Element("dt", "Documentation").Start("dd");
            WriteDocumentationLink(html, documentationUrl);
            html.End().End();
        }

        if (facts.Tags.Count > 0)
        {
            html.Start("div").Element("dt", "Tags").Start("dd").Start("ul", "tags");
            foreach (var (key, value) in facts.Tags)
            {
                html.Start("li").Code(key + ": " + (SensitiveValueTokens.Resolve(value) ?? string.Empty)).End();
            }

            html.End().End().End();
        }

        html.End();
    }

    /// <summary>
    /// Writes the link to the API documentation.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="url">The address.</param>
    private static void WriteDocumentationLink(HtmlWriter html, string url)
        => html.StartDocumentationLink(url).Text("📚\u00A0API reference").End();
}
